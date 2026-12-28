using System.Net;
using ApiRespaldoDocumental.Application.Notifications;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Infrastructure.Database;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>Convierte un <see cref="NotificacionCorreo"/> en los correos individuales de sus destinatarios.</summary>
public sealed class NotificationEmailBuilder(
    BlogDbContext db,
    IDbConnectionFactory connectionFactory,
    IOptionsMonitor<EmailSettings> options)
{
    private const string CircularPermission = "blog-ver-circulares";

    private sealed record Recipient(int Id, string NombreUsuario, string Correo);

    public async Task<IReadOnlyList<EmailMessage>> BuildAsync(
        NotificacionCorreo notification, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.AsNoTracking()
            .Include(x => x.AreasDestino)
            .Include(x => x.CargosDestino)
            .SingleOrDefaultAsync(x => x.Id == notification.BlogId && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
            return [];

        var settings = options.CurrentValue;
        return notification.Tipo switch
        {
            EmailNotificationTypes.Published => await BuildPublishedAsync(blog, notification, settings, cancellationToken),
            EmailNotificationTypes.InReview => await BuildReviewAsync(blog, notification.VersionId, settings, cancellationToken),
            EmailNotificationTypes.Validated => await BuildValidatedAsync(blog, notification.VersionId, settings, cancellationToken),
            _ => []
        };
    }

    private async Task<IReadOnlyList<EmailMessage>> BuildPublishedAsync(
        Blog blog, NotificacionCorreo notification, EmailSettings settings, CancellationToken cancellationToken)
    {
        if (blog.Estado != BlogStates.Published ||
            !settings.CategoriasNotificarPublicacion.Contains(blog.Categoria, StringComparer.OrdinalIgnoreCase))
            return [];

        // Al ampliar la audiencia (p. ej. de PRIVADO a PUBLICO) se registra otro aviso de la misma
        // publicación: no se repite a quien ya lo tiene en la bandeja de salida (enviado o por enviar).
        var alreadyNotified = (await db.CorreosSalida.AsNoTracking()
                .Where(x => x.Notificacion != null &&
                            x.Notificacion.Id != notification.Id &&
                            x.Notificacion.BlogId == blog.Id &&
                            x.Notificacion.Tipo == EmailNotificationTypes.Published &&
                            x.Notificacion.VersionId == notification.VersionId)
                .Select(x => x.Destinatario)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var recipients = (await GetAudienceAsync(blog, cancellationToken))
            .Where(user => !alreadyNotified.Contains(user.Correo.Trim()))
            .ToArray();
        var label = CategoryLabel(blog.Categoria);
        var subject = $"{(IsFeminine(blog.Categoria) ? "Nueva" : "Nuevo")} {label} {(IsFeminine(blog.Categoria) ? "publicada" : "publicado")}: {blog.Titulo}";
        var url = FrontUrl(settings, $"blogs/{Uri.EscapeDataString(blog.Slug)}");

        return recipients.Select(user => new EmailMessage(user.Correo, user.NombreUsuario, subject,
            EmailTemplates.Layout(
                subject,
                $"""
                <p>Hola {Html(user.NombreUsuario)},</p>
                <p>Se publicó {(IsFeminine(blog.Categoria) ? "una" : "un")} {label} <strong>{Html(blog.Titulo)}</strong>{CodeSuffix(blog)}.</p>
                {Paragraph(blog.Descripcion)}
                """,
                "Consultar", url))).ToArray();
    }

    private async Task<IReadOnlyList<EmailMessage>> BuildReviewAsync(
        Blog blog, long? versionId, EmailSettings settings, CancellationToken cancellationToken)
    {
        var version = await LoadVersionAsync(blog.Id, versionId, cancellationToken);
        if (version is null || version.Estado != BlogVersionStates.Pending)
            return [];

        var pendingReviewers = version.Revisores.Where(x => !x.ValidadoEn.HasValue).Select(x => x.UsuarioId);
        var recipients = await GetUsersByIdAsync(pendingReviewers, cancellationToken);
        var subject = $"Pendiente de validación: {version.Titulo}";
        var url = FrontUrl(settings, $"blogs/pendientes-validacion/{blog.Id}/versiones/{version.Id}");
        var sections = string.Join("", version.Apartados.OrderBy(x => x.Nombre).Select(x => $"<li>{Html(x.Nombre)}</li>"));

        return recipients.Select(user => new EmailMessage(user.Correo, user.NombreUsuario, subject,
            EmailTemplates.Layout(
                "Tienes un documento por validar",
                $"""
                <p>Hola {Html(user.NombreUsuario)},</p>
                <p>La versión {version.Numero} {Of(blog.Categoria)} {CategoryLabel(blog.Categoria)}
                   <strong>{Html(version.Titulo)}</strong>{CodeSuffix(blog)} entró en revisión y formas parte del grupo
                   revisor <strong>{Html(version.GrupoNombre)}</strong>.</p>
                {(sections.Length > 0 ? $"<p>Apartados afectados:</p><ul>{sections}</ul>" : "")}
                <p>Se podrá publicar cuando todos los integrantes del grupo la validen.</p>
                """,
                "Revisar y validar", url))).ToArray();
    }

    private async Task<IReadOnlyList<EmailMessage>> BuildValidatedAsync(
        Blog blog, long? versionId, EmailSettings settings, CancellationToken cancellationToken)
    {
        var version = await LoadVersionAsync(blog.Id, versionId, cancellationToken);
        // Si ya se publicó antes de procesar el evento, el aviso de validación sigue siendo válido.
        if (version is null ||
            version.Estado is not (BlogVersionStates.Approved or BlogVersionStates.Published))
            return [];

        var recipients = await GetUsersByIdAsync([blog.CreadoPorId, version.ModificadoPorId], cancellationToken);
        var subject = $"Validado por todos los revisores: {version.Titulo}";
        var url = FrontUrl(settings, $"blogs/{Uri.EscapeDataString(blog.Slug)}");

        return recipients.Select(user => new EmailMessage(user.Correo, user.NombreUsuario, subject,
            EmailTemplates.Layout(
                "Tu documento fue validado",
                $"""
                <p>Hola {Html(user.NombreUsuario)},</p>
                <p>Los {version.Revisores.Count} integrantes del grupo revisor <strong>{Html(version.GrupoNombre)}</strong>
                   validaron la versión {version.Numero} {Of(blog.Categoria)} {CategoryLabel(blog.Categoria)}
                   <strong>{Html(version.Titulo)}</strong>{CodeSuffix(blog)}.</p>
                <p>La versión ya puede publicarse.</p>
                """,
                "Ver documento", url))).ToArray();
    }

    private Task<BlogVersion?> LoadVersionAsync(long blogId, long? versionId, CancellationToken cancellationToken) =>
        versionId is null
            ? Task.FromResult<BlogVersion?>(null)
            : db.BlogVersiones.AsNoTracking()
                .Include(x => x.Apartados)
                .Include(x => x.Revisores)
                .SingleOrDefaultAsync(x => x.Id == versionId && x.BlogId == blogId, cancellationToken);

    /// <summary>
    /// Mismas reglas que <c>BlogAccessService</c>:
    /// <list type="bullet">
    /// <item>Con audiencia (cualquier categoría salvo BLOG): usuarios de esas áreas o cargos.</item>
    /// <item>Sin audiencia: manuales y procedimientos, o visibilidad PUBLICO → todos los activos.</item>
    /// <item>Circulares → quien tenga <c>blog-ver-circulares</c>; visibilidad INVITADOS → invitaciones aceptadas.</item>
    /// <item>PRIVADO → nadie más que el autor (aunque tenga destino), así que no se envía.</item>
    /// </list>
    /// </summary>
    private async Task<IReadOnlyList<Recipient>> GetAudienceAsync(Blog blog, CancellationToken cancellationToken)
    {
        const string baseSelect = """
            SELECT DISTINCT u.Id, u.NombreUsuario, u.Correo
            FROM autentificacion.Usuarios u
            WHERE u.Activo = 1 AND u.Correo IS NOT NULL AND LTRIM(RTRIM(u.Correo)) <> ''
            """;
        if (blog.Visibilidad == BlogVisibilities.Private)
            return [];

        var areaIds = blog.AreasDestino.Select(x => x.AreaId).ToArray();
        var cargoIds = blog.CargosDestino.Select(x => x.CargoId).ToArray();
        var hasTargets = BlogCategories.SupportsAudienceTargeting(blog.Categoria) &&
                         (areaIds.Length > 0 || cargoIds.Length > 0);

        string sql;
        if (hasTargets)
        {
            sql = baseSelect + " AND (u.AreaId IN @AreaIds OR u.CargoId IN @CargoIds)";
        }
        else if (BlogCategories.IsAreaRestricted(blog.Categoria) || blog.Visibilidad == BlogVisibilities.Public)
        {
            sql = baseSelect;
        }
        else
        {
            var conditions = new List<string>();
            if (blog.Categoria == BlogCategories.Circulars)
                conditions.Add("""
                    EXISTS (
                        SELECT 1
                        FROM autentificacion.Usuarios_Roles ur
                        INNER JOIN autentificacion.Roles r ON r.Id = ur.RolId AND r.Activo = 1
                        INNER JOIN autentificacion.Roles_Permisos rp ON rp.RolId = ur.RolId
                        INNER JOIN autentificacion.Permisos p ON p.Id = rp.PermisoId
                        WHERE ur.UsuarioId = u.Id AND p.Nombre = @Permission)
                    """);
            if (blog.Visibilidad == BlogVisibilities.Invited)
                conditions.Add("""
                    EXISTS (
                        SELECT 1 FROM documentos.BlogInvitaciones i
                        WHERE i.BlogId = @BlogId AND i.UsuarioId = u.Id AND i.Estado = 'ACEPTADA')
                    """);
            if (conditions.Count == 0)
                return [];
            sql = baseSelect + " AND (" + string.Join(" OR ", conditions) + ")";
        }

        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        var users = await connection.QueryAsync<Recipient>(new CommandDefinition(sql,
            new { AreaIds = areaIds, CargoIds = cargoIds, Permission = CircularPermission, BlogId = blog.Id },
            cancellationToken: cancellationToken));
        return DistinctByEmail(users);
    }

    private async Task<IReadOnlyList<Recipient>> GetUsersByIdAsync(
        IEnumerable<int> ids, CancellationToken cancellationToken)
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return [];

        const string sql = """
            SELECT u.Id, u.NombreUsuario, u.Correo
            FROM autentificacion.Usuarios u
            WHERE u.Id IN @Ids AND u.Activo = 1 AND u.Correo IS NOT NULL AND LTRIM(RTRIM(u.Correo)) <> ''
            """;
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        var users = await connection.QueryAsync<Recipient>(
            new CommandDefinition(sql, new { Ids = distinctIds }, cancellationToken: cancellationToken));
        return DistinctByEmail(users);
    }

    private static Recipient[] DistinctByEmail(IEnumerable<Recipient> users) =>
        users.Select(x => x with { Correo = x.Correo.Trim() })
            .DistinctBy(x => x.Correo, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string FrontUrl(EmailSettings settings, string path) =>
        $"{settings.UrlFrontend.TrimEnd('/')}/{path}";

    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string Paragraph(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : $"<p style=\"color:{EmailTemplates.Muted}\">{Html(value)}</p>";

    private static string CodeSuffix(Blog blog) =>
        string.IsNullOrWhiteSpace(blog.Codigo) ? string.Empty : $" (código {Html(blog.Codigo)})";

    private static string CategoryLabel(string category) => category switch
    {
        BlogCategories.Blog => "blog",
        BlogCategories.Circulars => "circular",
        BlogCategories.Manuals => "manual",
        BlogCategories.Procedures => "procedimiento",
        BlogCategories.Policies => "política",
        BlogCategories.Codes => "código",
        BlogCategories.Regulations => "reglamento",
        BlogCategories.Guidelines => "lineamiento",
        BlogCategories.Guides => "guía",
        BlogCategories.Plans => "plan",
        BlogCategories.Programs => "programa",
        _ => "documento"
    };

    private static bool IsFeminine(string category) =>
        category is BlogCategories.Circulars or BlogCategories.Policies or BlogCategories.Guides;

    /// <summary>"de la circular" / "del manual".</summary>
    private static string Of(string category) => IsFeminine(category) ? "de la" : "del";
}
