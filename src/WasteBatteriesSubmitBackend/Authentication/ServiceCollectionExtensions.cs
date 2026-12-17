using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Diagnostics.CodeAnalysis;
using WasteBatteriesSubmitBackend.Config;
using WasteBatteriesSubmitBackend.Utils.Http;

namespace WasteBatteriesSubmitBackend.Authentication;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    // Makes RequestRefresh mark the cache stale, so the validation retry waits for the new keys.
    // The default refresh returns the cached keys and continues on a background thread, so the
    // request that noticed the new kid is still rejected. The wait between reads is config.
    private const string UpdateConfigAsBlockingSwitch = "Switch.Microsoft.IdentityModel.UpdateConfigAsBlocking";

    public static IServiceCollection AddAuthenticationAuthorization(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        // The handler caches the issuer's signing keys. On a kid mismatch it re-reads them and
        // checks this request again. Jwt:AutomaticRefreshInterval and Jwt:RefreshInterval set the cadence.
        AppContext.SetSwitch(UpdateConfigAsBlockingSwitch, true);

        var jwtConfig = configuration.GetRequiredSection("Jwt").Get<JwtConfig>()
                        ?? throw new InvalidOperationException("Jwt configuration is required.");

        services
            .AddOptions<JwtConfig>()
            .Bind(configuration.GetRequiredSection("Jwt"))
            .ValidateDataAnnotations()
            .Validate(config => !string.IsNullOrWhiteSpace(config.MetadataAddress), "Jwt:MetadataAddress is required.")
            .Validate(config => !string.IsNullOrWhiteSpace(config.Audience), "Jwt:Audience is required.")
            .Validate(
                config => config.AutomaticRefreshInterval >= JwtConfig.MinimumAutomaticRefreshInterval,
                $"Jwt:AutomaticRefreshInterval must be at least {JwtConfig.MinimumAutomaticRefreshInterval:c}.")
            .Validate(
                config => config.RefreshInterval >= JwtConfig.MinimumRefreshInterval,
                $"Jwt:RefreshInterval must be at least {JwtConfig.MinimumRefreshInterval:c}.")
            .ValidateOnStart();

        var authentication = services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MetadataAddress = jwtConfig.MetadataAddress;
                options.Audience = jwtConfig.Audience;
                options.RequireHttpsMetadata = jwtConfig.RequireHttpsMetadata;
                options.MapInboundClaims = false;
                options.RefreshOnIssuerKeyNotFound = true;
                options.AutomaticRefreshInterval = jwtConfig.AutomaticRefreshInterval;
                options.RefreshInterval = jwtConfig.RefreshInterval;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    NameClaimType = jwtConfig.UserIdClaim
                };
            });

        var serviceAuthSection = configuration.GetSection(ServiceAuthConfig.SectionName);
        if (!serviceAuthSection.Exists())
        {
            services.AddAuthorization();
            return services;
        }

        services.AddSingleton<IValidateOptions<ServiceAuthConfig>>(new ServiceAuthConfigValidator(environment));
        services
            .AddOptions<ServiceAuthConfig>()
            .Bind(serviceAuthSection)
            .PostConfigure(config => config.ApplyPlatformDefaults())
            .ValidateOnStart();

        var preview = serviceAuthSection.Get<ServiceAuthConfig>() ?? new ServiceAuthConfig();
        preview.ApplyPlatformDefaults();
        if (preview.IsDevelopment)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, DevelopmentServiceAuthHandler>(
                AuthSchemes.Service,
                _ => { });
        }
        else
        {
            // The signing-key document is on the public STS host, so this backchannel uses the CDP proxy.
            authentication.AddJwtBearer(AuthSchemes.Service, _ => { });
            services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ServiceJwtBearerConfigurer>();
        }

        var entraSection = configuration.GetSection(EntraConfig.SectionName);
        services.AddSingleton<IValidateOptions<EntraConfig>, EntraConfigValidator>();
        services
            .AddOptions<EntraConfig>()
            .Bind(entraSection)
            .ValidateOnStart();
        var entra = entraSection.Get<EntraConfig>() ?? new EntraConfig();
        var entraIssuer = entra.IsConfigured ? entra.ResolvedIssuer() : null;

        authentication.AddPolicyScheme(
            AuthSchemes.Selector,
            "Defra ID, service, or Entra ID",
            options =>
            {
                // Read on the request. One handler then checks the signature. The others do not run.
                options.ForwardDefaultSelector = context =>
                {
                    var entra = context.RequestServices.GetRequiredService<IOptionsMonitor<EntraConfig>>().CurrentValue;
                    var serviceAuth = context.RequestServices
                        .GetRequiredService<IOptionsMonitor<ServiceAuthConfig>>()
                        .CurrentValue;
                    return BearerSchemeSelector.Select(
                        context.Request.Headers.Authorization.ToString(),
                        entra.IsConfigured ? entra.ResolvedIssuer() : null,
                        serviceAuth.IsDevelopment ? null : serviceAuth.Issuer,
                        serviceAuth.IsDevelopment ? serviceAuth.DevToken : null);
                };
            });

        if (entraIssuer is not null)
        {
            // Signing keys are on login.microsoftonline.com, outside the VPC. The configurer
            // sends that request through the platform proxy. Options are built lazily, so this
            // does not call Entra at startup.
            authentication.AddJwtBearer(AuthSchemes.Entra, _ => { });
            services.AddSingleton<IConfigureOptions<JwtBearerOptions>, EntraJwtBearerConfigurer>();
        }

        services.AddSingleton<IAuthorizationHandler, AllowedServiceHandler>();
        services.AddSingleton<IAuthorizationHandler, DefraIdAuthorizationHandler>();
        services.AddSingleton<IAuthorizationHandler, EntraScopeAuthorizationHandler>();

        // The middleware authenticates the default scheme before authorization. That has to be
        // the selector, or the Defra ID handler also validates every Entra and service token.
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = AuthSchemes.Selector;
            options.DefaultAuthenticateScheme = AuthSchemes.Selector;
            options.DefaultChallengeScheme = AuthSchemes.Selector;
            options.DefaultForbidScheme = AuthSchemes.Selector;
        });

        // Defra ID is the default and the fallback. A route names another policy to allow
        // anyone else. A new route refuses an Entra token and a service token.
        var defraId = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new DefraIdRequirement())
            .Build();
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(defraId)
            .SetFallbackPolicy(defraId)
            .AddPolicy(AuthPolicies.DefraId, defraId)
            // Defra ID, the obligations service token, or Entra with Submissions.Read.
            .AddPolicy(AuthPolicies.DefraIdOrServiceOrEntraRead, policy =>
            {
                policy.AddAuthenticationSchemes(AuthSchemes.Selector);
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(
                    new AllowedServiceRequirement(),
                    new DefraIdRequirement(allowService: true, allowEntra: true),
                    new EntraScopeRequirement(EntraConfig.ReadScope));
            })
            // Defra ID, or Entra with Submissions.Write. DefraIdRequirement refuses a service token.
            .AddPolicy(AuthPolicies.DefraIdOrEntraWrite, policy =>
            {
                policy.AddAuthenticationSchemes(AuthSchemes.Selector);
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(
                    new DefraIdRequirement(allowEntra: true),
                    new EntraScopeRequirement(EntraConfig.WriteScope));
            });

        return services;
    }

    [ExcludeFromCodeCoverage]
    private sealed class ServiceAuthConfigValidator(IHostEnvironment environment) : IValidateOptions<ServiceAuthConfig>
    {
        public ValidateOptionsResult Validate(string? name, ServiceAuthConfig options)
        {
            var error = options.ValidationError(environment.EnvironmentName, CdpEnvironmentName());
            return error is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(error);
        }

        private static string? CdpEnvironmentName() => Environment.GetEnvironmentVariable("ENVIRONMENT");
    }

    [ExcludeFromCodeCoverage]
    private sealed class EntraConfigValidator : IValidateOptions<EntraConfig>
    {
        public ValidateOptionsResult Validate(string? name, EntraConfig options)
        {
            var error = options.ValidationError();
            return error is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(error);
        }
    }
}

[ExcludeFromCodeCoverage]
internal sealed class ServiceJwtBearerConfigurer(
    IOptions<ServiceAuthConfig> serviceAuth,
    IOptions<JwtConfig> jwt,
    ILoggerFactory loggerFactory) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, JwtBearerOptions options)
    {
        if (!string.Equals(name, AuthSchemes.Service, StringComparison.Ordinal))
        {
            return;
        }

        var config = serviceAuth.Value;
        options.MetadataAddress = config.OidcUrl;
        options.Audience = config.Audience;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.RefreshOnIssuerKeyNotFound = true;
        options.AutomaticRefreshInterval = jwt.Value.AutomaticRefreshInterval;
        options.RefreshInterval = jwt.Value.RefreshInterval;
        // OIDC and JWKS are outside the VPC. The platform proxy is HTTP_PROXY.
        options.BackchannelHttpHandler = ProxyHttpMessageHandler.Create(loggerFactory);
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = config.Issuer,
            ValidateAudience = true,
            ValidAudience = config.Audience,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            NameClaimType = "sub",
            ValidAlgorithms = ["RS256", "ES384"]
        };
    }
}

internal sealed class EntraJwtBearerConfigurer(
    IOptions<EntraConfig> entra,
    IOptions<JwtConfig> jwt,
    ILoggerFactory loggerFactory) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, JwtBearerOptions options)
    {
        if (!string.Equals(name, AuthSchemes.Entra, StringComparison.Ordinal))
        {
            return;
        }

        var config = entra.Value;
        options.MetadataAddress = config.MetadataAddress;
        options.Audience = config.Audience;
        options.RequireHttpsMetadata = config.RequireHttpsMetadata;
        options.MapInboundClaims = false;
        options.RefreshOnIssuerKeyNotFound = true;
        options.AutomaticRefreshInterval = jwt.Value.AutomaticRefreshInterval;
        options.RefreshInterval = jwt.Value.RefreshInterval;
        options.BackchannelHttpHandler = ProxyHttpMessageHandler.Create(loggerFactory);
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidAudiences = config.AcceptedAudiences(),
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            NameClaimType = EntraConfig.UserIdClaim,
            RoleClaimType = EntraConfig.RoleClaim
        };
    }
}
