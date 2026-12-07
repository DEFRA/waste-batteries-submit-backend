using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Defra ID user check. An Entra caller fails.
// AllowService is set on the two GET routes so the obligations service token can pass this
// check. AllowedServiceHandler then requires that token to name the obligations service.
// The default and fallback leave it false, so create, amend, and any new route refuse a service token.
public sealed class DefraIdRequirement(bool allowService = false) : IAuthorizationRequirement
{
    public bool AllowService { get; } = allowService;
}

public sealed class DefraIdAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<DefraIdRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        DefraIdRequirement requirement)
    {
        var authenticated = context.User.Identities.Where(identity => identity.IsAuthenticated).ToList();
        if (authenticated.Count == 0
            || authenticated.Any(identity => EntraCaller.Is(identity, entra.CurrentValue)))
        {
            return Task.CompletedTask;
        }

        if (!requirement.AllowService
            && authenticated.Any(identity => identity.AuthenticationType == ServiceAuthDefaults.Scheme))
        {
            return Task.CompletedTask;
        }

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
