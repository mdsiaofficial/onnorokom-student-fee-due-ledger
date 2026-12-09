using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Infrastructure.Database;

public class DemoDataSeeder
{
    private static readonly string[] DemoBranches = ["Dhaka", "Chattogram", "Sylhet"];

    private static readonly (string Name, (string Name, long Fee)[] Courses)[] DemoPrograms =
    [
        ("Web Development - Spring 2027 Batch", [("Frontend", 12000), ("Backend", 18000), ("Database", 9500)]),
        ("Data Science - Spring 2027 Batch", [("Python Basics", 8000), ("Statistics", 11000), ("Machine Learning", 20000)])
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

        logger.LogInformation("Seeding demo branches and programs into an empty database...");

        var now = DateTimeOffset.UtcNow;
        short code = 1;
        foreach (var name in DemoBranches)
        {
            var branch = new Branch { Id = Guid.CreateVersion7(), Name = name, Code = code++, CreatedAt = now };
            context.Branches.Add(branch);
            context.BranchReceiptCounters.Add(new BranchReceiptCounter { BranchId = branch.Id, LastSeq = 0 });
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

            context.Programs.Add(program);
        }

        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Demo data seeding completed: {Branches} branches, {Programs} programs.", DemoBranches.Length, DemoPrograms.Length);
    }
}
