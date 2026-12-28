using ApiRespaldoDocumental.Common;
using Microsoft.Extensions.FileProviders;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Pipeline HTTP. El orden importa: ver AGENTS.md §4.1 antes de agregar middleware.</summary>
public static class WebApplicationExtensions
{
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        // Middleware de errores SIEMPRE al inicio del pipeline.
        app.UseMiddleware<ErrorHandlingMiddleware>();

        app.UseResponseCompression();
        app.UseRouting();

        app.UseHttpsRedirection();
        app.UseCors(ApiPolicies.CorsFrontend);
        // Después de CORS: sin sus encabezados, el navegador no deja leer el 429.
        app.UseRateLimiter();
        app.UseUploadsStaticFiles();
        app.UseApiRequestLogging();

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapHealthChecks("/health");

        return app;
    }

    /// <summary>Sirve FileStorage:RutaBase (por defecto "uploads", relativa al ContentRoot) en /uploads.</summary>
    private static void UseUploadsStaticFiles(this WebApplication app)
    {
        var storageFolder = app.Configuration.GetSection("FileStorage")["RutaBase"] ?? "uploads";
        var uploadsPath = Path.IsPathRooted(storageFolder)
            ? storageFolder
            : Path.Combine(app.Environment.ContentRootPath, storageFolder);
        Directory.CreateDirectory(uploadsPath);

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(uploadsPath),
            RequestPath = "/uploads"
        });
    }
}
