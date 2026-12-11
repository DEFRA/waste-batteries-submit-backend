using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace WasteBatteriesSubmitBackend.Authentication;

// Picks one handler. The others do not validate the token and do not log a failure.
internal static class BearerSchemeSelector
{
    private static readonly string[] s_entraHosts = ["login.microsoftonline.com", "sts.windows.net"];

    public static string Select(
        string? authorization,
        string? entraIssuer,
        string? serviceIssuer,
        string? developmentServiceToken)
    {
        if (DevelopmentServiceToken.Matches(authorization, developmentServiceToken ?? string.Empty))
        {
            return ServiceAuthDefaults.Scheme;
        }

        var token = Read(authorization);
        if (token is null)
        {
            return AuthSchemes.DefraId;
        }

        if (IsEntraIssuer(token.Issuer, entraIssuer))
        {
            return AuthSchemes.Entra;
        }

        if (!string.IsNullOrWhiteSpace(serviceIssuer)
            && string.Equals(Normalize(token.Issuer), Normalize(serviceIssuer), StringComparison.OrdinalIgnoreCase))
        {
            return ServiceAuthDefaults.Scheme;
        }

        return AuthSchemes.DefraId;
    }

    internal static bool IsEntraIssuer(string? tokenIssuer, string? entraIssuer)
    {
        if (string.IsNullOrWhiteSpace(tokenIssuer) || string.IsNullOrWhiteSpace(entraIssuer))
        {
            return false;
        }

        if (string.Equals(Normalize(tokenIssuer), Normalize(entraIssuer), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!Uri.TryCreate(tokenIssuer, UriKind.Absolute, out var issuer))
        {
            return false;
        }

        return s_entraHosts.Any(host => issuer.Host.Equals(host, StringComparison.OrdinalIgnoreCase));
    }

    private static JwtSecurityToken? Read(string? authorization)
    {
        const string prefix = "Bearer ";
        if (string.IsNullOrWhiteSpace(authorization)
            || !authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization[prefix.Length..].Trim();
        if (token.Length == 0)
        {
            return null;
        }

        try
        {
            return new JwtSecurityTokenHandler().ReadJwtToken(token);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (SecurityTokenException)
        {
            return null;
        }
    }

    private static string Normalize(string issuer) => issuer.Trim().TrimEnd('/');
}
