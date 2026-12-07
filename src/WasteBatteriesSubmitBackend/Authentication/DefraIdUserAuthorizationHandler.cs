using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Marker. The default and fallback policies. An Entra or service caller fails.
public sealed class DefraIdUserRequirement : IAuthorizationRequirement;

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
