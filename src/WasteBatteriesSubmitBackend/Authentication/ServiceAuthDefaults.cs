namespace WasteBatteriesSubmitBackend.Authentication;

public static class ServiceAuthDefaults
{
    public const string Scheme = "ServiceBearer";

    // GET /pom-submissions and GET /pom-submissions/{id}. Defra ID or the allowed service token.
    // An Entra caller is refused. Create, amend, and the batch upsert do not use this policy.
    public const string Policy = "DefraIdOrService";
}
