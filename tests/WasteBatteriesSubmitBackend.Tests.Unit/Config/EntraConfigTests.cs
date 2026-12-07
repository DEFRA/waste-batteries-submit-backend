using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Config;

public class EntraConfigTests
{
    [Fact]
    public void AcceptedAudiences_IncludesTheWriteScope()
    {
        var config = new EntraConfig { Audience = "api://admin-client/Submissions.Write" };

        Assert.Equal(
            ["api://admin-client/Submissions.Write", "admin-client", "api://admin-client"],
            config.AcceptedAudiences());
    }
}
