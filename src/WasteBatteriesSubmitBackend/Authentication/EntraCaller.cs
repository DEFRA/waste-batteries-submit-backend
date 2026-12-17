using System.Security.Claims;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// JwtBearer does not put the scheme name on the identity. Entra tokens carry tid,
// or an iss that matches this environment's Entra issuer. Defra ID tokens do not.
internal static class EntraCaller
{
    public static bool Is(ClaimsIdentity identity, EntraConfig entra)
    {
        if (!identity.IsAuthenticated)
        {
            return false;
        }

        if (string.Equals(identity.AuthenticationType, AuthSchemes.Entra, StringComparison.Ordinal))
        {
            return true;
        }

        if (identity.HasClaim(claim => claim.Type == "tid" && !string.IsNullOrWhiteSpace(claim.Value)))
        {
            return true;
        }

        var issuer = entra.ResolvedIssuer();
        return issuer is not null
            && identity.HasClaim(claim =>
                claim.Type == "iss"
                && string.Equals(claim.Value.Trim().TrimEnd('/'), issuer, StringComparison.OrdinalIgnoreCase));
    }
}
