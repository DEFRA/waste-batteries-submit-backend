using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Marker. The upsert route. Defra ID and the allowed service still pass.
public sealed class EntraWriteRequirement : IAuthorizationRequirement;

// An Entra caller must hold the admin role and Submissions.Write. An ID token has no scp.
public sealed class EntraWriteAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<EntraWriteRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        EntraWriteRequirement requirement)
    {
        var entraCaller = context.User.Identities.Any(identity => EntraCaller.Is(identity, entra.CurrentValue));
        if (!entraCaller || context.User.Identities.Any(HasWriteAccess))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private bool HasWriteAccess(ClaimsIdentity identity) =>
        identity.HasClaim(EntraConfig.RoleClaim, entra.CurrentValue.RequiredRole)
        && identity.Claims.Any(claim =>
            claim.Type == "scp"
            && claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(EntraConfig.WriteScope, StringComparer.Ordinal));
}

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
