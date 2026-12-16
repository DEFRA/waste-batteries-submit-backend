using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Authentication;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Authentication;

public class DefraIdAuthorizationHandlerTests
{
    [Fact]
    public async Task HandleAsync_AllowsADefraCallerAndRefusesEntraAndTheService()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));

        Assert.True(await Succeeds(handler, new DefraIdRequirement(), Identity("Bearer")));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), Identity(AuthSchemes.Entra)));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), Identity(AuthSchemes.Service)));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), new ClaimsIdentity()));
    }

    [Fact]
    public async Task HandleAsync_WhenServiceIsAllowed_LetsTheServiceThroughAndStillRefusesEntra()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));
        var requirement = new DefraIdRequirement(allowService: true);

        Assert.True(await Succeeds(handler, requirement, Identity(AuthSchemes.Service)));
        Assert.False(await Succeeds(handler, requirement, Identity(AuthSchemes.Entra)));
    }

    [Fact]
    public async Task HandleAsync_WhenEntraIsAllowed_LetsAnEntraCallerThroughAndStillRefusesTheService()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));
        var requirement = new DefraIdRequirement(allowEntra: true);

        Assert.True(await Succeeds(handler, requirement, Identity(AuthSchemes.Entra)));
        Assert.False(await Succeeds(handler, requirement, Identity(AuthSchemes.Service)));
    }

    [Fact]
    public async Task HandleAsync_WhenServiceAndEntraAreAllowed_LetsBothThrough()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));
        var requirement = new DefraIdRequirement(allowService: true, allowEntra: true);

        Assert.True(await Succeeds(handler, requirement, Identity(AuthSchemes.Service)));
        Assert.True(await Succeeds(handler, requirement, Identity(AuthSchemes.Entra)));
        Assert.True(await Succeeds(handler, requirement, Identity("Bearer")));
    }

    private static ClaimsIdentity Identity(string authenticationType) => new(authenticationType);

    private static async Task<bool> Succeeds(
        DefraIdAuthorizationHandler handler,
        DefraIdRequirement requirement,
        ClaimsIdentity identity)
    {
        var context = new AuthorizationHandlerContext([requirement], new ClaimsPrincipal(identity), null);
        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    private static IOptionsMonitor<EntraConfig> Options(EntraConfig config) => new FixedEntraOptions(config);

    private sealed class FixedEntraOptions(EntraConfig value) : IOptionsMonitor<EntraConfig>
    {
        public EntraConfig CurrentValue => value;

        public EntraConfig Get(string? name) => value;

        public IDisposable? OnChange(Action<EntraConfig, string?> listener) => null;
    }
}
