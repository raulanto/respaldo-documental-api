using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Control de versiones de documentos: validación, publicación, reactivación, borradores, etiquetas, descripción del cambio y borrado lógico.</summary>
public sealed partial class BlogService
{
    public async Task<bool> ApproveAsync(long id, int userId, CancellationToken cancellationToken)
    {
        var versionId = await db.BlogVersiones
            .Where(x => x.BlogId == id && x.Estado == BlogVersionStates.Pending)
            .OrderByDescending(x => x.Numero)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (!versionId.HasValue)
        {
            var blogExists = await db.Blogs.AnyAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
            if (!blogExists)
                return false;
            throw new ConflictException("No hay una versión pendiente de validación.");
        }

        return await ApproveVersionAsync(id, versionId.Value, userId, cancellationToken) is not null;
    }

    public async Task<IReadOnlyList<BlogVersionDto>?> GetVersionsAsync(
        long id, int userId, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            throw new BadRequestException("El historial de versiones solo aplica a documentos.");

        var isAuthor = blog.CreadoPorId == userId;
        var hasGlobalAccess = await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken) ||
                              await permissions.HasAsync(userId, "documentos.aprobar", cancellationToken) ||
                              await permissions.HasAsync(userId, "documentos.versiones.editar", cancellationToken) ||
                              await permissions.HasAsync(userId, "documentos.versiones.eliminar", cancellationToken);
        var isReviewer = await db.BlogVersionRevisores.AnyAsync(
            x => x.UsuarioId == userId && x.Version.BlogId == id, cancellationToken);
        if (!isAuthor && !hasGlobalAccess && !isReviewer)
            throw new ForbiddenException();

        var versions = await db.BlogVersiones.AsNoTracking()
            .Where(x => x.BlogId == id)
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .OrderByDescending(x => x.Numero)
            .ToListAsync(cancellationToken);
        return versions.Select(ToVersionDto).ToArray();
    }

    public Task<bool> IsVersionReviewerAsync(
        long id, int userId, CancellationToken cancellationToken) =>
        db.BlogVersionRevisores.AnyAsync(
            x => x.UsuarioId == userId && x.Version.BlogId == id, cancellationToken);

    public async Task<BlogVersionDto?> CreateVersionAsync(
        long id, int userId, CreateBlogVersionRequest request, CancellationToken cancellationToken)
    {
        EnsureContentSize(request.ContenidoMd);
        var blog = await db.Blogs.SingleOrDefaultAsync(
            x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            throw new BadRequestException("Los blogs no tienen control de versiones de documentos.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var version = await AddVersionAsync(blog, userId, request, cancellationToken);
        QueueNotification(EmailNotificationTypes.InReview, blog, version);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var created = await db.BlogVersiones.AsNoTracking()
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleAsync(x => x.Id == version.Id, cancellationToken);
        return ToVersionDto(created);
    }

    public async Task<BlogVersionDto?> ApproveVersionAsync(
        long id, long versionId, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var version = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == id, cancellationToken);
        if (version is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var reviewer = version.Revisores.SingleOrDefault(x => x.UsuarioId == userId);
        if (reviewer is null)
            throw new ForbiddenException("Solo los integrantes asignados a esta versión pueden validarla.");
        if (version.Estado != BlogVersionStates.Pending)
        {
            await transaction.CommitAsync(cancellationToken);
            return ToVersionDto(version);
        }

        reviewer.ValidadoEn ??= DateTime.UtcNow;
        if (version.Revisores.Count > 0 && version.Revisores.All(x => x.ValidadoEn.HasValue))
        {
            version.Estado = BlogVersionStates.Approved;
            // Solo la última validación cambia el estado (la versión estaba PENDIENTE al entrar): se notifica una vez.
            db.NotificacionesCorreo.Add(new NotificacionCorreo
            {
                Tipo = EmailNotificationTypes.Validated,
                BlogId = id,
                Version = version,
                CreadoEn = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToVersionDto(version);
    }

    public async Task<BlogVersionDto?> PublishVersionAsync(
        long id, long versionId, int userId, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs
            .Include(x => x.BlogEtiquetas).ThenInclude(x => x.Etiqueta)
            .Include(x => x.Media)
            .SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            throw new BadRequestException("Los blogs no usan publicación por versión.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var version = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == id, cancellationToken);
        if (version is null)
            return null;
        if (version.Estado != BlogVersionStates.Approved ||
            version.Revisores.Count == 0 ||
            version.Revisores.Any(x => !x.ValidadoEn.HasValue))
            throw new ConflictException("La versión solo puede publicarse cuando todos los revisores la hayan validado.");

        var previousPublished = await db.BlogVersiones
            .Where(x => x.BlogId == id && x.Estado == BlogVersionStates.Published)
            .ToListAsync(cancellationToken);
        foreach (var previous in previousPublished)
            previous.Estado = BlogVersionStates.Superseded;

        blog.Slug = await UniqueBlogSlugAsync(version.Titulo, blog.Id, cancellationToken);
        blog.Titulo = version.Titulo;
        blog.Descripcion = version.Descripcion;
        blog.ContenidoMd = version.ContenidoMd;
        blog.PortadaUrl = version.PortadaUrl;
        blog.ContenidoPdfMediaId = version.ContenidoPdfMediaId;
        blog.Estado = BlogStates.Published;
        blog.EstadoAprobacion = BlogApprovalStates.Approved;
        blog.AprobadoPorId = version.Revisores
            .OrderByDescending(x => x.ValidadoEn)
            .Select(x => (int?)x.UsuarioId)
            .FirstOrDefault();
        blog.AprobadoEn = version.Revisores.Max(x => x.ValidadoEn);
        blog.PublicadoEn = DateTime.UtcNow;
        blog.ActualizadoEn = blog.PublicadoEn;
        blog.BlogEtiquetas.Clear();
        var tags = JsonSerializer.Deserialize<string[]>(version.EtiquetasJson) ?? [];
        await SetTagsAsync(blog, tags, cancellationToken);
        var mediaIds = JsonSerializer.Deserialize<long[]>(version.MediaIdsJson) ?? [];
        // La autoría de los archivos se validó al crear la versión; aquí solo se exige que
        // sigan existiendo y no pertenezcan a otro documento.
        await AttachMediaAsync(blog, null, mediaIds, cancellationToken);
        version.Estado = BlogVersionStates.Published;
        QueueNotification(EmailNotificationTypes.Published, blog, version);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToVersionDto(version);
    }

    public async Task<BlogVersionDto?> ReactivateVersionAsync(
        long id, long versionId, int userId, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs
            .Include(x => x.BlogEtiquetas).ThenInclude(x => x.Etiqueta)
            .Include(x => x.Media)
            .SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            throw new BadRequestException("Los blogs no usan historial de versiones.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var version = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == id, cancellationToken);
        if (version is null)
            return null;
        if (version.Estado != BlogVersionStates.Superseded)
            throw new ConflictException("Solo una versión reemplazada puede reactivarse.");

        var currentPublished = await db.BlogVersiones
            .Where(x => x.BlogId == id && x.Estado == BlogVersionStates.Published)
            .ToListAsync(cancellationToken);
        foreach (var current in currentPublished)
            current.Estado = BlogVersionStates.Superseded;

        blog.Slug = await UniqueBlogSlugAsync(version.Titulo, blog.Id, cancellationToken);
        blog.Titulo = version.Titulo;
        blog.Descripcion = version.Descripcion;
        blog.ContenidoMd = version.ContenidoMd;
        blog.PortadaUrl = version.PortadaUrl;
        blog.ContenidoPdfMediaId = version.ContenidoPdfMediaId;
        blog.Estado = BlogStates.Published;
        blog.EstadoAprobacion = BlogApprovalStates.Approved;
        blog.AprobadoPorId = userId;
        blog.AprobadoEn = DateTime.UtcNow;
        blog.PublicadoEn = DateTime.UtcNow;
        blog.ActualizadoEn = blog.PublicadoEn;
        blog.BlogEtiquetas.Clear();
        var tags = JsonSerializer.Deserialize<string[]>(version.EtiquetasJson) ?? [];
        await SetTagsAsync(blog, tags, cancellationToken);
        var mediaIds = JsonSerializer.Deserialize<long[]>(version.MediaIdsJson) ?? [];
        await AttachMediaAsync(blog, null, mediaIds, cancellationToken);
        version.Estado = BlogVersionStates.Published;
        QueueNotification(EmailNotificationTypes.Published, blog, version);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToVersionDto(version);
    }

    public async Task<BlogVersionDto?> SetVersionLabelAsync(
        long id, long versionId, string etiqueta, CancellationToken cancellationToken)
    {
        var label = NormalizeVersionLabel(etiqueta);
        var version = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(
                x => x.Id == versionId && x.BlogId == id && x.Blog.EliminadoEn == null, cancellationToken);
        if (version is null)
            return null;
        if (await db.BlogVersiones.AnyAsync(
                x => x.BlogId == id && x.Id != versionId && x.Etiqueta == label, cancellationToken))
            throw new ConflictException($"Ya existe la versión {label} en este documento.");

        version.Etiqueta = label;
        await db.SaveChangesAsync(cancellationToken);
        return ToVersionDto(version);
    }

    public async Task<BlogVersionDto?> DuplicateVersionAsync(
        long id, long versionId, int userId, string? etiqueta, CancellationToken cancellationToken)
    {
        var label = string.IsNullOrWhiteSpace(etiqueta) ? null : NormalizeVersionLabel(etiqueta);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var blog = await db.Blogs.SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;
        if (!BlogCategories.RequiresApproval(blog.Categoria))
            throw new BadRequestException("Los blogs no tienen control de versiones de documentos.");
        var source = await db.BlogVersiones
            .Include(x => x.Apartados)
            .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == id, cancellationToken);
        if (source is null)
            return null;
        if (await db.BlogVersiones.AnyAsync(
                x => x.BlogId == id && x.Estado == BlogVersionStates.Draft, cancellationToken))
            throw new ConflictException(
                "Este documento ya tiene un borrador en curso. Envíalo, edítalo o elimínalo antes de crear otro.");
        if (label is not null && await db.BlogVersiones.AnyAsync(
                x => x.BlogId == id && x.Etiqueta == label, cancellationToken))
            throw new ConflictException($"Ya existe la versión {label} en este documento.");

        var number = await NextVersionNumberAsync(id, cancellationToken);
        var copy = new BlogVersion
        {
            Blog = blog,
            Numero = number,
            Etiqueta = label ?? await DefaultVersionLabelAsync(id, number, cancellationToken),
            Estado = BlogVersionStates.Draft,
            GrupoId = source.GrupoId,
            GrupoNombre = source.GrupoNombre,
            ModificadoPorId = userId,
            ModificadoEn = DateTime.UtcNow,
            Titulo = source.Titulo,
            Descripcion = source.Descripcion,
            ContenidoMd = source.ContenidoMd,
            PortadaUrl = source.PortadaUrl,
            ContenidoPdfMediaId = source.ContenidoPdfMediaId,
            EtiquetasJson = source.EtiquetasJson,
            MediaIdsJson = source.MediaIdsJson,
            DescripcionCambio = source.DescripcionCambio,
            Apartados = source.Apartados.Select(x => new BlogVersionApartado { Nombre = x.Nombre }).ToList()
        };
        db.BlogVersiones.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var created = await db.BlogVersiones.AsNoTracking()
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleAsync(x => x.Id == copy.Id, cancellationToken);
        return ToVersionDto(created);
    }

    public async Task<BlogVersionDto?> SubmitDraftVersionAsync(
        long id, long versionId, CancellationToken cancellationToken)
    {
        var blog = await BlogsWithDetails().SingleOrDefaultAsync(
            x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return null;

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var draft = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == id, cancellationToken);
        if (draft is null)
            return null;
        if (draft.Estado != BlogVersionStates.Draft)
            throw new ConflictException("Solo un borrador puede enviarse a validación.");

        if (blog.Estado != BlogStates.Published)
            await CopyVersionContentToBlogAsync(blog, draft, cancellationToken);
        await SubmitDraftAsync(blog, draft, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToVersionDto(draft);
    }

    public async Task<BlogVersionDto?> SetVersionChangeDescriptionAsync(
        long id, long versionId, string? descripcion, CancellationToken cancellationToken)
    {
        var text = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (text is { Length: > 1000 })
            throw new BadRequestException("La descripción de la modificación puede tener hasta 1000 caracteres.");

        var version = await db.BlogVersiones
            .Include(x => x.Apartados)
            .Include(x => x.Revisores)
            .Include(x => x.ContenidoPdfMedia)
            .SingleOrDefaultAsync(
                x => x.Id == versionId && x.BlogId == id && x.Blog.EliminadoEn == null, cancellationToken);
        if (version is null)
            return null;

        version.DescripcionCambio = text;
        await db.SaveChangesAsync(cancellationToken);
        return ToVersionDto(version);
    }

    public async Task<bool> DeleteVersionAsync(
        long id, long versionId, int userId, CancellationToken cancellationToken)
    {
        var version = await db.BlogVersiones.SingleOrDefaultAsync(
            x => x.Id == versionId && x.BlogId == id && x.Blog.EliminadoEn == null, cancellationToken);
        if (version is null)
            return false;
        // El contenido publicado del documento proviene de esta versión: primero hay que publicar o reactivar otra.
        if (version.Estado == BlogVersionStates.Published)
            throw new ConflictException(
                "No se puede eliminar la versión publicada vigente. Publica o reactiva otra versión antes de eliminarla.");

        version.EliminadoEn = DateTime.UtcNow;
        version.EliminadoPorId = userId;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Siguiente consecutivo interno; cuenta también las versiones eliminadas (índice único BlogId + Numero).</summary>
    private async Task<int> NextVersionNumberAsync(long blogId, CancellationToken cancellationToken) =>
        (await db.BlogVersiones.IgnoreQueryFilters()
            .Where(x => x.BlogId == blogId)
            .Select(x => (int?)x.Numero)
            .MaxAsync(cancellationToken) ?? 0) + 1;

    /// <summary>"{numero}.0.0", salvo que ya exista en el documento (entonces queda sin etiqueta y se edita a mano).</summary>
    private async Task<string?> DefaultVersionLabelAsync(long blogId, int number, CancellationToken cancellationToken)
    {
        var label = $"{number}.0.0";
        return await db.BlogVersiones.AnyAsync(x => x.BlogId == blogId && x.Etiqueta == label, cancellationToken)
            || db.BlogVersiones.Local.Any(x => x.BlogId == blogId && x.Etiqueta == label)
            ? null
            : label;
    }

    private static readonly Regex VersionLabelPattern = new(@"^\d{1,4}(\.\d{1,4}){0,3}$", RegexOptions.Compiled);

    /// <summary>Acepta "2.1.2" o "v2.1.2" (de 1 a 4 números separados por puntos).</summary>
    private static string NormalizeVersionLabel(string? etiqueta)
    {
        var label = (etiqueta ?? string.Empty).Trim();
        if (label.StartsWith('v') || label.StartsWith('V'))
            label = label[1..].Trim();
        if (label.Length == 0 || label.Length > 20 || !VersionLabelPattern.IsMatch(label))
            throw new BadRequestException("La versión debe tener el formato 2.1.0: de 1 a 4 números separados por puntos.");
        return label;
    }

    private sealed record DraftContent(
        string Titulo,
        string? Descripcion,
        string ContenidoMd,
        string? PortadaUrl,
        IReadOnlyList<string> Etiquetas,
        IReadOnlyList<long>? MediaIds,
        long? ContenidoPdfMediaId,
        int? GrupoRevisionId,
        IReadOnlyList<string>? ApartadosAfectados);

    /// <summary>
    /// Crea o actualiza la versión BORRADOR del documento. No asigna revisores ni notifica; el grupo y los
    /// apartados son opcionales hasta enviarla (<see cref="SubmitDraftAsync"/>).
    /// </summary>
    private async Task<BlogVersion> UpsertDraftVersionAsync(
        Blog blog, int userId, DraftContent content, BlogVersion? draft, CancellationToken cancellationToken)
    {
        await EnsureContenidoPdfValidoAsync(blog.Categoria, content.ContenidoPdfMediaId, cancellationToken);
        DocumentoGrupoRevision? group = null;
        if (content.GrupoRevisionId is int groupId)
        {
            group = await db.GruposRevision.SingleOrDefaultAsync(x => x.Id == groupId && x.Activo, cancellationToken)
                ?? throw new BadRequestException("El grupo revisor no existe o está inactivo.");
        }

        var sections = (content.ApartadosAfectados ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (sections.Any(x => x.Length > 150))
            throw new BadRequestException("Cada apartado afectado puede tener hasta 150 caracteres.");

        var tags = content.Etiquetas.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mediaIds = MergeMediaIds(content.MediaIds, content.ContenidoPdfMediaId);
        // Vincula los archivos al documento para que BlogMaintenanceService no los depure mientras dura el borrador.
        await AttachMediaAsync(blog, userId, mediaIds, cancellationToken);

        if (draft is null)
        {
            var nextNumber = await NextVersionNumberAsync(blog.Id, cancellationToken);
            draft = new BlogVersion
            {
                Blog = blog,
                Numero = nextNumber,
                Etiqueta = await DefaultVersionLabelAsync(blog.Id, nextNumber, cancellationToken),
                Estado = BlogVersionStates.Draft
            };
            db.BlogVersiones.Add(draft);
        }

        draft.GrupoId = group?.Id;
        draft.GrupoNombre = group?.Nombre ?? string.Empty;
        draft.ModificadoPorId = userId;
        draft.ModificadoEn = DateTime.UtcNow;
        draft.Titulo = content.Titulo.Trim();
        draft.Descripcion = content.Descripcion?.Trim();
        draft.ContenidoMd = content.ContenidoMd;
        draft.PortadaUrl = content.PortadaUrl;
        draft.ContenidoPdfMediaId = content.ContenidoPdfMediaId;
        draft.EtiquetasJson = JsonSerializer.Serialize(tags);
        draft.MediaIdsJson = JsonSerializer.Serialize(mediaIds);

        // Apartados por diferencia (la clave es VersionId + Nombre): quitar y volver a agregar el mismo nombre
        // en un solo SaveChanges chocaría en el seguimiento de EF.
        foreach (var removed in draft.Apartados
                     .Where(x => !sections.Contains(x.Nombre, StringComparer.OrdinalIgnoreCase)).ToList())
            draft.Apartados.Remove(removed);
        foreach (var name in sections.Where(name =>
                     !draft.Apartados.Any(x => string.Equals(x.Nombre, name, StringComparison.OrdinalIgnoreCase))))
            draft.Apartados.Add(new BlogVersionApartado { Nombre = name });

        return draft;
    }

    /// <summary>
    /// Envía el borrador: si el documento sigue el flujo de revisión, pasa a PENDIENTE con los revisores del
    /// grupo y se avisa a los revisores; una circular sin grupo se publica directamente.
    /// </summary>
    private async Task SubmitDraftAsync(Blog blog, BlogVersion draft, CancellationToken cancellationToken)
    {
        if (BlogCategories.NeedsReviewGroup(blog.Categoria, draft.GrupoId.HasValue))
        {
            if (draft.GrupoId is not int groupId)
                throw new BadRequestException("Selecciona un grupo de revisión para enviar el documento a validación.");
            if (draft.Apartados.Count == 0)
                throw new BadRequestException("Indica al menos un apartado afectado para enviar el documento a validación.");

            var group = await db.GruposRevision
                .Include(x => x.Usuarios)
                .SingleOrDefaultAsync(x => x.Id == groupId && x.Activo, cancellationToken)
                ?? throw new BadRequestException("El grupo revisor no existe o está inactivo.");
            if (group.Usuarios.Count == 0)
                throw new BadRequestException("El grupo revisor debe tener al menos un usuario.");
            foreach (var member in group.Usuarios)
            {
                var reviewer = await users.GetByIdAsync(member.UsuarioId, cancellationToken);
                if (reviewer is null || !reviewer.Activo)
                    throw new BadRequestException("Todos los integrantes del grupo revisor deben estar activos.");
            }

            draft.Revisores.Clear();
            foreach (var member in group.Usuarios)
                draft.Revisores.Add(new BlogVersionRevisor { UsuarioId = member.UsuarioId });
            draft.Estado = BlogVersionStates.Pending;
            draft.ModificadoEn = DateTime.UtcNow;
            if (blog.Estado != BlogStates.Published)
                blog.EstadoAprobacion = BlogApprovalStates.Pending;
            QueueNotification(EmailNotificationTypes.InReview, blog, draft);
            return;
        }

        // Circular sin grupo revisor: no hay validación, el borrador se publica al enviarse.
        var previousPublished = await db.BlogVersiones
            .Where(x => x.BlogId == blog.Id && x.Estado == BlogVersionStates.Published)
            .ToListAsync(cancellationToken);
        foreach (var previous in previousPublished)
            previous.Estado = BlogVersionStates.Superseded;

        await CopyVersionContentToBlogAsync(blog, draft, cancellationToken);
        blog.Estado = BlogStates.Published;
        blog.EstadoAprobacion = BlogApprovalStates.NotRequired;
        blog.PublicadoEn = DateTime.UtcNow;
        blog.ActualizadoEn = blog.PublicadoEn;
        draft.Estado = BlogVersionStates.Published;
        QueueNotification(EmailNotificationTypes.Published, blog, draft);
    }

    /// <summary>Copia al blog el contenido de una versión (título, slug, texto, portada, PDF, etiquetas y archivos).</summary>
    private async Task CopyVersionContentToBlogAsync(Blog blog, BlogVersion version, CancellationToken cancellationToken)
    {
        blog.Slug = await UniqueBlogSlugAsync(version.Titulo, blog.Id, cancellationToken);
        blog.Titulo = version.Titulo;
        blog.Descripcion = version.Descripcion;
        blog.ContenidoMd = version.ContenidoMd;
        blog.PortadaUrl = version.PortadaUrl;
        blog.ContenidoPdfMediaId = version.ContenidoPdfMediaId;
        blog.ActualizadoEn = DateTime.UtcNow;
        blog.BlogEtiquetas.Clear();
        await SetTagsAsync(blog, JsonSerializer.Deserialize<string[]>(version.EtiquetasJson) ?? [], cancellationToken);
        await AttachMediaAsync(blog, null, JsonSerializer.Deserialize<long[]>(version.MediaIdsJson) ?? [], cancellationToken);
    }

    private async Task<BlogVersion> AddVersionAsync(
        Blog blog, int userId, CreateBlogVersionRequest request, CancellationToken cancellationToken)
    {
        await EnsureContenidoPdfValidoAsync(blog.Categoria, request.ContenidoPdfMediaId, cancellationToken);
        var group = await db.GruposRevision
            .Include(x => x.Usuarios)
            .SingleOrDefaultAsync(x => x.Id == request.GrupoRevisionId && x.Activo, cancellationToken)
            ?? throw new BadRequestException("El grupo revisor no existe o está inactivo.");
        if (group.Usuarios.Count == 0)
            throw new BadRequestException("El grupo revisor debe tener al menos un usuario.");

        foreach (var member in group.Usuarios)
        {
            var reviewer = await users.GetByIdAsync(member.UsuarioId, cancellationToken);
            if (reviewer is null || !reviewer.Activo)
                throw new BadRequestException("Todos los integrantes del grupo revisor deben estar activos.");
        }

        var sections = request.ApartadosAfectados
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (sections.Length == 0 || sections.Any(x => x.Length > 150))
            throw new BadRequestException("Indica al menos un apartado afectado, de hasta 150 caracteres.");

        var tags = request.Etiquetas.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mediaIds = MergeMediaIds(request.MediaIds, request.ContenidoPdfMediaId);
        // Valida la autoría al enviar la versión y vincula los archivos al documento para
        // que BlogMaintenanceService no los depure como huérfanos mientras dura la revisión.
        await AttachMediaAsync(blog, userId, mediaIds, cancellationToken);
        var nextNumber = await NextVersionNumberAsync(blog.Id, cancellationToken);
        var version = new BlogVersion
        {
            Blog = blog,
            Numero = nextNumber,
            Etiqueta = await DefaultVersionLabelAsync(blog.Id, nextNumber, cancellationToken),
            GrupoId = group.Id,
            GrupoNombre = group.Nombre,
            ModificadoPorId = userId,
            ModificadoEn = DateTime.UtcNow,
            Estado = BlogVersionStates.Pending,
            Titulo = request.Titulo.Trim(),
            Descripcion = request.Descripcion?.Trim(),
            ContenidoMd = request.ContenidoMd,
            PortadaUrl = request.PortadaUrl,
            ContenidoPdfMediaId = request.ContenidoPdfMediaId,
            EtiquetasJson = JsonSerializer.Serialize(tags),
            MediaIdsJson = JsonSerializer.Serialize(mediaIds),
            Apartados = sections.Select(name => new BlogVersionApartado { Nombre = name }).ToList(),
            Revisores = group.Usuarios.Select(member => new BlogVersionRevisor
            {
                UsuarioId = member.UsuarioId
            }).ToList()
        };
        db.BlogVersiones.Add(version);
        return version;
    }

    private static BlogVersionDto ToVersionDto(BlogVersion version) =>
        new(
            version.Id,
            version.BlogId,
            version.Numero,
            version.Etiqueta,
            version.Estado,
            version.Titulo,
            version.Descripcion,
            version.ContenidoMd,
            version.PortadaUrl,
            version.ContenidoPdfMediaId,
            version.ContenidoPdfMedia is { } pdf ? $"/uploads/blog-media/{Path.GetFileName(pdf.RutaStorage)}" : null,
            JsonSerializer.Deserialize<string[]>(version.EtiquetasJson) ?? Array.Empty<string>(),
            JsonSerializer.Deserialize<long[]>(version.MediaIdsJson) ?? Array.Empty<long>(),
            version.ModificadoPorId,
            new DateTimeOffset(DateTime.SpecifyKind(version.ModificadoEn, DateTimeKind.Utc)),
            version.GrupoId,
            version.GrupoNombre,
            version.Apartados.OrderBy(x => x.Nombre).Select(x => x.Nombre).ToArray(),
            version.Revisores.OrderBy(x => x.UsuarioId)
                .Select(x => new BlogVersionReviewerDto(
                    x.UsuarioId,
                    x.ValidadoEn.HasValue
                        ? new DateTimeOffset(DateTime.SpecifyKind(x.ValidadoEn.Value, DateTimeKind.Utc))
                        : null))
                .ToArray(),
            version.DescripcionCambio);
}
