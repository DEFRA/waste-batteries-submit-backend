namespace WasteBatteriesSubmitBackend.PomSubmission.Models;

// The current-submission key: one current row for a scheme, member, year and quarter.
// The ids are the trimmed text that was stored. A different case is a different id.
public readonly record struct PomSubmissionKey(
    string SchemeOrgId,
    string MemberOrgId,
    int CompliancePeriodYear,
    string CompliancePeriodQuarter)
{
    public static PomSubmissionKey From(PomSubmissionBase submission) =>
        new(
            submission.SchemeOrgId,
            submission.MemberOrgId,
            submission.CompliancePeriodYear,
            submission.CompliancePeriodQuarter);
}
