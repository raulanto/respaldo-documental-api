using System.Threading.RateLimiting;
using ApiRespaldoDocumental.Infrastructure.Database;
using FluentValidation;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Capa HTTP: controladores, Swagger, compresión, CORS, rate limiting, validación y health checks.</summary>
public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApiPresentation(this IServiceCollection services)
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
            options.AddPolicy(ApiPolicies.CorsAllowAll, policy =>
                policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ApiPolicies.BlogSharedRead, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("sqlserver", tags: ["db", "ready"]);

        return services;
    }
}
