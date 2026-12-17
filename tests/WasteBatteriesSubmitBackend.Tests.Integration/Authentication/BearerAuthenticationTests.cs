using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using WasteBatteriesSubmitBackend.Authentication;
using WasteBatteriesSubmitBackend.Models;
using WasteBatteriesSubmitBackend.PomSubmission.Models;
using WasteBatteriesSubmitBackend.PomSubmission.Models.Requests;
using WasteBatteriesSubmitBackend.PomSubmission.Models.Responses;
using WasteBatteriesSubmitBackend.PomSubmission.Services;

namespace WasteBatteriesSubmitBackend.Tests.Integration.Authentication;

// Real JwtBearer pipeline, with signing keys supplied in-process. No metadata call.
public sealed class BearerAuthenticationTests : IDisposable
{
    private const string DefraIssuer = "https://idp.test";
    private const string DefraAudience = "defra-audience";
    private const string EntraIssuer = "https://login.microsoftonline.com/tenant/v2.0";
    private const string EntraClientId = "admin-client";
    private const string ServiceIssuer = "https://cdp.example";
    private const string ServiceAudience = "waste-batteries-submit-backend";
    private const string AllowedService = "waste-batteries-obligations-be";
    private const string GraphAudience = "00000003-0000-0000-c000-000000000000";
    private const string UpsertPath = "/pom-submissions/upsert-batch";
    private const string ListPath = "/pom-submissions?compliancePeriodYears=2024";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "test-key" };
    private readonly WebApplicationFactory<Program> _factory;

    public BearerAuthenticationTests()
    {
        var signingKey = _key;
        _factory = Factory(logs: null, signingKey);
    }

    [Fact]
    public async Task Upsert_WithAnEntraAccessToken_ReturnsTheResults()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "openid Submissions.Write"),
            "[]");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Upsert_WithTheScopedAudience_ReturnsTheResults()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(
                EntraIssuer,
                "api://" + EntraClientId + "/Submissions.Write",
                role: "admin",
                scope: "Submissions.Write"),
            "[]");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithADefraIdToken_ReturnsTheResults()
    {
        var response = await Send(HttpMethod.Post, UpsertPath, Token(DefraIssuer, DefraAudience), "[]");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithTheDevelopmentServiceToken_ReturnsThePage()
    {
        var response = await Send(HttpMethod.Get, ListPath, "local-obligations-to-submit");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithTheDevelopmentServiceToken_IsForbidden()
    {
        var response = await Send(HttpMethod.Post, UpsertPath, "local-obligations-to-submit", "[]");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithTheDevelopmentServiceToken_IsForbidden()
    {
        var response = await Send(HttpMethod.Post, "/pom-submissions", "local-obligations-to-submit", "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patch_WithTheDevelopmentServiceToken_IsForbidden()
    {
        var response = await Send(HttpMethod.Patch, "/pom-submissions", "local-obligations-to-submit", "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAnEntraIdToken_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, role: "admin"),
            "[]");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAnEntraTokenForAnotherScope_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "Obligations.Read"),
            "[]");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAnEntraTokenMissingTheAdminRole_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, scope: "Submissions.Write"),
            "[]");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAnExpiredEntraToken_IsRejected()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "Submissions.Write", expires: DateTime.UtcNow.AddHours(-1)),
            "[]");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAGraphEntraToken_IsRejected()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, GraphAudience, role: "admin", scope: "User.Read"),
            "[]");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithAnEntraReadToken_ReturnsThePage()
    {
        var response = await Send(
            HttpMethod.Get,
            ListPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "openid Submissions.Read"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"items\":[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_WithTheReadScopedAudience_ReturnsThePage()
    {
        var response = await Send(
            HttpMethod.Get,
            ListPath,
            Token(
                EntraIssuer,
                "api://" + EntraClientId + "/Submissions.Read",
                role: "admin",
                scope: "Submissions.Read"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetById_WithAnEntraReadToken_IsAuthorized()
    {
        var response = await Send(
            HttpMethod.Get,
            "/pom-submissions/missing-id",
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "Submissions.Read Submissions.Write"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithAnEntraWriteToken_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Get,
            ListPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "openid Submissions.Write"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithAnEntraReadTokenMissingTheAdminRole_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Get,
            ListPath,
            Token(EntraIssuer, EntraClientId, scope: "Submissions.Read"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upsert_WithAnEntraReadToken_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Post,
            UpsertPath,
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "openid Submissions.Read"),
            "[]");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithAnEntraAccessToken_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Post,
            "/pom-submissions",
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "Submissions.Write"),
            "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patch_WithAnEntraAccessToken_IsForbidden()
    {
        var response = await Send(
            HttpMethod.Patch,
            "/pom-submissions",
            Token(EntraIssuer, EntraClientId, role: "admin", scope: "Submissions.Write"),
            "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithADefraIdToken_ReturnsThePage()
    {
        var response = await Send(HttpMethod.Get, ListPath, Token(DefraIssuer, DefraAudience));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"items\":[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upsert_WithAnEntraToken_DoesNotLogTheOtherHandlers()
    {
        var logs = new LogCollector();
        using var factory = AwsFactory(logs, _key);
        var response = await Send(factory, Token(EntraIssuer, EntraClientId, role: "admin", scope: "Submissions.Write"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertOnlySchemeLogged(logs.Text(), AuthSchemes.Entra);
    }

    [Fact]
    public async Task Upsert_WithADefraIdToken_DoesNotLogTheOtherHandlers()
    {
        var logs = new LogCollector();
        using var factory = AwsFactory(logs, _key);
        var response = await Send(factory, Token(DefraIssuer, DefraAudience));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertOnlySchemeLogged(logs.Text(), AuthSchemes.DefraId);
    }

    [Fact]
    public async Task Get_WithAnAwsStsToken_DoesNotLogTheOtherHandlers()
    {
        var logs = new LogCollector();
        using var factory = AwsFactory(logs, _key);
        var response = await Send(
            factory,
            Token(
                ServiceIssuer,
                ServiceAudience,
                subject: "arn:aws:iam::000000000000:role/" + AllowedService),
            HttpMethod.Get,
            ListPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertOnlySchemeLogged(logs.Text(), AuthSchemes.Service);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _key.Rsa?.Dispose();
    }

    private static async Task<HttpResponseMessage> Send(
        WebApplicationFactory<Program> factory,
        string token,
        HttpMethod? method = null,
        string? path = null)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(method ?? HttpMethod.Post, path ?? UpsertPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (request.Method == HttpMethod.Post)
        {
            request.Content = new StringContent("[]", Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static void AssertOnlySchemeLogged(string text, string scheme)
    {
        var lines = text.Split('\n');
        Assert.Contains("Successfully validated the token", text, StringComparison.Ordinal);
        Assert.Equal(0, Count(text, "Failed to validate the token"));
        Assert.Contains(
            lines,
            line => line.Contains(
                "AuthenticationScheme: " + scheme + " was successfully authenticated",
                StringComparison.Ordinal));
        foreach (var other in new[] { AuthSchemes.DefraId, AuthSchemes.Entra, AuthSchemes.Service })
        {
            if (other == scheme)
            {
                continue;
            }

            Assert.DoesNotContain(
                lines,
                line => line.Contains("AuthenticationScheme: " + other + " ", StringComparison.Ordinal)
                    || line.StartsWith(other + " was not authenticated", StringComparison.Ordinal));
        }
    }

    private static int Count(string text, string value) => text.Split(value).Length - 1;

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, string? json = null)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private string Token(
        string issuer,
        string audience,
        string? role = null,
        string? scope = null,
        string? subject = null,
        DateTime? expires = null)
    {
        var claims = new List<Claim> { new("oid", "user-1"), new("sub", subject ?? "user-1") };
        if (role is not null)
        {
            claims.Add(new Claim("roles", role));
        }

        if (scope is not null)
        {
            claims.Add(new Claim("scp", scope));
        }

        var expiry = expires ?? DateTime.UtcNow.AddMinutes(5);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            notBefore: expiry.AddMinutes(-10),
            expires: expiry,
            signingCredentials: new SigningCredentials(_key, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static void UseLocalKeys(JwtBearerOptions options, RsaSecurityKey key, string issuer, string? audience = null)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = issuer };
        configuration.SigningKeys.Add(key);
        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        options.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
        options.TokenValidationParameters.ValidIssuer = issuer;
        if (audience is not null)
        {
            options.TokenValidationParameters.ValidAudience = audience;
        }
    }

    private static WebApplicationFactory<Program> Factory(LogCollector? logs, RsaSecurityKey key) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:MetadataAddress"] = $"{DefraIssuer}/.well-known/openid-configuration",
                    ["Jwt:Audience"] = DefraAudience,
                    ["Jwt:RequireHttpsMetadata"] = "true",
                    ["Entra:MetadataAddress"] = $"{EntraIssuer}/.well-known/openid-configuration",
                    ["Entra:Audience"] = EntraClientId,
                    ["Entra:RequiredRole"] = "admin",
                    ["Entra:RequireHttpsMetadata"] = "true",
                    ["PomSubmissionOutboxRelay:Enabled"] = "false"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IPomSubmissionService, EmptySubmissions>();
                services.PostConfigure<JwtBearerOptions>(AuthSchemes.DefraId, options =>
                    UseLocalKeys(options, key, DefraIssuer, DefraAudience));
                services.PostConfigure<JwtBearerOptions>(AuthSchemes.Entra, options =>
                    UseLocalKeys(options, key, EntraIssuer));
                if (logs is not null)
                {
                    services.AddSingleton<ILoggerFactory>(_ =>
                        LoggerFactory.Create(logging =>
                        {
                            logging.AddProvider(logs);
                            logging.SetMinimumLevel(LogLevel.Debug);
                        }));
                }
            });
        });

    private static readonly object s_serviceAuthEnvironment = new();

    // The service handler is chosen while the host starts. Environment variables are already
    // loaded then. The in-memory values are visible to options afterwards.
    private static WebApplicationFactory<Program> AwsFactory(LogCollector logs, RsaSecurityKey key)
    {
        lock (s_serviceAuthEnvironment)
        {
            var previous = new Dictionary<string, string?>();
            Set("ServiceAuth__Mode", "Aws");
            Set("ServiceAuth__Issuer", ServiceIssuer);
            Set("ServiceAuth__OidcUrl", $"{ServiceIssuer}/.well-known/openid-configuration");
            Set("ServiceAuth__Audience", ServiceAudience);
            Set("ServiceAuth__AllowedService", AllowedService);
            try
            {
                var factory = CreateAwsFactory(logs, key);
                _ = factory.Services;
                return factory;
            }
            finally
            {
                foreach (var pair in previous)
                {
                    Environment.SetEnvironmentVariable(pair.Key, pair.Value);
                }
            }

            void Set(string name, string value)
            {
                previous[name] = Environment.GetEnvironmentVariable(name);
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }

    private static WebApplicationFactory<Program> CreateAwsFactory(LogCollector logs, RsaSecurityKey key) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:MetadataAddress"] = $"{DefraIssuer}/.well-known/openid-configuration",
                    ["Jwt:Audience"] = DefraAudience,
                    ["Jwt:RequireHttpsMetadata"] = "true",
                    ["Entra:MetadataAddress"] = $"{EntraIssuer}/.well-known/openid-configuration",
                    ["Entra:Audience"] = EntraClientId,
                    ["Entra:RequiredRole"] = "admin",
                    ["Entra:RequireHttpsMetadata"] = "true",
                    ["ServiceAuth:Mode"] = "Aws",
                    ["ServiceAuth:Issuer"] = ServiceIssuer,
                    ["ServiceAuth:OidcUrl"] = $"{ServiceIssuer}/.well-known/openid-configuration",
                    ["ServiceAuth:Audience"] = ServiceAudience,
                    ["ServiceAuth:AllowedService"] = AllowedService,
                    ["PomSubmissionOutboxRelay:Enabled"] = "false"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IPomSubmissionService, EmptySubmissions>();
                services.PostConfigure<JwtBearerOptions>(AuthSchemes.DefraId, options =>
                    UseLocalKeys(options, key, DefraIssuer, DefraAudience));
                services.PostConfigure<JwtBearerOptions>(AuthSchemes.Entra, options =>
                    UseLocalKeys(options, key, EntraIssuer));
                services.PostConfigure<JwtBearerOptions>(AuthSchemes.Service, options =>
                    UseLocalKeys(options, key, ServiceIssuer, ServiceAudience));
                services.AddSingleton<ILoggerFactory>(_ =>
                    LoggerFactory.Create(logging =>
                    {
                        logging.AddProvider(logs);
                        logging.SetMinimumLevel(LogLevel.Debug);
                    }));
            });
        });

    private sealed class EmptySubmissions : IPomSubmissionService
    {
        public Task<PomSubmissionModel> CreateAsync(PomSubmissionRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PomSubmissionModel> AmendAsync(PomSubmissionRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PomSubmissionUpsertResult>> UpsertBatchAsync(
            List<PomSubmissionRequest> requests,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PomSubmissionUpsertResult>>([]);

        public Task<PomSubmissionModel?> GetAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<PomSubmissionModel?>(null);

        public Task<PaginatedList<PomSubmissionModel>> GetAsync(
            PomSubmissionFilterRequest request,
            bool gzipResponse,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PaginatedList<PomSubmissionModel>([], 0, 1, 1));
    }

    private sealed class LogCollector : ILoggerProvider
    {
        private readonly List<string> _messages = [];

        public string Text()
        {
            lock (_messages)
            {
                return string.Join('\n', _messages);
            }
        }

        public ILogger CreateLogger(string categoryName) => new Collector(_messages);

        public void Dispose()
        {
        }

        private sealed class Collector(List<string> messages) : ILogger
        {
            public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (messages)
                {
                    messages.Add(formatter(state, exception));
                }
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
