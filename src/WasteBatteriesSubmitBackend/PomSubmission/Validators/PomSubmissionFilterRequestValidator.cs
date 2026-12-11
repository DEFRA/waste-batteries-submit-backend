using FluentValidation;
using WasteBatteriesSubmitBackend.PomSubmission.Models.Requests;

namespace WasteBatteriesSubmitBackend.PomSubmission.Validators;

// Shape of a collection read. At least one business filter is required. returnCurrentOnly does not count.
public sealed class PomSubmissionFilterRequestValidator : AbstractValidator<PomSubmissionFilterRequest>
{
    public PomSubmissionFilterRequestValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Continue;
        RuleLevelCascadeMode = CascadeMode.Continue;

        RuleForEach(request => request.CompliancePeriodYears)
            .InclusiveBetween(CalendarYear.Minimum, CalendarYear.Maximum)
            .WithMessage(PomSubmissionValidationMessages.CompliancePeriodYearsRange);

        RuleForEach(request => request.CompliancePeriodQuarters)
            .Must(quarter => !string.IsNullOrWhiteSpace(quarter))
            .WithMessage(PomSubmissionValidationMessages.Required);

        RuleFor(request => request.PageNumber)
            .GreaterThanOrEqualTo(1)
            .When(request => request.PageNumber is not null)
            .WithMessage(PomSubmissionValidationMessages.PageNumberMinimum);

        RuleFor(request => request.PageSize)
            .GreaterThanOrEqualTo(1)
            .When(request => request.PageSize is not null)
            .WithMessage(PomSubmissionValidationMessages.PageSizeMinimum);

        RuleFor(request => request)
            .Must(HasBusinessFilter)
            .WithName("Filters")
            .WithMessage(PomSubmissionValidationMessages.FilterRequired);
    }

    private static bool HasBusinessFilter(PomSubmissionFilterRequest request) =>
        request.SchemeOrgId is not null
        || request.MemberOrgId is not null
        || request.CompliancePeriodYears is { Length: > 0 }
        || request.CompliancePeriodQuarters is { Length: > 0 };
}
