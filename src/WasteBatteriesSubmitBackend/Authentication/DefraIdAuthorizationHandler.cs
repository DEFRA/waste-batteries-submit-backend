using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Authentication;

// Defra ID user check.
// AllowService is set on the AuthPolicies.DefraIdOrServiceOrEntraRead policy, so the obligations
// service token can pass this check.
// AllowedServiceHandler then requires that token to name the obligations service.
// AllowEntra is set on the AuthPolicies.DefraIdOrServiceOrEntraRead and AuthPolicies.DefraIdOrEntraWrite
// policy, it lets an Entra caller through.
// EntraScopeAuthorizationHandler then requires
// the scope named by that route's policy.
// The Defra ID policy leaves both false, so
// create, amend, and any new route refuse a service token and an Entra token.
public sealed class DefraIdRequirement(bool allowService = false, bool allowEntra = false) : IAuthorizationRequirement
{
    public bool AllowService { get; } = allowService;

    public bool AllowEntra { get; } = allowEntra;
}

public sealed class DefraIdAuthorizationHandler(IOptionsMonitor<EntraConfig> entra)
    : AuthorizationHandler<DefraIdRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        DefraIdRequirement requirement)
    {
        var authenticated = context.User.Identities.Where(identity => identity.IsAuthenticated).ToList();
        if (authenticated.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (!requirement.AllowEntra
            && authenticated.Any(identity => EntraCaller.Is(identity, entra.CurrentValue)))
        {
            return Task.CompletedTask;
        }

        if (!requirement.AllowService
            && authenticated.Any(identity => identity.AuthenticationType == AuthSchemes.Service))
        {
            return Task.CompletedTask;
        }

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
