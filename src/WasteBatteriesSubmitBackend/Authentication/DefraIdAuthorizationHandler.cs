using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Marker. The two POM GET routes. An Entra caller fails. A service caller is decided separately.
public sealed class DefraIdRequirement : IAuthorizationRequirement;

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
