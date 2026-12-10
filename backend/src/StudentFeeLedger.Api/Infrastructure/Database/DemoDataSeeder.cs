using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Infrastructure.Database;

public class DemoDataSeeder
{
    private static readonly string[] DemoBranches = ["Dhaka", "Chattogram", "Sylhet", "Khulna", "Rajshahi", "Barishal"];

    private static readonly (string Name, (string Name, long Fee)[] Courses)[] DemoPrograms =
    [
        ("Web Development - Spring 2027 Batch", [("Frontend", 12000), ("Backend", 18000), ("Database", 9500), ("DevOps", 8500)]),
        ("Data Science - Spring 2027 Batch", [("Python Basics", 8000), ("Statistics", 11000), ("Machine Learning", 20000)]),
        ("IELTS Preparation", [("Listening", 6000), ("Reading", 6000), ("Writing", 7500), ("Speaking", 7500)]),
        ("Spoken English", [("Grammar", 5000), ("Vocabulary", 4500), ("Conversation", 6500)]),
        ("HSC Test Batch 2027", [("Physics", 9000), ("Chemistry", 9000), ("Higher Math", 10000), ("Biology", 8500)]),
        ("Graphic Design", [("Photoshop", 7000), ("Illustrator", 7500), ("Figma", 6000)])
    ];

    // Every branch gets these same 10 students (same names, same payment stories) so the
    // dataset is easy to learn: pick any branch and the pattern repeats.
    private static readonly (string Name, decimal DiscountPercent)[] DemoStudents =
    [
        ("Arif Hossain", 0m),
        ("Fatema Begum", 10m),
        ("Rahim Uddin", 0m),
        ("Nusrat Jahan", 0m),
        ("Kamal Hossain", 20m),
        ("Sharmin Akter", 0m),
        ("Tanvir Ahmed", 12.5m),
        ("Mim Chowdhury", 50m),
        ("Rakib Hasan", 0m),
        ("Sabina Yasmin", 0m)
    ];

    public static async Task SeedAsync(AppDbContext context, ILogger logger, CancellationToken cancellationToken = default)
    {
        // Seeding must be idempotent: restarts must never touch real data, so demo rows are only
        // written when there are no branches and no programs yet.
        if (await context.Branches.AnyAsync(cancellationToken) || await context.Programs.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Existing branches or programs found; skipping demo data seeding.");
            return;
        }

        logger.LogInformation("Seeding demo branches, programs, students and payments into an empty database...");

        var now = DateTimeOffset.UtcNow;
        var branches = new List<Branch>();
        var programs = new List<TrainingProgram>();
        var studentCount = 0;
        var paymentCount = 0;
        var reversalCount = 0;

        // One explicit transaction on the shared context: every insert below (branches, programs,
        // students, payments, reversals, receipt counters) commits together or not at all, so a
        // mid-seed failure leaves the database empty and the next startup retries cleanly.
        // Service calls (AdmitAsync/PaymentService) cannot be used here: their nested transactions
        // would commit independently. The snapshot/money semantics mirror them exactly instead.
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var branchById = new Dictionary<Guid, Branch>();
            var countersByBranchId = new Dictionary<Guid, BranchReceiptCounter>();
            short code = 1;
            foreach (var name in DemoBranches)
            {
                var branch = new Branch { Id = Guid.CreateVersion7(), Name = name, Code = code++, CreatedAt = now };
                branches.Add(branch);
                branchById[branch.Id] = branch;
                var counter = new BranchReceiptCounter { BranchId = branch.Id, LastSeq = 0 };
                countersByBranchId[branch.Id] = counter;
                context.Branches.Add(branch);
                context.BranchReceiptCounters.Add(counter);
            }

            foreach (var (programName, courses) in DemoPrograms)
            {
                var program = new TrainingProgram { Id = Guid.CreateVersion7(), Name = programName, CreatedAt = now };
                for (var i = 0; i < courses.Length; i++)
                {
                    program.Courses.Add(new Course
                    {
                        Id = Guid.CreateVersion7(),
                        Name = courses[i].Name,
                        CurrentFee = courses[i].Fee,
                        CreatedAt = now.AddTicks(10 * i)
                    });
                }

                programs.Add(program);
                context.Programs.Add(program);
            }

            // Staging flush inside the transaction (still uncommitted until the end).
            await context.SaveChangesAsync(cancellationToken);

            var mobileSeq = 0;
            var paidByStudent = new Dictionary<Guid, long>();

            // Single-threaded seed (migrator advisory lock, empty DB): per-branch counters in
            // memory, incremented in the same operation order the service-based seed used.
            long NextSeq(Branch branch)
            {
                var counter = countersByBranchId[branch.Id];
                counter.LastSeq++;
                return counter.LastSeq;
            }

            Payment Pay(Guid studentId, Branch cashierBranch, long amount, DateTimeOffset? receivedAt, string idempotencyKey)
            {
                var payNow = DateTimeOffset.UtcNow;
                var seq = NextSeq(cashierBranch);
                var payment = new Payment
                {
                    Id = Guid.CreateVersion7(),
                    StudentId = studentId,
                    BranchId = cashierBranch.Id,
                    ReceiptSeq = seq,
                    ReceiptNo = $"{cashierBranch.Code:D3}{seq:D7}",
                    Amount = amount,
                    ReceivedAt = receivedAt?.ToUniversalTime() ?? payNow,
                    CreatedAt = payNow,
                    IdempotencyKey = idempotencyKey
                };
                context.Payments.Add(payment);
                paidByStudent[studentId] = paidByStudent.GetValueOrDefault(studentId) + amount;
                paymentCount++;
                return payment;
            }

            void Reverse(Payment payment, string reason)
            {
                // A reversal takes its receipt number from the payment's own branch counter.
                var branch = branchById[payment.BranchId];
                var seq = NextSeq(branch);
                context.PaymentReversals.Add(new PaymentReversal
                {
                    Id = Guid.CreateVersion7(),
                    PaymentId = payment.Id,
                    BranchId = branch.Id,
                    ReceiptSeq = seq,
                    ReceiptNo = $"{branch.Code:D3}{seq:D7}",
                    Reason = reason.Trim(),
                    ReversedAt = DateTimeOffset.UtcNow
                });
                paidByStudent[payment.StudentId] -= payment.Amount;
                reversalCount++;
            }

            for (var branchIndex = 0; branchIndex < branches.Count; branchIndex++)
            {
                var branch = branches[branchIndex];
                // Tanvir (#7) pays at the next branch, wrapping the last branch back to the first.
                var nextBranch = branches[(branchIndex + 1) % branches.Count];

                for (var scenarioIndex = 0; scenarioIndex < DemoStudents.Length; scenarioIndex++)
                {
                    var (studentName, discountPercent) = DemoStudents[scenarioIndex];
                    var program = programs[(branchIndex + scenarioIndex) % programs.Count];
                    var courses = program.Courses.OrderBy(c => c.CreatedAt).ThenBy(c => c.Name).Take(2).ToList();
                    var mobile = $"017{++mobileSeq:D8}";

                    // Same snapshot AdmitAsync writes: fee sum, half-up discount, per-course split.
                    var fees = courses.Select(c => c.CurrentFee).ToList();
                    var totalFee = fees.Sum();
                    var discount = FeeCalculator.Discount(totalFee, discountPercent);
                    var shares = FeeCalculator.SplitDiscount(fees, discount);

                    var student = new Student
                    {
                        Id = Guid.CreateVersion7(),
                        BranchId = branch.Id,
                        ProgramId = program.Id,
                        Name = studentName.Trim(),
                        Mobile = mobile.Trim(),
                        DiscountPercent = discountPercent,
                        TotalFee = totalFee,
                        DiscountAmount = discount,
                        TotalPayable = totalFee - discount,
                        CreatedAt = DateTimeOffset.UtcNow,
                        Courses = courses.Select((c, i) => new StudentCourse
                        {
                            CourseId = c.Id,
                            FeeAtAdmission = c.CurrentFee,
                            DiscountShare = shares[i]
                        }).ToList()
                    };
                    context.Students.Add(student);
                    studentCount++;

                    var payable = student.TotalPayable;
                    var paymentNumber = 0;
                    string NextKey() => $"demo-{branchIndex}-{scenarioIndex}-{++paymentNumber}";

                    switch (scenarioIndex)
                    {
                        case 0: // Arif Hossain — pays the full payable today.
                            Pay(student.Id, branch, payable, null, NextKey());
                            break;
                        case 1: // Fatema Begum — pays 40% of the payable, 2 days ago.
                            Pay(student.Id, branch, PercentOf(payable, 40), now.AddDays(-2), NextKey());
                            break;
                        case 2: // Rahim Uddin — no payment yet, the full payable is due.
                            break;
                        case 3: // Nusrat Jahan — 50% (-20d), 30% (-10d), then the rest today.
                            Pay(student.Id, branch, PercentOf(payable, 50), now.AddDays(-20), NextKey());
                            Pay(student.Id, branch, PercentOf(payable, 30), now.AddDays(-10), NextKey());
                            Pay(student.Id, branch, payable - paidByStudent[student.Id], null, NextKey());
                            break;
                        case 4: // Kamal Hossain — 60% (-5d) reversed, then 50% today.
                            var reversedPayment = Pay(student.Id, branch, PercentOf(payable, 60), now.AddDays(-5), NextKey());
                            Reverse(reversedPayment, "Wrong amount received");
                            Pay(student.Id, branch, PercentOf(payable, 50), null, NextKey());
                            break;
                        case 5: // Sharmin Akter — pays the full payable, 30 days ago.
                            Pay(student.Id, branch, payable, now.AddDays(-30), NextKey());
                            break;
                        case 6: // Tanvir Ahmed — pays 70% at the next branch, 1 day ago.
                            Pay(student.Id, nextBranch, PercentOf(payable, 70), now.AddDays(-1), NextKey());
                            break;
                        case 7: // Mim Chowdhury — pays the full payable today.
                            Pay(student.Id, branch, payable, null, NextKey());
                            break;
                        case 8: // Rakib Hasan — pays only 500 today.
                            Pay(student.Id, branch, 500, null, NextKey());
                            break;
                        case 9: // Sabina Yasmin — 30% (-3d) and 40% (-1d), the second payment reversed.
                            Pay(student.Id, branch, PercentOf(payable, 30), now.AddDays(-3), NextKey());
                            var duplicatePayment = Pay(student.Id, branch, PercentOf(payable, 40), now.AddDays(-1), NextKey());
                            Reverse(duplicatePayment, "Duplicate entry");
                            break;
                    }
                }
            }

            // Flushes the students/payments/reversals and the final receipt-counter values
            // (mutated on the tracked counter entities above) inside the transaction.
            await context.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }

        logger.LogInformation(
            "Demo data seeding completed: {Branches} branches, {Programs} programs, {Students} students, {Payments} payments, {Reversals} reversals.",
            branches.Count, programs.Count, studentCount, paymentCount, reversalCount);
    }

    // Whole-BDT percentage of the payable, rounded down so a part-payment never exceeds the due;
    // the final installment of a split pays the remaining due instead (see Nusrat above).
    private static long PercentOf(long payable, long percent) => payable * percent / 100;
}
