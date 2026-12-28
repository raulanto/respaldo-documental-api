using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Audit.Core;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Acceso a datos: Dapper (autenticación y administración), EF Core (documentos) y Audit.NET.</summary>
public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        Dapper.SqlMapper.AddTypeHandler(new SqlDateOnlyTypeHandler());
        services.AddSingleton<IDbConnectionFactory, SqlServerConnectionFactory>();

        services.AddDbContext<BlogDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IBlogDbContext>(provider => provider.GetRequiredService<BlogDbContext>());

        ConfigureAudit(connectionString);
        return services;
    }

    /// <summary>Audit.NET escribe en autentificacion.auditoriaregistros (lo usa AuditHelper).</summary>
    private static void ConfigureAudit(string? connectionString) =>
        Audit.Core.Configuration.Setup()
            .UseSqlServer(config => config
                .ConnectionString(connectionString)
                .Schema("autentificacion")
                .TableName("auditoriaregistros")
                .IdColumnName("Id")
                .JsonColumnName("Data")
                .CustomColumn("Entidad", ev => ev.CustomFields["Entidad"])
                .CustomColumn("EntidadId", ev => ev.CustomFields["EntidadId"])
                .CustomColumn("Operacion", ev => ev.EventType)
                .CustomColumn("UsuarioResponsable", ev => ev.CustomFields["Usuario"]));
}
