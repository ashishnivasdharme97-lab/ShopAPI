namespace ShopAPI.Middleware;

public static class FlutterWebCorsExtensions
{
    public const string PolicyName = "ConfiguredFlutterWebOrigins";
    public const string PublicImageFilesPolicyName = "PublicProductImageFiles";

    public static IServiceCollection AddConfiguredFlutterWebCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var configuredOrigins = configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? Array.Empty<string>();

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                policy.SetIsOriginAllowed(origin =>
                        configuredOrigins.Contains(
                            origin,
                            StringComparer.OrdinalIgnoreCase)
                        || IsDevelopmentLocalOrigin(origin, environment.IsDevelopment()))
                    .WithHeaders("Authorization", "Content-Type", "X-Store-Id")
                    .WithMethods("GET", "POST", "PUT", "DELETE");
            });

            options.AddPolicy(PublicImageFilesPolicyName, policy =>
            {
                policy.AllowAnyOrigin()
                    .WithMethods("GET", "HEAD")
                    .AllowAnyHeader();
            });
        });

        return services;
    }

    private static bool IsDevelopmentLocalOrigin(string origin, bool isDevelopment)
    {
        return isDevelopment
            && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase));
    }
}
