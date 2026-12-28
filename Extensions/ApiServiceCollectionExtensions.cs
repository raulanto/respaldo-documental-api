using System.Threading.RateLimiting;
using ApiRespaldoDocumental.Infrastructure.Database;
using FluentValidation;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Capa HTTP: controladores, Swagger, compresión, CORS, rate limiting, validación y health checks.</summary>
public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApiPresentation(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddSignalR();
        services.AddMemoryCache();
        services.AddResponseCompression(options => options.EnableForHttps = true);

        // FluentValidation: auto-registro de todos los validadores del ensamblado.
        services.AddValidatorsFromAssemblyContaining<Program>();

        services.AddCors(options =>
            options.AddPolicy(ApiPolicies.CorsFrontend, policy =>
                policy.WithOrigins(AllowedOrigins(configuration, environment)).AllowAnyMethod().AllowAnyHeader()));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ApiPolicies.BlogSharedRead, context => PerIpAndMinute(context, 20));
            options.AddPolicy(ApiPolicies.AuthPublic, context => PerIpAndMinute(context, 30));
        });

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: ["db", "ready"]);

        return services;
    }

    private static RateLimitPartition<string> PerIpAndMinute(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });

    /// <summary>
    /// Origen de <c>EmailSettings:UrlFrontend</c> más los de <c>Cors:OrigenesPermitidos</c> (separados por comas).
    /// En Development se añade <c>ng serve</c>.
    /// </summary>
    private static string[] AllowedOrigins(IConfiguration configuration, IHostEnvironment environment)
    {
        var urls = (configuration["Cors:OrigenesPermitidos"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Append(configuration["EmailSettings:UrlFrontend"]);
        if (environment.IsDevelopment())
            urls = urls.Append("http://localhost:4200");

        return urls
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                ? uri.GetLeftPart(UriPartial.Authority)
                : throw new InvalidOperationException($"Origen de CORS inválido: '{url}'."))
            .Distinct()
            .ToArray();
    }
}
