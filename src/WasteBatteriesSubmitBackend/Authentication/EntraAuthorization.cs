using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Marker. POM routes use this. An Entra caller fails. A service caller is decided separately.
public sealed class DefraIdRequirement : IAuthorizationRequirement;

// Marker. The default and fallback policies. An Entra or service caller fails.
public sealed class DefraIdUserRequirement : IAuthorizationRequirement;

public sealed class DefraIdAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<DefraIdRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        DefraIdRequirement requirement)
    {
        if (context.User.Identities.Any(identity => identity.IsAuthenticated)
            && !context.User.Identities.Any(identity => EntraCaller.Is(identity, entra.CurrentValue)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

// Succeeds for an authenticated Defra ID user. An Entra or service caller fails.
public sealed class DefraIdUserAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<DefraIdUserRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        DefraIdUserRequirement requirement)
    {
        var authenticated = context.User.Identities.Where(identity => identity.IsAuthenticated).ToList();
        if (authenticated.Count > 0
            && authenticated.All(identity => !EntraCaller.Is(identity, entra.CurrentValue))
            && authenticated.All(identity => identity.AuthenticationType != ServiceAuthDefaults.Scheme))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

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
