namespace WasteBatteriesSubmitBackend.Authentication;

public static class AuthSchemes
{
    // The existing Defra ID bearer handler.
    public const string DefraId = "Bearer";

    // Entra ID access tokens from the admin panel.
    public const string Entra = "Entra";

    // Reads the token and forwards to Defra ID, the service handler, or Entra.
    public const string Selector = "DefraIdServiceOrEntra";
}

public static class AuthPolicies
{
    // Opt in. POST /pom-submissions/upsert-batch is the only route that uses it.
    public const string Entra = "Entra";
}
