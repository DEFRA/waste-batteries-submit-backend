using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using WasteBatteriesSubmitBackend.Authentication;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Authentication;

public class EntraAuthenticationTests
{
    private const string EntraIssuer = "https://login.microsoftonline.com/tenant/v2.0";
    private const string ServiceIssuer = "https://sts.example/token";

    [Fact]
    public void AcceptedAudiences_IncludesTheWriteScope()
    {
        var config = new EntraConfig { Audience = "api://admin-client/Submissions.Write" };

        Assert.Equal(
            ["api://admin-client/Submissions.Write", "admin-client", "api://admin-client"],
            config.AcceptedAudiences());
    }

    [Theory]
    [InlineData("Bearer local-token", ServiceAuthDefaults.Scheme)]
    [InlineData(null, AuthSchemes.DefraId)]
    [InlineData("Bearer ", AuthSchemes.DefraId)]
    [InlineData("Bearer not-a-jwt", AuthSchemes.DefraId)]
    public void Select_RoutesTheDevelopmentTokenAndUnreadableValues(string? authorization, string scheme)
    {
        var selected = BearerSchemeSelector.Select(authorization, EntraIssuer, ServiceIssuer, "local-token");

        Assert.Equal(scheme, selected);
    }

    [Fact]
    public void Select_RoutesAnEntraIssuerToEntra()
    {
        var selected = BearerSchemeSelector.Select(
            "Bearer " + Jwt(EntraIssuer),
            EntraIssuer,
            ServiceIssuer,
            "local-token");

        Assert.Equal(AuthSchemes.Entra, selected);
    }

    [Fact]
    public void Select_RoutesTheServiceIssuerToTheService()
    {
        var selected = BearerSchemeSelector.Select(
            "Bearer " + Jwt(ServiceIssuer),
            EntraIssuer,
            ServiceIssuer,
            "local-token");

        Assert.Equal(ServiceAuthDefaults.Scheme, selected);
    }

    [Fact]
    public void Select_RoutesAnyOtherIssuerToDefraId()
    {
        var selected = BearerSchemeSelector.Select(
            "Bearer " + Jwt("https://idp.example"),
            EntraIssuer,
            ServiceIssuer,
            "local-token");

        Assert.Equal(AuthSchemes.DefraId, selected);
    }

    [Fact]
    public async Task DefraIdPolicy_AllowsADefraCallerAndRefusesEntra()
    {
        var handler = new DefraIdAuthorizationHandler(Options(new EntraConfig()));

        Assert.True(await Succeeds(handler, new DefraIdRequirement(), Identity("Bearer")));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), Identity(AuthSchemes.Entra)));
        Assert.False(await Succeeds(handler, new DefraIdRequirement(), new ClaimsIdentity()));

        var users = new DefraIdUserAuthorizationHandler(Options(new EntraConfig()));
        Assert.True(await Succeeds(users, new DefraIdUserRequirement(), Identity("Bearer")));
        Assert.False(await Succeeds(users, new DefraIdUserRequirement(), Identity(AuthSchemes.Entra)));
        Assert.False(await Succeeds(users, new DefraIdUserRequirement(), Identity(ServiceAuthDefaults.Scheme)));
    }

    [Fact]
    public async Task EntraWritePolicy_AllowsDefraIdAndAnEntraCallerWithTheWriteScope()
    {
        var handler = new EntraWriteAuthorizationHandler(Options(new EntraConfig()));

        Assert.True(await Succeeds(handler, new EntraWriteRequirement(), Identity("Bearer")));
        Assert.True(await Succeeds(
            handler,
            new EntraWriteRequirement(),
            Identity(AuthSchemes.Entra, role: "admin", scope: "openid Submissions.Write")));
        Assert.False(await Succeeds(
            handler,
            new EntraWriteRequirement(),
            Identity(AuthSchemes.Entra, role: "admin", scope: "Obligations.Read")));
        Assert.False(await Succeeds(
            handler,
            new EntraWriteRequirement(),
            Identity(AuthSchemes.Entra, role: "admin")));
        Assert.False(await Succeeds(
            handler,
            new EntraWriteRequirement(),
            Identity(AuthSchemes.Entra, scope: "Submissions.Write")));
    }

    private static string Jwt(string issuer)
    {
        using var rsa = RSA.Create(2048);
        var token = new JwtSecurityToken(
            issuer,
            "audience",
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new RsaSecurityKey(rsa),
                SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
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

    private static async Task<bool> Succeeds<TRequirement>(
        AuthorizationHandler<TRequirement> handler,
        TRequirement requirement,
        ClaimsIdentity identity)
        where TRequirement : IAuthorizationRequirement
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
