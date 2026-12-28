using Serilog;
using Serilog.Events;

namespace ApiRespaldoDocumental.Extensions;

public static class LoggingExtensions
{
    /// <summary>
    /// Logger de arranque: lee la sección Serilog de appsettings.json y variables de entorno,
    /// y escribe en consola y en logs/api-YYYYMMDD.log. Se crea antes del host para registrar fallos al iniciar.
    /// </summary>
    public static Serilog.ILogger CreateBootstrapLogger() =>
        new LoggerConfiguration()
            .ReadFrom.Configuration(new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: true)
                .AddEnvironmentVariables()
                .Build())
            .WriteTo.Console()
            .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();

    /// <summary>
    /// Registro de solicitudes HTTP. Las rutas que llevan tokens de enlace o invitación en la URL se registran
    /// en Verbose para que no aparezcan en los logs habituales.
    /// </summary>
    public static IApplicationBuilder UseApiRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (context, _, _) =>
                context.Request.Path.StartsWithSegments("/api/blogs/compartido", StringComparison.OrdinalIgnoreCase) ||
                context.Request.Path.StartsWithSegments("/api/blogs/invitacion", StringComparison.OrdinalIgnoreCase) ||
                context.Request.Path.StartsWithSegments("/api/proyectos/compartido", StringComparison.OrdinalIgnoreCase) ||
                context.Request.Path.StartsWithSegments("/api/proyectos/invitacion", StringComparison.OrdinalIgnoreCase) ||
                context.Request.Path.StartsWithSegments("/api/invitaciones", StringComparison.OrdinalIgnoreCase)
                    ? LogEventLevel.Verbose
                    : LogEventLevel.Information;
        });
}
