namespace WasteBatteriesSubmitBackend.Authentication;

public static class ServiceAuthDefaults
{
    public const string Scheme = "ServiceBearer";

    // POM routes other than the batch upsert. Defra ID or the allowed service token.
    // An Entra caller is refused. The upsert route uses AuthPolicies.Entra instead.
    public const string Policy = "DefraIdOrService";
}
