using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using WasteBatteriesSubmitBackend.Authentication;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Authentication;

public class BearerSchemeSelectorTests
{
    private const string EntraIssuer = "https://login.microsoftonline.com/tenant/v2.0";
    private const string ServiceIssuer = "https://sts.example/token";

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
    public void Select_WhenTheEntraIssuerIsBlank_RoutesToDefraId()
    {
        var selected = BearerSchemeSelector.Select(
            "Bearer " + Jwt("https://login.microsoftonline.com/tenant/v2.0"),
            " ",
            null,
            null);

        Assert.Equal(AuthSchemes.DefraId, selected);
    }

    [Fact]
    public void Select_WhenTheTokenIssuerIsNotAUri_RoutesToDefraId()
    {
        var selected = BearerSchemeSelector.Select(
            "Bearer " + Jwt("not-a-uri"),
            EntraIssuer,
            null,
            null);

        Assert.Equal(AuthSchemes.DefraId, selected);
    }

    [Fact]
    public void Select_RoutesAMalformedBearerTokenToDefraId()
    {
        var selected = BearerSchemeSelector.Select("Bearer %%%.%%%.%%%", EntraIssuer, ServiceIssuer, null);

        Assert.Equal(AuthSchemes.DefraId, selected);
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
}
