using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class BlogAccessService(
    IBlogDbContext db,
    IBlogPermissionService permissions,
    IDbConnectionFactory connectionFactory) : IBlogAccessService
{
    public async Task<(bool Allowed, string Method, long? LinkId)> PuedeVerAsync(
        BlogAccessInfo blog,
        int? userId,
        string? token,
        string? code,
        CancellationToken cancellationToken)
    {
        // Enlace compartido: es una concesión explícita del autor, así que vale aunque el contenido sea
        // PRIVADO o tenga áreas/cargos destino; solo exige que esté publicado (y validado si aplica).
        // Se evalúa antes que la sesión: quien lee por enlace debe cumplir sus reglas (código, usos,
        // expiración) aunque sea el autor o tenga blogs.ver-todos.
        if (!string.IsNullOrEmpty(token))
        {
            return await CheckSharedLinkAsync(blog, token, code, cancellationToken);
        }

        if (userId == blog.CreadoPorId)
        {
            return (true, "AUTOR", null);
        }

        if (userId.HasValue && await permissions.HasAsync(userId.Value, "blogs.ver-todos", cancellationToken))
        {
            return (true, "AUTOR", null);
        }

        // Documento PRIVADO: aunque tenga destino, solo lo ve su autor (y quien tenga blogs.ver-todos).
        // Excepción del flujo de validación: los revisores de una versión pendiente.
        if (blog.Categoria != BlogCategories.Blog && blog.Visibilidad == BlogVisibilities.Private)
        {
            var isPendingReviewer = userId.HasValue && await db.Blogs.AsNoTracking().AnyAsync(
                x => x.Id == blog.Id &&
                     x.Versiones.Any(version => version.Estado == BlogVersionStates.Pending &&
                         version.Revisores.Any(reviewer => reviewer.UsuarioId == userId.Value)),
                cancellationToken);
            return isPendingReviewer ? (true, "REVISION", null) : (false, "PRIVADO", null);
        }

        // Instancia, no categoría: una circular publicada sin grupo revisor queda en NO_REQUERIDA, no en VALIDADO.
        if (blog.EstadoAprobacion != BlogApprovalStates.NotRequired &&
            (blog.Estado != BlogStates.Published || blog.EstadoAprobacion != BlogApprovalStates.Approved))
        {
            return (false, "VALIDACION", null);
        }

        // Una circular publicada es para todos: quien tenga blog-ver-circulares la ve sin exigir audiencia/visibilidad.
        if (blog.Categoria == BlogCategories.Circulars && userId.HasValue &&
            await permissions.HasAsync(userId.Value, "blog-ver-circulares", cancellationToken))
        {
            return (true, "PERMISO", null);
        }

        var hasAudienceTargets = blog.AreaDestinoIds.Count > 0 || blog.CargoDestinoIds.Count > 0;
        if (BlogCategories.SupportsAudienceTargeting(blog.Categoria) && hasAudienceTargets)
        {
            if (!userId.HasValue)
            {
                return (false, "AUDIENCIA", null);
            }

            var organization = await GetUserOrganizationAsync(userId.Value, cancellationToken);
            var matchesArea = organization?.AreaId is int areaId &&
                              blog.AreaDestinoIds.Contains(areaId);
            var matchesCargo = organization?.CargoId is int cargoId &&
                               blog.CargoDestinoIds.Contains(cargoId);
            return matchesArea || matchesCargo
                ? (true, "AUDIENCIA", null)
                : (false, "AUDIENCIA", null);
        }

        if (BlogCategories.IsAreaRestricted(blog.Categoria))
        {
            var activeUser = userId.HasValue
                ? await GetUserOrganizationAsync(userId.Value, cancellationToken)
                : null;
            return activeUser is not null
                ? (true, "AUDIENCIA", null)
                : (false, "AUDIENCIA", null);
        }

        if (blog.Estado != BlogStates.Published)
        {
            return (false, "PUBLICO", null);
        }

        if (blog.Visibilidad == BlogVisibilities.Public)
        {
            return (true, "PUBLICO", null);
        }

        if (blog.Visibilidad == BlogVisibilities.Invited && userId.HasValue)
        {
            var invited = await db.BlogInvitaciones.AsNoTracking().AnyAsync(
                x => x.BlogId == blog.Id &&
                     x.UsuarioId == userId &&
                     x.Estado == BlogInvitationStates.Accepted &&
                     (x.ExpiraEn == null || x.ExpiraEn > DateTime.UtcNow),
                cancellationToken);
            if (invited)
            {
                return (true, "INVITACION", null);
            }
        }

        return (false, blog.Visibilidad == BlogVisibilities.Invited ? "INVITACION" : "PUBLICO", null);
    }

    private async Task<(bool Allowed, string Method, long? LinkId)> CheckSharedLinkAsync(
        BlogAccessInfo blog, string token, string? code, CancellationToken cancellationToken)
    {
        if (!IsPublishedForReaders(blog))
        {
            return (false, "ENLACE", null);
        }

        var link = await db.BlogEnlaces.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Token == token && x.BlogId == blog.Id, cancellationToken);
        if (link is null || link.RevocadoEn.HasValue ||
            (link.ExpiraEn.HasValue && link.ExpiraEn <= DateTime.UtcNow) ||
            (link.MaxUsos.HasValue && link.Usos >= link.MaxUsos))
        {
            return (false, "ENLACE", link?.Id);
        }

        if (link.CodigoHash is not null &&
            (string.IsNullOrEmpty(code) || !BCrypt.Net.BCrypt.Verify(code, link.CodigoHash)))
        {
            return (false, "CODIGO", link.Id);
        }

        var now = DateTime.UtcNow;
        var updated = await db.BlogEnlaces
            .Where(x => x.Id == link.Id && x.RevocadoEn == null &&
                        (x.ExpiraEn == null || x.ExpiraEn > now) &&
                        (x.MaxUsos == null || x.Usos < x.MaxUsos))
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Usos, x => x.Usos + 1), cancellationToken);

        return updated == 1
            ? (true, "ENLACE", link.Id)
            : (false, "ENLACE", link.Id);
    }

    /// <summary>Publicado y, si sigue el flujo de validación, con la versión validada.</summary>
    public static bool IsPublishedForReaders(BlogAccessInfo blog) =>
        blog.Estado == BlogStates.Published &&
        blog.EstadoAprobacion is BlogApprovalStates.NotRequired or BlogApprovalStates.Approved;

    public async Task<UsuarioOrganizacion?> GetUserOrganizationAsync(
        int userId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT
                CASE WHEN a.Activo = 1 THEN u.AreaId END AS AreaId,
                CASE WHEN c.Activo = 1 AND cargoArea.Activo = 1 THEN u.CargoId END AS CargoId
            FROM autentificacion.Usuarios u
            LEFT JOIN autentificacion.Areas a ON a.Id = u.AreaId
            LEFT JOIN autentificacion.Cargos c ON c.Id = u.CargoId
            LEFT JOIN autentificacion.Areas cargoArea ON cargoArea.Id = c.AreaId
            WHERE u.Id = @UserId AND u.Activo = 1;
            """;

        return await connection.QuerySingleOrDefaultAsync<UsuarioOrganizacion>(
            new CommandDefinition(sql, new { UserId = userId }, cancellationToken: cancellationToken));
    }
}
