using System.Data;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Infrastructure.Database;
using ApiRespaldoDocumental.Infrastructure.Notifications;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Núcleo del servicio de blogs y documentos: alta, edición, baja, estado y plantilla, más ayudas compartidas por las demás partes (consulta con detalle, slug, notificaciones). El resto de la clase está repartido por tema en BlogService.*.cs.</summary>
public sealed partial class BlogService(
    BlogDbContext db,
    IFileStorage fileStorage,
    IMarkdownRenderer markdownRenderer,
    IBlogAccessService accessService,
    IBlogPermissionService permissions,
    IUsuarioRepository users,
    IOptionsMonitor<EmailSettings> emailOptions,
    IDataProtectionProvider dataProtection) : IBlogService
{
    private const int MaxMarkdownBytes = 1024 * 1024;

    public async Task<BlogDto> CreateAsync(int userId, CreateBlogRequest request, CancellationToken cancellationToken)
    {
        EnsureContentSize(request.ContenidoMd);
        await EnsureTemplateExistsAsync(request.PlantillaId, cancellationToken);
        var categoria = request.Categoria.Trim().ToUpperInvariant();
        await EnsureContenidoPdfValidoAsync(categoria, request.ContenidoPdfMediaId, cancellationToken);
        var requiereRevision = BlogCategories.NeedsReviewGroup(categoria, request.GrupoRevisionId.HasValue);
        // Borrador (solo documentos): se guarda como versión BORRADOR, sin validar, publicar ni notificar.
        var guardaBorrador = request.Borrador && BlogCategories.RequiresApproval(categoria);
        // Una circular sin grupo revisor se publica de inmediato; con grupo sigue el flujo normal de versiones.
        var publicaInmediato = categoria == BlogCategories.Circulars && !requiereRevision && !guardaBorrador;
        var (areas, cargos) = await ValidateAudienceAsync(request, cancellationToken);
        var firstArea = areas.FirstOrDefault();
        var firstCargo = cargos.FirstOrDefault();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var blog = new Blog
        {
            Slug = await UniqueBlogSlugAsync(request.Titulo, null, cancellationToken),
            Titulo = request.Titulo.Trim(),
            Descripcion = request.Descripcion?.Trim(),
            ContenidoMd = request.ContenidoMd,
            PortadaUrl = request.PortadaUrl,
            Categoria = categoria,
            Codigo = request.Codigo?.Trim(),
            TipoProceso = request.TipoProceso?.Trim(),
            Macroproceso = request.Macroproceso?.Trim(),
            Proceso = request.Proceso?.Trim(),
            Subproceso = request.Subproceso?.Trim(),
            PlantillaId = request.PlantillaId,
            ContenidoPdfMediaId = request.ContenidoPdfMediaId,
            EstadoAprobacion = requiereRevision ? BlogApprovalStates.Pending : BlogApprovalStates.NotRequired,
            Estado = publicaInmediato ? BlogStates.Published : BlogStates.Draft,
            PublicadoEn = publicaInmediato ? DateTime.UtcNow : null,
            AreaDestinoId = firstArea?.Id,
            CargoDestinoId = firstCargo?.Id,
            AreaDestino = firstArea,
            CargoDestino = firstCargo,
            AreaDestinoTexto = firstArea?.Nombre,
            CargoDestinoTexto = firstCargo?.Nombre,
            AreasDestino = areas.Select(area => new BlogAreaDestino
            {
                AreaId = area.Id,
                Area = area
            }).ToList(),
            CargosDestino = cargos.Select(cargo => new BlogCargoDestino
            {
                CargoId = cargo.Id,
                Cargo = cargo
            }).ToList(),
            CreadoPorId = userId,
            CreadoEn = DateTime.UtcNow
        };
        await SetTagsAsync(blog, request.Etiquetas, cancellationToken);
        db.Blogs.Add(blog);
        await db.SaveChangesAsync(cancellationToken);
        await AttachMediaAsync(blog, userId, MergeMediaIds(request.MediaIds, request.ContenidoPdfMediaId), cancellationToken);
        BlogVersion? firstVersion = null;
        if (guardaBorrador)
        {
            await UpsertDraftVersionAsync(blog, userId, new DraftContent(
                blog.Titulo, blog.Descripcion, blog.ContenidoMd, blog.PortadaUrl, request.Etiquetas,
                request.MediaIds, request.ContenidoPdfMediaId, request.GrupoRevisionId,
                request.ApartadosAfectados), null, cancellationToken);
        }
        else if (requiereRevision)
        {
            firstVersion = await AddVersionAsync(blog, userId, new CreateBlogVersionRequest(
                blog.Titulo, blog.Descripcion, blog.ContenidoMd, blog.PortadaUrl,
                request.Etiquetas, request.MediaIds, request.GrupoRevisionId!.Value,
                request.ApartadosAfectados!, request.ContenidoPdfMediaId), cancellationToken);
        }
        if (firstVersion is not null)
            QueueNotification(EmailNotificationTypes.InReview, blog, firstVersion);
        else if (publicaInmediato)
            QueueNotification(EmailNotificationTypes.Published, blog);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return BlogMapping.ToDto(blog, markdownRenderer.Render);
    }

    public async Task<BlogDto?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        var blog = await BlogsWithDetails(includeApprovals: true).SingleOrDefaultAsync(
            x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        return blog is null ? null : BlogMapping.ToDto(blog, markdownRenderer.Render);
    }

    public async Task<BlogPdfFileDto?> GetContenidoPdfFileAsync(long id, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.Include(x => x.Media)
            .SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog?.ContenidoPdfMediaId is not { } mediaId)
        {
            return null;
        }

        var media = blog.Media.SingleOrDefault(x => x.Id == mediaId);
        return media is null ? null : new BlogPdfFileDto(media.RutaStorage, media.NombreOriginal, media.MimeType);
    }

    public async Task<bool> UpdateAsync(long id, int userId, UpdateBlogRequest request, CancellationToken cancellationToken)
    {
        EnsureContentSize(request.ContenidoMd);
        await EnsureTemplateExistsAsync(request.PlantillaId, cancellationToken);
        var blog = await BlogsWithDetails().SingleOrDefaultAsync(
            x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return false;
        }

        await EnsureContenidoPdfValidoAsync(blog.Categoria, request.ContenidoPdfMediaId, cancellationToken);
        blog.Codigo = request.Codigo?.Trim();
        blog.TipoProceso = request.TipoProceso?.Trim();
        blog.Macroproceso = request.Macroproceso?.Trim();
        blog.Proceso = request.Proceso?.Trim();
        blog.Subproceso = request.Subproceso?.Trim();
        blog.PlantillaId = request.PlantillaId;

        // Documento con borrador en curso (o que se guarda como borrador): se edita ese borrador en lugar de
        // crear otra versión, y solo se envía a validación (o se publica) cuando Borrador = false.
        if (BlogCategories.RequiresApproval(blog.Categoria) &&
            (request.Borrador || await db.BlogVersiones.AnyAsync(
                x => x.BlogId == blog.Id && x.Estado == BlogVersionStates.Draft, cancellationToken)))
        {
            await using var draftTransaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var existingDraft = await db.BlogVersiones
                .Include(x => x.Apartados)
                .Include(x => x.Revisores)
                .Where(x => x.BlogId == blog.Id && x.Estado == BlogVersionStates.Draft)
                .OrderByDescending(x => x.Numero)
                .FirstOrDefaultAsync(cancellationToken);
            var draft = await UpsertDraftVersionAsync(blog, userId, new DraftContent(
                request.Titulo, request.Descripcion, request.ContenidoMd, request.PortadaUrl, request.Etiquetas,
                request.MediaIds, request.ContenidoPdfMediaId, request.GrupoRevisionId,
                request.ApartadosAfectados), existingDraft, cancellationToken);
            if (blog.Estado != BlogStates.Published)
            {
                // Aún no publicado: nadie más lo ve, así que el blog refleja el borrador (título en listados, etc.).
                await CopyVersionContentToBlogAsync(blog, draft, cancellationToken);
            }
            if (!request.Borrador)
                await SubmitDraftAsync(blog, draft, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await draftTransaction.CommitAsync(cancellationToken);
            return true;
        }

        if (BlogCategories.NeedsReviewGroup(blog.Categoria, request.GrupoRevisionId.HasValue))
        {
            if (!request.GrupoRevisionId.HasValue || request.ApartadosAfectados is null)
                throw new BadRequestException("Para modificar un documento indica el grupo revisor y los apartados afectados.");

            await using var versionTransaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var newVersion = await AddVersionAsync(blog, userId, new CreateBlogVersionRequest(
                request.Titulo, request.Descripcion, request.ContenidoMd, request.PortadaUrl,
                request.Etiquetas, request.MediaIds, request.GrupoRevisionId.Value,
                request.ApartadosAfectados, request.ContenidoPdfMediaId), cancellationToken);
            QueueNotification(EmailNotificationTypes.InReview, blog, newVersion);
            await db.SaveChangesAsync(cancellationToken);
            await versionTransaction.CommitAsync(cancellationToken);
            return true;
        }

        blog.Slug = await UniqueBlogSlugAsync(request.Titulo, blog.Id, cancellationToken);
        blog.Titulo = request.Titulo.Trim();
        blog.Descripcion = request.Descripcion?.Trim();
        blog.ContenidoMd = request.ContenidoMd;
        blog.PortadaUrl = request.PortadaUrl;
        blog.ContenidoPdfMediaId = request.ContenidoPdfMediaId;
        blog.ActualizadoEn = DateTime.UtcNow;
        blog.BlogEtiquetas.Clear();
        await SetTagsAsync(blog, request.Etiquetas, cancellationToken);
        await AttachMediaAsync(blog, userId, MergeMediaIds(request.MediaIds, request.ContenidoPdfMediaId), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return false;
        }

        blog.EliminadoEn = DateTime.UtcNow;
        blog.ActualizadoEn = blog.EliminadoEn;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetStateAsync(long id, string state, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return false;
        }

        // Instancia, no categoría: una circular publicada sin grupo revisor nunca tuvo EstadoAprobacion distinto de NO_REQUERIDA.
        var siguiendoRevision = blog.EstadoAprobacion != BlogApprovalStates.NotRequired;
        if (state == BlogStates.Published &&
            siguiendoRevision &&
            blog.EstadoAprobacion != BlogApprovalStates.Approved)
        {
            throw new ConflictException("El documento debe contar con una versión aprobada por todo su grupo revisor.");
        }

        if (state == BlogStates.Published && siguiendoRevision)
        {
            throw new ConflictException("Publica la versión validada mediante POST /api/blogs/{id}/versiones/{versionId}/publicar.");
        }

        var seAcabaDePublicar = state == BlogStates.Published && blog.Estado != BlogStates.Published;
        blog.Estado = state;
        if (state == BlogStates.Published)
        {
            blog.PublicadoEn = DateTime.UtcNow;
        }
        blog.ActualizadoEn = DateTime.UtcNow;
        if (seAcabaDePublicar)
            QueueNotification(EmailNotificationTypes.Published, blog);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Registra el evento en la bandeja de salida (<c>documentos.NotificacionesCorreo</c>). Debe llamarse antes
    /// del SaveChanges de la operación para que se confirme en la misma transacción que el cambio.
    /// </summary>
    private void QueueNotification(string tipo, Blog blog, BlogVersion? version = null) =>
        db.NotificacionesCorreo.Add(new NotificacionCorreo
        {
            Tipo = tipo,
            Blog = blog,
            Version = version,
            CreadoEn = DateTime.UtcNow
        });

    public async Task<bool> SetTemplateAsync(long id, string? plantillaId, CancellationToken cancellationToken)
    {
        plantillaId = string.IsNullOrWhiteSpace(plantillaId) ? null : plantillaId.Trim();
        await EnsureTemplateExistsAsync(plantillaId, cancellationToken);
        // La plantilla es solo presentación: se aplica directo, aunque el documento esté publicado o
        // tenga una versión en revisión, y no genera versión ni notificaciones.
        return await db.Blogs
            .Where(x => x.Id == id && x.EliminadoEn == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.PlantillaId, plantillaId), cancellationToken) == 1;
    }

    private IQueryable<Blog> BlogsWithDetails(bool includeApprovals = false)
    {
        var blogs = db.Blogs.AsSplitQuery()
            .Include(x => x.BlogEtiquetas).ThenInclude(x => x.Etiqueta)
            .Include(x => x.Media.Where(m => m.BlogId != null))
            .Include(x => x.AreaDestino)
            .Include(x => x.CargoDestino)
            .Include(x => x.AreasDestino).ThenInclude(x => x.Area)
            .Include(x => x.CargosDestino).ThenInclude(x => x.Cargo);
        return includeApprovals ? blogs.Include(x => x.Aprobaciones) : blogs;
    }

    private async Task<string> UniqueBlogSlugAsync(string title, long? currentId, CancellationToken cancellationToken)
    {
        var baseSlug = NormalizeSlug(title, 200);
        var slug = baseSlug;
        var suffix = 2;
        while (await db.Blogs.AnyAsync(x => x.Slug == slug && x.Id != currentId, cancellationToken))
        {
            var suffixText = $"-{suffix++}";
            slug = $"{baseSlug[..Math.Min(baseSlug.Length, 200 - suffixText.Length)]}{suffixText}";
        }

        return slug;
    }

    private static string NormalizeSlug(string value, int maxLength)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character) !=
                System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }

        }

        var slug = Regex.Replace(builder.ToString().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        slug = slug[..Math.Min(slug.Length, maxLength)].Trim('-');
        return string.IsNullOrEmpty(slug) ? "blog" : slug;
    }

    private static void EnsureContentSize(string content)
    {
        if (Encoding.UTF8.GetByteCount(content) > MaxMarkdownBytes)
        {
            throw new BadRequestException("El contenido Markdown no puede superar 1 MB.");
        }
    }

    private async Task EnsureTemplateExistsAsync(string? plantillaId, CancellationToken cancellationToken)
    {
        if (plantillaId is not null && !await db.BlogPlantillas.AnyAsync(x => x.Id == plantillaId, cancellationToken))
        {
            throw new BadRequestException("La plantilla indicada no existe.");
        }
    }
}
