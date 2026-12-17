using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// A caller who is not Entra passes here. DefraIdRequirement decides whether that
// caller is allowed. An Entra ID token has no scp, so it fails this check.
public sealed class EntraScopeRequirement(string scope) : IAuthorizationRequirement
{
    public string Scope { get; } = scope;
}

public sealed class EntraScopeAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<EntraScopeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        EntraScopeRequirement requirement)
    {
        var authenticated = context.User.Identities.Where(identity => identity.IsAuthenticated).ToList();
        var entraCaller = authenticated.Any(identity => EntraCaller.Is(identity, entra.CurrentValue));
        if (!entraCaller || authenticated.Any(identity => HasScope(identity, requirement.Scope)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private bool HasScope(ClaimsIdentity identity, string scope) =>
        identity.HasClaim(EntraConfig.RoleClaim, entra.CurrentValue.RequiredRole)
        && identity.Claims.Any(claim =>
            claim.Type == "scp"
            && claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(scope, StringComparer.Ordinal));
}
