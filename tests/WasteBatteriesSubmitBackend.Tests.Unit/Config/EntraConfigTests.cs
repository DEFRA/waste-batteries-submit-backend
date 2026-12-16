using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Config;

public class EntraConfigTests
{
    [Fact]
    public void AcceptedAudiences_IncludesTheReadAndWriteScopes()
    {
        var config = new EntraConfig { Audience = "api://admin-client/Submissions.Write" };

        Assert.Equal(
            [
                "api://admin-client/Submissions.Write",
                "admin-client",
                "api://admin-client",
                "api://admin-client/Submissions.Read"
            ],
            config.AcceptedAudiences());
    }

    [Fact]
    public void AcceptedAudiences_SkipsABlankAudience()
    {
        var config = new EntraConfig { Audience = " " };

        Assert.Empty(config.AcceptedAudiences());
    }

    [Fact]
    public void ResolvedIssuer_UsesTheConfiguredIssuer()
    {
        var config = new EntraConfig { Issuer = " https://login.example/tenant/ " };

        Assert.Equal("https://login.example/tenant", config.ResolvedIssuer());
    }

    [Fact]
    public void ResolvedIssuer_WhenTheMetadataAddressIsNotOpenIdConfiguration_ReturnsNull()
    {
        var config = new EntraConfig { MetadataAddress = "https://login.example/tenant" };

        Assert.Null(config.ResolvedIssuer());
    }

    [Fact]
    public void ValidationError_WhenAudienceIsBlank_NamesTheAudience()
    {
        var config = Configured(audience: " ");

        Assert.Equal(
            "Entra:Audience is required when Entra:MetadataAddress is set.",
            config.ValidationError());
    }

    [Fact]
    public void ValidationError_WhenRequiredRoleIsBlank_NamesTheRole()
    {
        var config = Configured(requiredRole: " ");

        Assert.Equal(
            "Entra:RequiredRole is required when Entra is configured.",
            config.ValidationError());
    }

    [Fact]
    public void ValidationError_WhenTheIssuerCannotBeDerived_NamesTheIssuer()
    {
        var config = Configured(metadataAddress: "https://login.example/tenant");

        Assert.Equal(
            "Entra:Issuer could not be derived from Entra:MetadataAddress. Set Entra:Issuer.",
            config.ValidationError());
    }

    private static EntraConfig Configured(
        string metadataAddress = "https://login.example/tenant/v2.0/.well-known/openid-configuration",
        string audience = "api://admin-panel",
        string requiredRole = "admin") =>
        new()
        {
            MetadataAddress = metadataAddress,
            Audience = audience,
            RequiredRole = requiredRole
        };
}
