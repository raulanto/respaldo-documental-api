using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Infrastructure.Administration;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Administración: áreas, cargos, usuarios, roles y permisos.</summary>
public static class AdministrationServiceCollectionExtensions
{
    public static IServiceCollection AddAdministrationModule(this IServiceCollection services)
    {
        services.AddScoped<IAdministrationRepository, AdministrationRepository>();
        services.AddScoped<IAdministrationService, AdministrationService>();
        return services;
    }
}
