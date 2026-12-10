using Swashbuckle.AspNetCore.SwaggerUI;
using System.Diagnostics.CodeAnalysis;
using WasteBatteriesSubmitBackend.Config;

namespace WasteBatteriesSubmitBackend.OpenApi;

[ExcludeFromCodeCoverage]
public static class WebApplicationExtensions
{
    // Swagger UI is middleware, not an endpoint, so AllowAnonymous does not apply to it.
    // Register it before UseAuthorization. A fallback policy would otherwise challenge
    // an anonymous reader of /swagger.
    public static WebApplication UseSwaggerUi(this WebApplication app)
    {
        if (!SwaggerUiGating.ShouldEnableSwaggerUi(app.Environment, app.Configuration))
        {
            return app;
        }

        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", BearerSecuritySchemeTransformer.DocumentTitle);
            options.RoutePrefix = "swagger";
        });

        return app;
    }

    public static WebApplication MapApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();

        if (SwaggerUiGating.ShouldEnableSwaggerUi(app.Environment, app.Configuration))
        {
            app.MapGet("/", () => Results.Redirect("/swagger"))
                .AllowAnonymous()
                .ExcludeFromDescription();
        }

        return app;
    }
}
