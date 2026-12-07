using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Authentication;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Authentication;

public class DefraIdAuthorizationHandlerTests
{
    [Fact]
    public async Task HandleAsync_AllowsADefraCallerAndRefusesEntra()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));

        Assert.True(await Succeeds(handler, new DefraIdRequirement(), Identity("Bearer")));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), Identity(AuthSchemes.Entra)));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), new ClaimsIdentity()));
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
