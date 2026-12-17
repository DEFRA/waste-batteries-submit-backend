namespace WasteBatteriesSubmitBackend.Authentication;

// A scheme names the handler that checks the bearer token's signature.
// The selector reads the issuer and forwards to one of the other schemes.
public static class AuthSchemes
{
    // Defra ID access tokens. This is the JwtBearer default scheme name.
    public const string DefraId = "Bearer";

    // waste-batteries-obligations-be service tokens.
    public const string Service = "ServiceBearer";

    // Entra ID access tokens from the admin panel.
    public const string Entra = "Entra";

    // Reads the token and forwards to Defra ID, the service handler, or Entra.
    public const string Selector = "DefraIdServiceOrEntra";
}

// A policy names who may call a route. RequireAuthorization takes one policy.
// Naming more than one policy means every named policy must pass, so each
// combination below is a single policy.
public static class AuthPolicies
{
    // Defra ID only. Create, amend, and any route that does not name another policy.
    public const string DefraId = "DefraId";

    // Defra ID, or an Entra caller with the admin role and Submissions.Write.
    // POST /pom-submissions/upsert-batch.
    public const string DefraIdOrEntraWrite = "DefraIdOrEntraSubmissionsWrite";

    // Defra ID, the obligations service token, or an Entra caller with the admin
    // role and Submissions.Read. GET /pom-submissions and GET /pom-submissions/{id}.
    public const string DefraIdOrServiceOrEntraRead = "DefraIdOrServiceOrEntraSubmissionsRead";
}
