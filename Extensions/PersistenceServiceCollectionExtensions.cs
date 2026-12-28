using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Acceso a datos de la aplicación mediante EF Core.</summary>
public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        services.AddDbContext<BlogDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IBlogDbContext>(provider => provider.GetRequiredService<BlogDbContext>());

        return services;
    }
}
