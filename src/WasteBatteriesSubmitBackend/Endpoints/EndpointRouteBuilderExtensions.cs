using System.Diagnostics.CodeAnalysis;
using WasteBatteriesSubmitBackend.Example.Endpoints;
using WasteBatteriesSubmitBackend.ExampleData.Endpoints;
using WasteBatteriesSubmitBackend.PomSubmission.Endpoints;

namespace WasteBatteriesSubmitBackend.Endpoints;

[ExcludeFromCodeCoverage]
public static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        // Each POM route sets its own policy. A group policy would combine with the
        // upsert Entra opt-in and refuse that caller.
        app.MapPomSubmissionEndpoints();

        // TEMPORARY: Remove before deploying
        app.MapExampleEndpoints().RequireAuthorization();
        app.MapExampleDataEndpoints().RequireAuthorization();

        return app;
    }
}
