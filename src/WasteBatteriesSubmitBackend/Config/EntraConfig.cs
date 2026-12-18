namespace WasteBatteriesSubmitBackend.Config;

// Entra ID access tokens from the admin panel. Absent until MetadataAddress is set.
public sealed class EntraConfig
{
    public const string SectionName = "Entra";

    public const string OpenIdConfigurationSuffix = "/.well-known/openid-configuration";

    public const string RoleClaim = "roles";

    public const string UserIdClaim = "oid";

    // Delegated scopes on an Entra access token. An ID token has no scp and is refused.
    public const string WriteScope = "Submissions.Write";

    public const string ReadScope = "Submissions.Read";

    public const string DefaultRequiredRole = "admin";

    private const string ApiAudiencePrefix = "api://";

    public string MetadataAddress { get; init; } = string.Empty;

    // aud the admin panel's access token carries. On CDP this is the Application ID URI.
    public string Audience { get; init; } = string.Empty;

    public string? Issuer { get; init; }

    public bool RequireHttpsMetadata { get; init; } = true;

    public string RequiredRole { get; init; } = DefaultRequiredRole;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(MetadataAddress);

    public string? ResolvedIssuer()
    {
        if (!string.IsNullOrWhiteSpace(Issuer))
        {
            return NormalizeIssuer(Issuer);
        }

        if (string.IsNullOrWhiteSpace(MetadataAddress))
        {
            return null;
        }

        var metadata = MetadataAddress.Trim();
        if (!metadata.EndsWith(OpenIdConfigurationSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return NormalizeIssuer(metadata[..^OpenIdConfigurationSuffix.Length]);
    }

    public IReadOnlyList<string> AcceptedAudiences()
    {
        var audiences = new List<string>();
        Add(audiences, Audience);

        var clientId = ClientId();
        if (!string.IsNullOrWhiteSpace(clientId))
        {
            Add(audiences, clientId);
            Add(audiences, ApiAudiencePrefix + clientId);
            Add(audiences, ApiAudiencePrefix + clientId + "/" + WriteScope);
            Add(audiences, ApiAudiencePrefix + clientId + "/" + ReadScope);
        }

        return audiences;
    }

    public string? ClientId()
    {
        var audience = Audience.Trim();
        if (audience.StartsWith(ApiAudiencePrefix, StringComparison.OrdinalIgnoreCase))
        {
            audience = audience[ApiAudiencePrefix.Length..];
        }

        var slash = audience.IndexOf('/', StringComparison.Ordinal);
        if (slash >= 0)
        {
            audience = audience[..slash];
        }

        return string.IsNullOrWhiteSpace(audience) ? null : audience;
    }

    public string? ValidationError()
    {
        if (!IsConfigured)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(Audience))
        {
            return "Entra:Audience is required when Entra:MetadataAddress is set.";
        }

        if (string.IsNullOrWhiteSpace(RequiredRole))
        {
            return "Entra:RequiredRole is required when Entra is configured.";
        }

        if (ResolvedIssuer() is null)
        {
            return "Entra:Issuer could not be derived from Entra:MetadataAddress. Set Entra:Issuer.";
        }

        return null;
    }

    private static string NormalizeIssuer(string issuer) => issuer.Trim().TrimEnd('/');

    private static void Add(List<string> audiences, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var audience = value.Trim();
        if (audiences.Exists(existing => string.Equals(existing, audience, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        audiences.Add(audience);
    }
}
