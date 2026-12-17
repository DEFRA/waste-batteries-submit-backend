namespace WasteBatteriesSubmitBackend.PomSubmission.Validators;

// Posted POM submission validation text. {PropertyName} is filled in by FluentValidation.
public static class PomSubmissionValidationMessages
{
    public const string Required = "'{PropertyName}' must not be empty.";

    public const string IdObjectId = "id must be an ObjectId.";

    public const string CompliancePeriodYearRange = "compliancePeriodYear must be a calendar year.";

    public const string CompliancePeriodQuarterFormat =
        "compliancePeriodQuarter must be Quarter 1, Quarter 2, Quarter 3 or Quarter 4.";

    public const string CompliancePeriodYearsRange = "compliancePeriodYears must be a calendar year.";

    public const string TonnesFormat = "tonnes must be a string decimal with exactly 3 digits after the decimal point.";

    public const string TonnageEntryRequired = "A tonnage entry must not be empty.";

    public const string ClassificationRepeated = "Each classification can only be reported once in a submission.";

    public const string CurrentSubmissionExists =
        "A current submission already exists for this scheme, member, year and quarter.";

    public const string CurrentSubmissionMissing =
        "A current submission does not exist for this scheme, member, year and quarter.";

    // The row found by validation was no longer current when the amendment was saved.
    public const string CurrentSubmissionChanged =
        "The current submission changed before this amendment was saved.";

    // A row found for a batch was no longer current when the batch was saved.
    public const string UpsertBatchSubmissionChanged =
        "A current submission changed before this batch was saved.";

    public const string SubmissionsRequired = "At least one submission is required.";

    public const string SubmissionRequired = "A submission must not be empty.";

    public static string SubmissionRepeated(int firstIndex) =>
        $"This submission repeats [{firstIndex}] for the same scheme, member, year and quarter.";

    public const string PageNumberMinimum = "pageNumber must be at least 1.";

    public const string PageSizeMinimum = "pageSize must be at least 1.";

    public const string FilterRequired =
        "At least one of schemeOrgId, memberOrgId, compliancePeriodYears or compliancePeriodQuarters is required.";
}
