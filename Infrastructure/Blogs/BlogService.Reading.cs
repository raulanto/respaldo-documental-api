using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Lectura por slug, control de cambios, estadísticas de lectura y acuses de enterado.</summary>
public sealed partial class BlogService
{
    public async Task<BlogReadDto?> ReadBySlugAsync(
        string slug, int? userId, string? ip, CancellationToken cancellationToken)
    {
        var blog = await BlogsWithDetails().SingleOrDefaultAsync(
            x => x.Slug == slug && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return null;
        }

        var access = await accessService.PuedeVerAsync(
            BlogMapping.ToAccessInfo(blog), userId, null, null, cancellationToken);
        await LogAccessAsync(blog.Id, userId, null, access.Method, access.Allowed, ip, cancellationToken);
        return access.Allowed ? await CreateReadDtoAsync(blog, cancellationToken) : null;
    }

    private async Task<BlogReadDto> CreateReadDtoAsync(Blog blog, CancellationToken cancellationToken) =>
        new(BlogMapping.ToSummary(blog), blog.ContenidoMd, markdownRenderer.Render(blog.ContenidoMd),
            BlogMapping.ResolvePdfUrl(blog.ContenidoPdfMediaId, blog.Media),
            await GetChangeLogAsync(blog, cancellationToken));

    /// <summary>
    /// Control de cambios del documento: versiones que llegaron a publicarse (vigente y reemplazadas), de la más
    /// antigua a la más reciente. Los borradores, pendientes y eliminadas no aparecen.
    /// </summary>
    private async Task<IReadOnlyList<BlogChangeLogEntryDto>> GetChangeLogAsync(Blog blog, CancellationToken cancellationToken)
    {
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            return [];

        var versions = await db.BlogVersiones.AsNoTracking()
            .Include(x => x.Apartados)
            .Where(x => x.BlogId == blog.Id &&
                        (x.Estado == BlogVersionStates.Published || x.Estado == BlogVersionStates.Superseded))
            .OrderBy(x => x.Numero)
            .ToListAsync(cancellationToken);
        if (versions.Count == 0)
            return [];

        // Responsable: el grupo revisor que validó la versión (nombre guardado en la versión, aunque el grupo
        // cambie después). Una circular publicada sin grupo no tiene responsable de validación.
        return versions.Select(version => new BlogChangeLogEntryDto(
                version.Id,
                version.Etiqueta ?? version.Numero.ToString(),
                new DateTimeOffset(DateTime.SpecifyKind(version.ModificadoEn, DateTimeKind.Utc)),
                string.IsNullOrWhiteSpace(version.GrupoNombre) ? null : version.GrupoNombre,
                ChangeDescription(version)))
            .ToArray();
    }

    private static string? ChangeDescription(BlogVersion version)
    {
        if (!string.IsNullOrWhiteSpace(version.DescripcionCambio))
            return version.DescripcionCambio;
        var sections = version.Apartados.Select(x => x.Nombre).OrderBy(x => x).ToArray();
        return sections.Length == 0 ? null : $"Apartados modificados: {string.Join(", ", sections)}.";
    }

    public async Task<BlogViewStatsDto?> GetViewStatsAsync(long blogId, CancellationToken cancellationToken)
    {
        if (!await db.Blogs.AnyAsync(x => x.Id == blogId && x.EliminadoEn == null, cancellationToken))
        {
            return null;
        }

        var exitosas = db.BlogAccesosLog.Where(x => x.BlogId == blogId && x.Exitoso);
        var total = await exitosas.CountAsync(cancellationToken);
        var anonimas = await exitosas.CountAsync(x => x.UsuarioId == null, cancellationToken);
        var porUsuario = (await exitosas.Where(x => x.UsuarioId != null)
            .GroupBy(x => x.UsuarioId!.Value)
            .Select(g => new { UsuarioId = g.Key, Veces = g.Count(), Primera = g.Min(x => x.CreadoEn), Ultima = g.Max(x => x.CreadoEn) })
            .ToListAsync(cancellationToken))
            .Select(x => new BlogViewerDto(x.UsuarioId, x.Veces, x.Primera, x.Ultima))
            .OrderByDescending(x => x.Veces)
            .ToList();

        return new BlogViewStatsDto(blogId, total, anonimas, porUsuario);
    }

    public async Task<BlogAcuseDto?> RegistrarAcuseAsync(long blogId, int userId, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.SingleOrDefaultAsync(x => x.Id == blogId && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return null;
        }

        if (blog.Categoria != BlogCategories.Circulars)
        {
            throw new BadRequestException("El acuse de enterado solo aplica a circulares.");
        }

        if (blog.Estado != BlogStates.Published)
        {
            throw new ConflictException("La circular aún no está publicada.");
        }

        var existente = await db.BlogAcusesEnterado.SingleOrDefaultAsync(
            x => x.BlogId == blogId && x.UsuarioId == userId, cancellationToken);
        if (existente is not null)
        {
            return new BlogAcuseDto(existente.UsuarioId, existente.EnteradoEn);
        }

        var acuse = new BlogAcuseEnterado { BlogId = blogId, UsuarioId = userId, EnteradoEn = DateTime.UtcNow };
        db.BlogAcusesEnterado.Add(acuse);
        await db.SaveChangesAsync(cancellationToken);
        return new BlogAcuseDto(userId, acuse.EnteradoEn);
    }

    public async Task<IReadOnlyList<BlogAcuseDto>?> GetAcusesAsync(long blogId, CancellationToken cancellationToken)
    {
        if (!await db.Blogs.AnyAsync(x => x.Id == blogId && x.EliminadoEn == null, cancellationToken))
        {
            return null;
        }

        return await db.BlogAcusesEnterado.AsNoTracking()
            .Where(x => x.BlogId == blogId)
            .OrderBy(x => x.EnteradoEn)
            .Select(x => new BlogAcuseDto(x.UsuarioId, x.EnteradoEn))
            .ToListAsync(cancellationToken);
    }

    private async Task LogAccessAsync(
        long blogId, int? userId, long? linkId, string method, bool succeeded, string? ip,
        CancellationToken cancellationToken)
    {
        db.BlogAccesosLog.Add(new BlogAccesoLog
        {
            BlogId = blogId,
            UsuarioId = userId,
            EnlaceId = linkId,
            Metodo = method,
            Exitoso = succeeded,
            Ip = ip,
            CreadoEn = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
