using System.Diagnostics.CodeAnalysis;
using WasteBatteriesSubmitBackend.PomSubmission.Endpoints;

namespace WasteBatteriesSubmitBackend.Endpoints;

[ExcludeFromCodeCoverage]
public static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        // Each POM route names its own policy. A group policy is added to the route
        // policy, and both have to pass, so it would refuse callers the route allows.
        app.MapPomSubmissionEndpoints();

        return app;
    }
}
