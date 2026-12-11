using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WasteBatteriesSubmitBackend.Authentication;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Authentication;

public class EntraWriteAuthorizationHandlerTests
{
    [Fact]
    public async Task HandleAsync_AllowsDefraIdAndAnEntraCallerWithTheWriteScope()
    {
        var handler = new EntraWriteAuthorizationHandler(Options(new EntraConfig()));

        Assert.True(await Succeeds(handler, Identity("Bearer")));
        Assert.True(await Succeeds(
            handler,
            Identity(AuthSchemes.Entra, role: "admin", scope: "openid Submissions.Write")));
        Assert.False(await Succeeds(
            handler,
            Identity(AuthSchemes.Entra, role: "admin", scope: "Obligations.Read")));
        Assert.False(await Succeeds(handler, Identity(AuthSchemes.Entra, role: "admin")));
        Assert.False(await Succeeds(handler, Identity(AuthSchemes.Entra, scope: "Submissions.Write")));
        Assert.False(await Succeeds(handler, Identity(ServiceAuthDefaults.Scheme)));
    }

    [Fact]
    public async Task HandleAsync_TreatsATenantIdClaimAsAnEntraCaller()
    {
        var handler = new EntraWriteAuthorizationHandler(Options(new EntraConfig()));
        var claims = new List<Claim>
        {
            new("tid", "tenant"),
            new(EntraConfig.RoleClaim, "admin"),
            new("scp", "Submissions.Write")
        };

        Assert.True(await Succeeds(handler, new ClaimsIdentity(claims, "Bearer")));

        claims.RemoveAt(2);
        Assert.False(await Succeeds(handler, new ClaimsIdentity(claims, "Bearer")));
    }

    private static ClaimsIdentity Identity(string authenticationType, string? role = null, string? scope = null)
    {
        var claims = new List<Claim>();
        if (role is not null)
        {
            claims.Add(new Claim(EntraConfig.RoleClaim, role));
        }

        if (scope is not null)
        {
            claims.Add(new Claim("scp", scope));
        }

        return new ClaimsIdentity(claims, authenticationType);
    }

    private static async Task<bool> Succeeds(EntraWriteAuthorizationHandler handler, ClaimsIdentity identity)
    {
        var context = new AuthorizationHandlerContext(
            [new EntraWriteRequirement()],
            new ClaimsPrincipal(identity),
            null);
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
