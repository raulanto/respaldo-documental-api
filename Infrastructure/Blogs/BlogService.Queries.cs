using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Listados y conteos: contenido propio o global, pendientes de validación y documentos disponibles para el usuario.</summary>
public sealed partial class BlogService
{
    public async Task<BlogListDto> ListAsync(
        BlogQuery query, int? creatorId, CancellationToken cancellationToken, int? viewerId = null)
    {
        var blogs = BlogsWithDetails().Where(x => x.EliminadoEn == null);
        if (creatorId.HasValue)
        {
            blogs = blogs.Where(x => x.CreadoPorId == creatorId);
        }
        if (viewerId.HasValue)
        {
            blogs = await ExcludeForeignPrivateAsync(blogs, viewerId.Value, cancellationToken);
        }
        if (!string.IsNullOrWhiteSpace(query.Estado))
        {
            blogs = blogs.Where(x => x.Estado == query.Estado);
        }
        if (!string.IsNullOrWhiteSpace(query.Categoria))
        {
            blogs = blogs.Where(x => x.Categoria == query.Categoria.Trim().ToUpperInvariant());
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = $"%{query.Search.Trim()}%";
            blogs = blogs.Where(x => EF.Functions.Like(x.Titulo, search));
        }
        if (!string.IsNullOrWhiteSpace(query.Etiqueta))
        {
            var tag = query.Etiqueta.Trim();
            blogs = blogs.Where(x => x.BlogEtiquetas.Any(bt =>
                bt.Etiqueta.Slug == tag || bt.Etiqueta.Nombre == tag));
        }

        var total = await blogs.CountAsync(cancellationToken);
        var items = await blogs.OrderByDescending(x => x.CreadoEn)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new BlogListDto(items.Select(BlogMapping.ToSummary).ToArray(), query.Page, query.PageSize, total);
    }

    public async Task<IReadOnlyList<BlogCategoryCountDto>> CountByCategoryAsync(
        IReadOnlyCollection<string> categories, int? viewerId, CancellationToken cancellationToken)
    {
        if (categories.Count == 0)
        {
            return [];
        }

        var blogs = db.Blogs.AsNoTracking()
            .Where(x => x.EliminadoEn == null && categories.Contains(x.Categoria));
        if (viewerId.HasValue)
        {
            blogs = await ExcludeForeignPrivateAsync(blogs, viewerId.Value, cancellationToken);
        }

        var totals = await blogs.GroupBy(x => x.Categoria)
            .Select(group => new { Categoria = group.Key, Total = group.Count() })
            .ToDictionaryAsync(x => x.Categoria, x => x.Total, cancellationToken);

        // Las categorías sin contenido también se devuelven (con 0) para que el menú no muestre conteos viejos.
        return categories
            .Select(category => new BlogCategoryCountDto(category, totals.GetValueOrDefault(category)))
            .ToArray();
    }

    /// <summary>
    /// Listado por permiso de categoría (sin blogs.ver-todos): un documento PRIVADO solo aparece
    /// a su autor y a quien deba validar una versión pendiente (revisor asignado o documentos.aprobar).
    /// </summary>
    private async Task<IQueryable<Blog>> ExcludeForeignPrivateAsync(
        IQueryable<Blog> blogs, int viewer, CancellationToken cancellationToken)
    {
        var canReviewAll = await permissions.HasAsync(viewer, "documentos.aprobar", cancellationToken);
        return blogs.Where(x =>
            x.Visibilidad != BlogVisibilities.Private ||
            x.CreadoPorId == viewer ||
            x.Versiones.Any(version => version.Estado == BlogVersionStates.Pending &&
                (canReviewAll || version.Revisores.Any(reviewer => reviewer.UsuarioId == viewer))));
    }

    public async Task<BlogListDto> ListPendingApprovalsAsync(
        BlogQuery query, int userId, CancellationToken cancellationToken)
    {
        var canReviewAll = await permissions.HasAsync(userId, "documentos.aprobar", cancellationToken);
        var blogs = BlogsWithDetails().Where(x =>
            x.EliminadoEn == null &&
            x.Categoria != BlogCategories.Blog &&
            x.Versiones.Any(version => version.Estado == BlogVersionStates.Pending &&
                (canReviewAll || version.Revisores.Any(reviewer =>
                    reviewer.UsuarioId == userId && reviewer.ValidadoEn == null))));
        if (!string.IsNullOrWhiteSpace(query.Categoria))
        {
            blogs = blogs.Where(x => x.Categoria == query.Categoria.Trim().ToUpperInvariant());
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = $"%{query.Search.Trim()}%";
            blogs = blogs.Where(x => EF.Functions.Like(x.Titulo, search));
        }

        var total = await blogs.CountAsync(cancellationToken);
        var items = await blogs.OrderBy(x => x.CreadoEn)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new BlogListDto(items.Select(BlogMapping.ToSummary).ToArray(), query.Page, query.PageSize, total);
    }

    public async Task<BlogVersionListDto> ListPendingVersionsAsync(
        BlogQuery query, int userId, CancellationToken cancellationToken)
    {
        var canReviewAll = await permissions.HasAsync(userId, "documentos.aprobar", cancellationToken);
        var versions = db.BlogVersiones.AsNoTracking().Where(version =>
            version.Estado == BlogVersionStates.Pending &&
            version.Blog.EliminadoEn == null &&
            (canReviewAll || version.Revisores.Any(reviewer =>
                reviewer.UsuarioId == userId && reviewer.ValidadoEn == null)));
        if (!string.IsNullOrWhiteSpace(query.Categoria))
        {
            versions = versions.Where(x => x.Blog.Categoria == query.Categoria.Trim().ToUpperInvariant());
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = $"%{query.Search.Trim()}%";
            versions = versions.Where(x => EF.Functions.Like(x.Blog.Titulo, search));
        }

        var total = await versions.CountAsync(cancellationToken);
        var items = await versions
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .OrderByDescending(x => x.ModificadoEn)
            .ThenBy(x => x.BlogId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new BlogVersionListDto(
            items.Select(ToVersionDto).ToArray(), query.Page, query.PageSize, total);
    }

    public async Task<BlogListDto> ListAvailableDocumentsAsync(
        BlogQuery query, int userId, CancellationToken cancellationToken)
    {
        var organization = await accessService.GetUserOrganizationAsync(userId, cancellationToken)
            ?? throw new UnauthorizedException("El usuario no está activo.");
        var puedeVerCirculares = await permissions.HasAsync(userId, "blog-ver-circulares", cancellationToken);
        var blogs = BlogsWithDetails().Where(x =>
            x.EliminadoEn == null &&
            x.Categoria != BlogCategories.Blog &&
            x.Estado == BlogStates.Published &&
            // PRIVADO: solo su autor, aunque tenga áreas/cargos destino (el autor lo ve en mis-blogs).
            x.Visibilidad != BlogVisibilities.Private &&
            // Instancia, no categoría: una circular publicada sin grupo revisor queda en NO_REQUERIDA, no en VALIDADO.
            (x.EstadoAprobacion == BlogApprovalStates.NotRequired || x.EstadoAprobacion == BlogApprovalStates.Approved) &&
            (
                // Una circular publicada es para todos: blog-ver-circulares la muestra sin exigir audiencia/visibilidad.
                (x.Categoria == BlogCategories.Circulars && puedeVerCirculares) ||
                ((x.AreasDestino.Any() || x.CargosDestino.Any()) &&
                 ((organization.AreaId.HasValue &&
                   x.AreasDestino.Any(target => target.AreaId == organization.AreaId.Value)) ||
                  (organization.CargoId.HasValue &&
                   x.CargosDestino.Any(target => target.CargoId == organization.CargoId.Value)))) ||
                (!x.AreasDestino.Any() && !x.CargosDestino.Any() &&
                 ((x.Categoria == BlogCategories.Manuals || x.Categoria == BlogCategories.Procedures ||
                   x.Categoria == BlogCategories.Codes || x.Categoria == BlogCategories.Regulations ||
                   x.Categoria == BlogCategories.Guidelines || x.Categoria == BlogCategories.Guides ||
                   x.Categoria == BlogCategories.Plans || x.Categoria == BlogCategories.Programs) ||
                  (x.Visibilidad == BlogVisibilities.Public ||
                   (x.Visibilidad == BlogVisibilities.Invited &&
                    x.Invitaciones.Any(i => i.UsuarioId == userId &&
                        i.Estado == BlogInvitationStates.Accepted &&
                        (i.ExpiraEn == null || i.ExpiraEn > DateTime.UtcNow))))))));

        if (!string.IsNullOrWhiteSpace(query.Categoria))
        {
            blogs = blogs.Where(x => x.Categoria == query.Categoria.Trim().ToUpperInvariant());
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = $"%{query.Search.Trim()}%";
            blogs = blogs.Where(x => EF.Functions.Like(x.Titulo, search));
        }
        if (!string.IsNullOrWhiteSpace(query.Etiqueta))
        {
            var tag = query.Etiqueta.Trim();
            blogs = blogs.Where(x => x.BlogEtiquetas.Any(bt =>
                bt.Etiqueta.Slug == tag || bt.Etiqueta.Nombre == tag));
        }

        var total = await blogs.CountAsync(cancellationToken);
        var items = await blogs.OrderByDescending(x => x.PublicadoEn)
            .ThenByDescending(x => x.CreadoEn)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new BlogListDto(items.Select(BlogMapping.ToSummary).ToArray(), query.Page, query.PageSize, total);
    }
}
