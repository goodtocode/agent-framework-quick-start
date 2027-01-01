using Goodtocode.AgentStart.Presentation.Web.Library.Auth.Middleware;
using Goodtocode.AgentStart.Presentation.Web.Library.Auth.Services;
using Goodtocode.AgentStart.Presentation.Web.Options;
using Goodtocode.SecuredHttpClient.Middleware;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Identity.Web;

namespace Goodtocode.AgentStart.Presentation.Web;

public static class ConfigureServicesAuth
{
    private struct TokenRoleClaimTypes
    {
        public const string Roles = "roles";
        public const string Groups = "groups";
    }

    public static void AddAuthenticationForDownstream(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EntraExternalIdWebOptions>()
            .Bind(configuration.GetSection(EntraExternalIdWebOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options =>
                    Uri.TryCreate(options.Instance, UriKind.Absolute, out _),
                "Configuration value 'EntraExternalId:Instance' must be an absolute URL.")
            .Validate(options =>
                    string.IsNullOrWhiteSpace(options.PasswordResetUrl)
                    || Uri.TryCreate(options.PasswordResetUrl, UriKind.Absolute, out _),
                "Configuration value 'EntraExternalId:PasswordResetUrl' must be an absolute URL when provided.")
            .Validate(options =>
                    options.UseManagedIdentityCredential || !string.IsNullOrWhiteSpace(options.ClientSecret),
                "Configure either 'EntraExternalId:UseManagedIdentityCredential' or 'EntraExternalId:ClientSecret' for downstream token acquisition.")
            .Validate(options =>
                    !options.UseManagedIdentityCredential || string.IsNullOrWhiteSpace(options.ClientSecret),
                "Configure only one Web credential: managed identity or client secret.")
            .ValidateOnStart();

        var entraExternalIdOptions = configuration
            .GetSection(EntraExternalIdWebOptions.SectionName)
            .Get<EntraExternalIdWebOptions>() ?? throw new InvalidOperationException($"Missing '{EntraExternalIdWebOptions.SectionName}' configuration section.");

        var backendApiOptions = configuration
            .GetSection(BackendApiOptions.SectionName)
            .Get<BackendApiOptions>() ?? throw new InvalidOperationException($"Missing '{BackendApiOptions.SectionName}' configuration section.");

        services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
                .AddMicrosoftIdentityWebApp(options =>
                {
                    options.Instance = entraExternalIdOptions.Instance;
                    options.TenantId = entraExternalIdOptions.TenantId;
                    options.ClientId = entraExternalIdOptions.ClientId;
                    options.ClientSecret = entraExternalIdOptions.UseManagedIdentityCredential
                        ? null
                        : entraExternalIdOptions.ClientSecret;
                    options.ClientCredentialsUsingManagedIdentity = entraExternalIdOptions.UseManagedIdentityCredential
                        ? new CertificatelessOptions { IsEnabled = true }
                        : null;
                    options.SignInScheme = OpenIdConnectDefaults.AuthenticationScheme;
                    options.Scope.Add($"api://{backendApiOptions.ClientId}/access_as_user");
                })
            .EnableTokenAcquisitionToCallDownstreamApi()
            .AddInMemoryTokenCaches()
            .AddDownstreamApi("BackendApi", configOptions =>
            {
                configOptions.BaseUrl = backendApiOptions.BaseUrl.ToString();
                configOptions.Scopes = [$"api://{backendApiOptions.ClientId}/access_as_user"];
            });

        services.Configure<MicrosoftIdentityOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.SaveTokens = true;
            options.Events = new OpenIdConnectEvents
            {
                OnTokenValidated = context =>
                {
                    var syncService = context.HttpContext.RequestServices.GetService<IUserSyncService>();
                    syncService?.UserChanged(context.Principal);
                    return Task.CompletedTask;
                }
            };
        });

        ////For development: .AddInMemoryTokenCaches()
        ////For Production: .AddDistributedTokenCaches()
        ////services.AddDistributedMemoryCache();
        //services.Configure<MsalDistributedTokenCacheAdapterOptions>(
        //    options =>
        //    {
        //        // Disable L1 Cache default: false
        //        //options.DisableL1Cache = false;

        //        // L1 Cache Size Limit default: 500 MB
        //        //options.L1CacheOptions.SizeLimit = 500 * 1024 * 1024;

        //        // Encrypt tokens at rest default: false
        //        options.Encrypt = true;

        //        // Sliding Expiration default: 1 hour
        //        //options.SlidingExpiration = TimeSpan.FromHours(1);
        //    });

        ///* When you move to web farm testing with tokens encrypted at rest while
        // * hosting multiple app instances and stop using AddDistributedMemoryCache 
        // * in favor of a production distributed token cache provider, enable the 
        // * following code, which configures Data Protection to protect keys with 
        // * Azure Key Vault and maintain keys in Azure Blob Storage.
        // * Our recommended approach for using Azure Blob Storage and Azure Key 
        // * Vault is to use an Azure Managed Identity in production.
        // * Give the Managed Identity 'Key Vault Crypto User' and 
        // * 'Storage Blob Data Contributor' roles. Assign the Managed Identity
        // * to the App Service in Settings > Identity > User assigned > Add.
        // * Other options, both within Azure and outside of Azure, are available for
        // * managing Data Protection keys across multiple app instances. See the 
        // * ASP.NET Core Data Protection documentation for details.

        //// Requires the Microsoft.Extensions.Azure NuGet package
        //services.TryAddSingleton<AzureEventSourceLogForwarder>();

        //TokenCredential? credential;

        //if (builder.Environment.IsProduction())
        //{
        //    credential = new ManagedIdentityCredential("{MANAGED IDENTITY CLIENT ID}");
        //}
        //else
        //{
        //    // Local development and testing only
        //    DefaultAzureCredentialOptions options = new()
        //    {
        //        // Specify the tenant ID to use the dev credentials when running the app locally
        //        // in Visual Studio.
        //        VisualStudioTenantId = "{TENANT ID}",
        //        SharedTokenCacheTenantId = "{TENANT ID}"
        //    };

        //    credential = new DefaultAzureCredential(options);
        //}

        //services.AddDataProtection()
        //    .SetApplicationName("BlazorWebAppEntra")
        //    .PersistKeysToAzureBlobStorage(new Uri("{BLOB URI}"), credential)
        //    .ProtectKeysWithAzureKeyVault( new Uri("{KEY IDENTIFIER}"), credential);
        //*/
        //// Add DI
        ////services.AddScoped<TokenAcquisition>();
        //// Use
        ////await tokenAcquisition.GetAccessTokenForUserAsync(new[] { "your-scope" }, OpenIdConnectDefaults.AuthenticationScheme);
    }

    public static IServiceCollection AddAccessTokenHttpClient(
        this IServiceCollection services,
        Action<ResilientHttpClientOptions> configureOptions)
    {
        var options = new ResilientHttpClientOptions();
        configureOptions(options);

        if (options.BaseAddress == null)
            throw new ArgumentNullException(nameof(configureOptions), "BaseAddress must be provided.");
        if (string.IsNullOrWhiteSpace(options.ClientName))
            throw new ArgumentNullException(nameof(configureOptions), "ClientName must be provided.");

        services.AddScoped<IAccessTokenProvider, DownstreamApiAccessTokenProvider>();
        services.AddScoped<TokenHandler>();

        services.AddHttpClient(options.ClientName, clientOptions =>
        {
            clientOptions.DefaultRequestHeaders.Clear();
            clientOptions.BaseAddress = options.BaseAddress;
            // The resilience handler owns timeouts; HttpClient's own 100s default would otherwise cap it.
            clientOptions.Timeout = Timeout.InfiniteTimeSpan;
        })
        .AddHttpMessageHandler<TokenHandler>()
        .AddStandardResilienceHandler(resilienceOptions =>
        {
            resilienceOptions.AttemptTimeout.Timeout = options.Timeout;
            // Total covers one retry of an idempotent read; the breaker sampling window must be at least twice the attempt timeout.
            resilienceOptions.TotalRequestTimeout.Timeout = options.Timeout * 2;
            resilienceOptions.CircuitBreaker.SamplingDuration = options.Timeout * 2;

            // Never replay POST/PUT/PATCH/DELETE: a retried chat message would run the LLM fallback twice.
            resilienceOptions.Retry.DisableForUnsafeHttpMethods();
            resilienceOptions.Retry.UseJitter = true;
            resilienceOptions.Retry.MaxRetryAttempts = options.MaxRetry;
        });

        return services;
    }
}
