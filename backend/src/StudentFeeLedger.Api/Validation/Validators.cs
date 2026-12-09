using FluentValidation;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;

namespace StudentFeeLedger.Api.Validation;

public static class Limits
{
    public const long MaxFee = 100_000_000;
    public const long MaxPayment = 1_000_000_000;
    public const int MaxCourses = 100;
}

public class CreateBranchRequestValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchRequestValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Name is required.")
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name cannot be empty or whitespace.")
            .Must(n => n!.Trim().Length <= 120).WithMessage("Name must be at most 120 characters.");
    }
}

public class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequest>
{
    public CreateCourseRequestValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Course name is required.")
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Course name cannot be empty or whitespace.")
            .Must(n => n!.Trim().Length <= 120).WithMessage("Course name must be at most 120 characters.");

        RuleFor(x => x.Fee)
            .InclusiveBetween(1, Limits.MaxFee)
            .WithMessage($"Course fee must be a whole number of BDT between 1 and {Limits.MaxFee}.");
    }
}

public class CreateProgramRequestValidator : AbstractValidator<CreateProgramRequest>
{
    public CreateProgramRequestValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Name is required.")
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name cannot be empty or whitespace.")
            .Must(n => n!.Trim().Length <= 160).WithMessage("Name must be at most 160 characters.");

        RuleFor(x => x.Courses)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("At least one course is required.")
            .Must(c => c!.Count > 0).WithMessage("At least one course is required.")
            .Must(c => c!.Count <= Limits.MaxCourses).WithMessage($"A program can have at most {Limits.MaxCourses} courses.")
            .Must(c => c!.All(x => x is not null)).WithMessage("Courses cannot contain null items.")
            .Must(c => c!.Select(x => (x.Name ?? string.Empty).Trim().ToLowerInvariant()).Distinct().Count() == c!.Count)
            .WithMessage("Course names must be unique within a program.");

        RuleForEach(x => x.Courses).SetValidator(new CreateCourseRequestValidator());
    }
}

public class UpdateCourseRequestValidator : AbstractValidator<UpdateCourseRequest>
{
    public UpdateCourseRequestValidator()
    {
        RuleFor(x => x.Fee)
            .InclusiveBetween(1, Limits.MaxFee)
            .WithMessage($"Course fee must be a whole number of BDT between 1 and {Limits.MaxFee}.");
    }
}

public class CreateStudentRequestValidator : AbstractValidator<CreateStudentRequest>
{
    public CreateStudentRequestValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Name is required.")
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name cannot be empty or whitespace.")
            .Must(n => n!.Trim().Length <= 120).WithMessage("Name must be at most 120 characters.");

        RuleFor(x => x.Mobile)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Mobile is required.")
            .Must(m => System.Text.RegularExpressions.Regex.IsMatch(m!.Trim(), @"^\+?[0-9]{7,15}$"))
            .WithMessage("Mobile must contain 7 to 15 digits (optionally starting with +).");

        RuleFor(x => x.BranchId).NotEqual(Guid.Empty).WithMessage("branchId is required.");
        RuleFor(x => x.ProgramId).NotEqual(Guid.Empty).WithMessage("programId is required.");

        RuleFor(x => x.CourseIds)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Select at least one course.")
            .Must(c => c!.Count > 0).WithMessage("Select at least one course.")
            .Must(c => c!.Count <= Limits.MaxCourses).WithMessage($"At most {Limits.MaxCourses} courses can be selected.")
            .Must(c => c!.Distinct().Count() == c!.Count).WithMessage("Duplicate course ids are not allowed.");

        RuleFor(x => x.DiscountPercent)
            .Must(FeeCalculator.IsValidPercent)
            .WithErrorCode("INVALID_DISCOUNT_PERCENT")
            .WithMessage("discountPercent must be between 0 and 100 with at most 2 decimal places.");
    }
}

public class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEqual(Guid.Empty).WithMessage("branchId is required.");
        RuleFor(x => x.Amount)
            .InclusiveBetween(1, Limits.MaxPayment)
            .WithMessage($"Amount must be a whole number of BDT between 1 and {Limits.MaxPayment}.");
    }
}

public class ReversePaymentRequestValidator : AbstractValidator<ReversePaymentRequest>
{
    public ReversePaymentRequestValidator()
    {
        RuleFor(x => x.Reason)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Reason is required.")
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Reason cannot be empty or whitespace.")
            .Must(r => r!.Trim().Length <= 500).WithMessage("Reason must be at most 500 characters.");
    }
}
