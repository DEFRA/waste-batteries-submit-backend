using WasteBatteriesSubmitBackend.Utils.Json;

namespace WasteBatteriesSubmitBackend.PomSubmission.Models;

// Header fields posted by a scheme and stored on the submission.
// The tonnage list is not here: the request entries have no id, and the stored entries do.
// The compiler-generated copy constructor copies these fields onto a PomSubmissionModel.
public abstract record PomSubmissionBase
{
    // Organisation ids are not Mongo ObjectIds. The format is not fixed yet, so the text is stored as given.
    public string SchemeOrgId { get; init; } = string.Empty;

    public string MemberOrgId { get; init; } = string.Empty;

    public string MemberName { get; init; } = string.Empty;

    // Required. Any non-whitespace text is stored as supplied. There is no pattern check.
    public string MemberBprn { get; init; } = string.Empty;

    public string SchemeMembershipRef { get; init; } = string.Empty;

    [IntJsonConverter("compliancePeriodYear")]
    public int CompliancePeriodYear { get; init; }

    // One of Quarter 1 to Quarter 4. The request validator rejects any other text.
    public const string Quarter1 = "Quarter 1";

    public const string Quarter2 = "Quarter 2";

    public const string Quarter3 = "Quarter 3";

    public const string Quarter4 = "Quarter 4";

    public static readonly string[] Quarters = [Quarter1, Quarter2, Quarter3, Quarter4];

    public string CompliancePeriodQuarter { get; init; } = string.Empty;

    public string DataBasis { get; init; } = string.Empty;
}
