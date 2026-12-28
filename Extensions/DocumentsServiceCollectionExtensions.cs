using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Application.Proyectos;
using ApiRespaldoDocumental.Infrastructure.Blogs;
using ApiRespaldoDocumental.Infrastructure.Proyectos;
using Microsoft.AspNetCore.DataProtection;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Blogs y documentos: servicios de negocio, acceso, permisos, plantillas, Markdown, archivos y mantenimiento.</summary>
public static class DocumentsServiceCollectionExtensions
{
    public static IServiceCollection AddDocumentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLinkCodeProtection(configuration);

        services.AddScoped<IBlogService, BlogService>();
        services.AddScoped<IBlogTemplateService, BlogTemplateService>();
        services.AddScoped<IBlogPermissionService, BlogPermissionService>();
        services.AddScoped<IBlogAccessService, BlogAccessService>();
        services.AddScoped<IProyectoService, ProyectoService>();
        services.AddSingleton<IMarkdownRenderer, MarkdownRenderer>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        // Cada hora: expira invitaciones y depura medios huérfanos.
        services.AddHostedService<BlogMaintenanceService>();

        return services;
    }

    /// <summary>
    /// Data Protection cifra los códigos de enlaces e invitaciones para volver a mostrarlos en el panel.
    /// Con DataProtection:RutaClaves las claves se guardan ahí (necesario en IIS sin perfil de usuario cargado);
    /// si se pierden, los códigos guardados ya no se pueden mostrar, pero siguen validando.
    /// </summary>
    private static void AddLinkCodeProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("ApiRespaldoDocumental");
        var keysPath = configuration["DataProtection:RutaClaves"];
        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }
    }
}
