using System.Text.RegularExpressions;

namespace WasteBatteriesSubmitBackend.PomSubmission.Validators;

// Patterns for a posted POM submission.
public static partial class PomSubmissionPatterns
{
    public const string Tonnes = @"^\d+\.\d{3}$";

    [GeneratedRegex(Tonnes, RegexOptions.CultureInvariant)]
    public static partial Regex TonnesPattern();
}
