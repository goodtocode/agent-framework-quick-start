using Microsoft.OpenApi;

namespace Goodtocode.AgentStart.Presentation.Api;

/// <summary>
/// Presentation Layer WebApi Configuration
/// </summary>
public static class ConfigureServices
{
    /// <summary>
    /// Determines if the current environment is "Local".
    /// </summary>
    /// <param name="environment">The web host environment.</param>
    /// <returns>True if the environment is "Local"; otherwise, false.</returns>
    public static bool IsLocal(this IWebHostEnvironment environment)
    {
        return environment.EnvironmentName.Equals("Local", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Add Local Environment Configuration to mirror Development
    /// </summary>
    /// <param name="builder"></param>
    public static void AddLocalEnvironment(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsLocal())
        {
            builder.Configuration
                .AddUserSecrets(Assembly.GetExecutingAssembly())
                .AddEnvironmentVariables();
            builder.WebHost.UseStaticWebAssets();
        }
    }

    /// <summary>
    /// Add WebUI Services
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddWebUIServices(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();

        services.AddCors(c =>
        {
            c.AddPolicy("AllowOrigin",
                options =>
                    options
                        .AllowAnyOrigin()
                        .AllowAnyMethod()
                        .AllowAnyHeader());
        });

        services.AddSwaggerGen(setupAction =>
        {
            setupAction.AddSecurityDefinition("Bearer",
                new OpenApiSecurityScheme
                {
                    Description = "JWT Authorization header using the Bearer scheme.",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer"
                });

            setupAction.TagActionsBy(api => [GetApiTag(api.RelativePath)]);
            setupAction.OrderActionsBy(api => $"{api.RelativePath}_{api.HttpMethod}");

            setupAction.MapType<decimal>(() =>
                new OpenApiSchema
                {
                    Type = JsonSchemaType.Number,
                    Format = "decimal"
                });
        });
        services.ConfigureOptions<ConfigureSwaggerOptions>();

        return services;
    }

    private static string GetApiTag(string? relativePath)
    {
        var segments = (relativePath ?? string.Empty)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(segment => !segment.StartsWith("api", StringComparison.OrdinalIgnoreCase)
                && !segment.StartsWith("v{", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var resource = segments.FirstOrDefault(segment =>
            !segment.Equals("my", StringComparison.OrdinalIgnoreCase) &&
            !segment.Equals("our", StringComparison.OrdinalIgnoreCase) &&
            !segment.Equals("admin", StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(resource)
            ? "General"
            : string.Join(' ', resource.Split('-').Select(part =>
                char.ToUpperInvariant(part[0]) + part[1..]));
    }

    /// <summary>
    /// Swagger UI Configuration
    /// </summary>
    /// <remarks>
    /// Constructor
    /// </remarks>
    /// <param name="provider"></param>
    public class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider) : IConfigureNamedOptions<SwaggerGenOptions>
    {
        private readonly IApiVersionDescriptionProvider _provider = provider;

        /// <summary>
        /// OpenApi Configuration
        /// </summary>
        /// <param name="options"></param>
        public void Configure(SwaggerGenOptions options)
        {
            foreach (var description in _provider.ApiVersionDescriptions)
                options.SwaggerDoc(description.GroupName, CreateVersionInfo(description));

            var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            options.IncludeXmlComments(xmlPath);
        }

        /// <summary>
        /// OpenApi Configuration
        /// </summary>
        /// <param name="name"></param>
        /// <param name="options"></param>
        public void Configure(string? name, SwaggerGenOptions options)
        {
            Configure(options);
        }

        private static OpenApiInfo CreateVersionInfo(ApiVersionDescription description)
        {
            var info = new OpenApiInfo
            {
                Title = $"AgentStart API ({Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")})",
                Version = description.ApiVersion.ToString(),
                Description = "An API to interact with this application",
                Contact = new OpenApiContact
                {
                    Email = "developers@goodtocode.com",
                    Name = "GoodToCode"
                },
                License = new OpenApiLicense
                {
                    Name = "MIT",
                    Url = new Uri("https://github.com/goodtocode/agent-framework-quick-start/blob/main/LICENSE")
                }
            };

            if (description.IsDeprecated) info.Description += " This API version has been deprecated.";

            return info;
        }
    }
}