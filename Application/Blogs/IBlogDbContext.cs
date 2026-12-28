using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Application.Blogs;

public interface IBlogDbContext
{
    DbSet<Blog> Blogs { get; }
    DbSet<Etiqueta> Etiquetas { get; }
    DbSet<BlogEtiqueta> BlogEtiquetas { get; }
    DbSet<BlogMedia> BlogMedia { get; }
    DbSet<BlogEnlace> BlogEnlaces { get; }
    DbSet<BlogInvitacion> BlogInvitaciones { get; }
    DbSet<BlogAccesoLog> BlogAccesosLog { get; }
    DbSet<BlogTemplate> BlogPlantillas { get; }
    DbSet<BlogAcuseEnterado> BlogAcusesEnterado { get; }
    DbSet<AuditEntry> AuditoriaRegistros { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
