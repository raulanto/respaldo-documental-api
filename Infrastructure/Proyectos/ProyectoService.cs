using System.Security.Cryptography;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Application.Proyectos;
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Domain.Proyectos;
using ApiRespaldoDocumental.Infrastructure.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using ApiRespaldoDocumental.Infrastructure.Notifications;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiRespaldoDocumental.Infrastructure.Proyectos;

public sealed class ProyectoService(
    BlogDbContext db,
    IBlogAccessService blogAccess,
    IBlogPermissionService permissions,
    IMarkdownRenderer markdownRenderer,
    IUsuarioRepository users,
    IOptionsMonitor<EmailSettings> emailOptions,
    IDataProtectionProvider dataProtection) : IProyectoService
{
    private readonly IDataProtector linkCodeProtector =
        dataProtection.CreateProtector("ApiRespaldoDocumental.ProyectoEnlaces.Codigo");

    public async Task<ProyectoDto> CreateAsync(
        int userId, CreateProyectoRequest request, CancellationToken cancellationToken)
    {
        var proyecto = new Proyecto
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim(),
            CreadoPorId = userId,
            CreadoEn = DateTime.UtcNow,
            ActualizadoEn = DateTime.UtcNow
        };
        db.Proyectos.Add(proyecto);
        await db.SaveChangesAsync(cancellationToken);

        if (request.BlogIds is { Count: > 0 })
        {
            foreach (var blogId in request.BlogIds.Distinct())
            {
                await EnsureCanAttachAsync(blogId, userId, cancellationToken);
                db.ProyectoDocumentos.Add(new ProyectoDocumento
                {
                    ProyectoId = proyecto.Id,
                    BlogId = blogId,
                    AgregadoPorId = userId,
                    AgregadoEn = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        return await GetByIdAsync(proyecto.Id, userId, cancellationToken)
            ?? throw new InvalidOperationException("No fue posible recuperar el proyecto creado.");
    }

    public async Task<ProyectoDto?> GetByIdAsync(long id, int userId, CancellationToken cancellationToken)
    {
        var proyecto = await ProyectosWithDocumentos()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (proyecto is null || !await CanViewAsync(proyecto, userId, cancellationToken))
        {
            return null;
        }

        return ToDto(proyecto);
    }

    public async Task<ProyectoListDto> ListAsync(
        ProyectoQuery query, int userId, CancellationToken cancellationToken)
    {
        var proyectos = db.Proyectos.AsNoTracking().AsQueryable();
        if (!await permissions.HasAsync(userId, "proyectos.ver-todos", cancellationToken))
        {
            proyectos = proyectos.Where(x => x.CreadoPorId == userId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            proyectos = proyectos.Where(x => EF.Functions.Like(x.Nombre, $"%{term}%"));
        }

        var total = await proyectos.CountAsync(cancellationToken);
        var items = await proyectos
            .OrderByDescending(x => x.ActualizadoEn)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new ProyectoSummaryDto(
                x.Id, x.Nombre, x.Descripcion, x.CreadoPorId, x.Documentos.Count, x.CreadoEn, x.ActualizadoEn))
            .ToListAsync(cancellationToken);

        return new ProyectoListDto(items, query.Page, query.PageSize, total);
    }

    public async Task<bool> UpdateAsync(
        long id, int userId, UpdateProyectoRequest request, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (proyecto is null)
        {
            return false;
        }
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.editar", cancellationToken);

        proyecto.Nombre = request.Nombre.Trim();
        proyecto.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
        proyecto.ActualizadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(long id, int userId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (proyecto is null)
        {
            return false;
        }
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.eliminar", cancellationToken);

        proyecto.EliminadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ProyectoDto?> AddDocumentAsync(
        long id, int userId, long blogId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.Include(x => x.Documentos)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (proyecto is null)
        {
            return null;
        }
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.editar", cancellationToken);
        await EnsureCanAttachAsync(blogId, userId, cancellationToken);

        if (proyecto.Documentos.All(x => x.BlogId != blogId))
        {
            db.ProyectoDocumentos.Add(new ProyectoDocumento
            {
                ProyectoId = id,
                BlogId = blogId,
                AgregadoPorId = userId,
                AgregadoEn = DateTime.UtcNow
            });
            proyecto.ActualizadoEn = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return await GetByIdAsync(id, userId, cancellationToken);
    }

    public async Task<bool> RemoveDocumentAsync(
        long id, int userId, long blogId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (proyecto is null)
        {
            return false;
        }
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.editar", cancellationToken);

        var deleted = await db.ProyectoDocumentos
            .Where(x => x.ProyectoId == id && x.BlogId == blogId)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            proyecto.ActualizadoEn = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return deleted > 0;
    }

    public async Task<IReadOnlyList<ProyectoLinkDto>> GetLinksAsync(
        long id, int userId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        return (await db.ProyectoEnlaces.AsNoTracking().Where(x => x.ProyectoId == id)
                .OrderByDescending(x => x.CreadoEn)
                .ToListAsync(cancellationToken))
            .Select(x => new ProyectoLinkDto(
                x.Id, x.Token, SharedLinkUrl(x.Token), x.CodigoHash is not null, UnprotectLinkCode(x.CodigoCifrado),
                x.ExpiraEn, x.MaxUsos, x.Usos, x.RevocadoEn.HasValue, x.CreadoEn))
            .ToArray();
    }

    public async Task<ProyectoLinkCreatedDto> CreateLinkAsync(
        long id, int userId, CreateProyectoLinkRequest request, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        var code = request.Codigo;
        var entity = new ProyectoEnlace
        {
            ProyectoId = id,
            Token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
            CodigoHash = code is null ? null : BCrypt.Net.BCrypt.HashPassword(code),
            CodigoCifrado = code is null ? null : linkCodeProtector.Protect(code),
            ExpiraEn = request.ExpiraEn?.UtcDateTime,
            MaxUsos = request.MaxUsos,
            CreadoPorId = userId,
            CreadoEn = DateTime.UtcNow
        };
        db.ProyectoEnlaces.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new ProyectoLinkCreatedDto(
            entity.Id, entity.Token, SharedLinkUrl(entity.Token), code, entity.ExpiraEn, entity.MaxUsos);
    }

    public async Task<bool> RevokeLinkAsync(long id, int userId, long linkId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        var link = await db.ProyectoEnlaces.SingleOrDefaultAsync(
            x => x.Id == linkId && x.ProyectoId == id && x.RevocadoEn == null, cancellationToken);
        if (link is null)
        {
            return false;
        }

        link.RevocadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteLinkAsync(long id, int userId, long linkId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        return await db.ProyectoEnlaces
            .Where(x => x.Id == linkId && x.ProyectoId == id)
            .ExecuteDeleteAsync(cancellationToken) == 1;
    }

    public async Task<(int StatusCode, ProyectoReadDto? Result)> ReadByTokenAsync(
        string token, string? codigo, CancellationToken cancellationToken)
    {
        var link = await db.ProyectoEnlaces.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Token == token, cancellationToken);
        if (link is null)
        {
            return (404, null);
        }

        var proyecto = await ProyectosWithDocumentos()
            .SingleOrDefaultAsync(x => x.Id == link.ProyectoId, cancellationToken);
        if (proyecto is null || link.RevocadoEn.HasValue ||
            (link.ExpiraEn.HasValue && link.ExpiraEn <= DateTime.UtcNow) ||
            (link.MaxUsos.HasValue && link.Usos >= link.MaxUsos))
        {
            return (404, null);
        }

        if (link.CodigoHash is not null &&
            (string.IsNullOrEmpty(codigo) || !BCrypt.Net.BCrypt.Verify(codigo, link.CodigoHash)))
        {
            return (403, null);
        }

        var now = DateTime.UtcNow;
        var updated = await db.ProyectoEnlaces
            .Where(x => x.Id == link.Id && x.RevocadoEn == null &&
                        (x.ExpiraEn == null || x.ExpiraEn > now) &&
                        (x.MaxUsos == null || x.Usos < x.MaxUsos))
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Usos, x => x.Usos + 1), cancellationToken);
        if (updated != 1)
        {
            return (404, null);
        }

        // El enlace es una concesión explícita (igual que el de un blog): solo exige que cada
        // documento adjunto esté publicado (y validado si sigue el flujo de revisión), sin mirar
        // visibilidad, audiencia ni quién lo pidió.
        var documentos = proyecto.Documentos
            .Where(x => x.Blog.EliminadoEn == null && BlogAccessService.IsPublishedForReaders(BlogMapping.ToAccessInfo(x.Blog)))
            .OrderBy(x => x.AgregadoEn)
            .Select(x => new ProyectoDocumentoPublicoDto(
                x.BlogId, x.Blog.Titulo, x.Blog.Descripcion, x.Blog.Categoria,
                markdownRenderer.Render(x.Blog.ContenidoMd),
                BlogMapping.ResolvePdfUrl(x.Blog.ContenidoPdfMediaId, x.Blog.Media)))
            .ToArray();

        return (200, new ProyectoReadDto(proyecto.Id, proyecto.Nombre, proyecto.Descripcion, proyecto.ActualizadoEn, documentos));
    }

    public async Task<IReadOnlyList<ProyectoInvitationDto>> GetInvitationsAsync(
        long id, int userId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        return (await db.ProyectoInvitaciones.AsNoTracking().Where(x => x.ProyectoId == id)
                .OrderByDescending(x => x.CreadoEn)
                .ToListAsync(cancellationToken))
            .Select(x => new ProyectoInvitationDto(
                x.Id, x.UsuarioId, x.Email, x.Estado, x.Estado == BlogInvitationStates.Revoked,
                InvitationUrl(x.Token), x.CodigoHash is not null, UnprotectLinkCode(x.CodigoCifrado),
                x.MaxUsos, x.Usos, x.ExpiraEn, x.CreadoEn, x.AceptadaEn))
            .ToArray();
    }

    public async Task<ProyectoInvitationCreatedDto> CreateInvitationAsync(
        long id, int userId, CreateProyectoInvitationRequest request, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        // Invitación a un usuario del sistema: el correo sale a su cuenta. Por correo: a la dirección indicada.
        string? recipientEmail = request.Email?.Trim();
        string? recipientName = null;
        if (request.UsuarioId is int invitedUserId)
        {
            var invited = await users.GetByIdAsync(invitedUserId, cancellationToken);
            if (invited is null || !invited.Activo)
                throw new BadRequestException("El usuario invitado no existe o está inactivo.");
            if (await db.ProyectoInvitaciones.AnyAsync(
                    x => x.ProyectoId == id && x.UsuarioId == invitedUserId &&
                         (x.Estado == BlogInvitationStates.Pending || x.Estado == BlogInvitationStates.Accepted),
                    cancellationToken))
                throw new ConflictException("Ese usuario ya tiene una invitación activa para este proyecto.");
            recipientEmail = string.IsNullOrWhiteSpace(invited.Correo) ? null : invited.Correo.Trim();
            recipientName = invited.NombreUsuario;
        }

        var code = string.IsNullOrWhiteSpace(request.Codigo) ? null : request.Codigo;
        var entity = new ProyectoInvitacion
        {
            ProyectoId = id,
            UsuarioId = request.UsuarioId,
            Email = request.Email?.Trim(),
            Token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
            ExpiraEn = request.ExpiraEn?.UtcDateTime,
            CodigoHash = code is null ? null : BCrypt.Net.BCrypt.HashPassword(code),
            CodigoCifrado = code is null ? null : linkCodeProtector.Protect(code),
            MaxUsos = request.MaxUsos,
            InvitadoPorId = userId,
            CreadoEn = DateTime.UtcNow
        };
        db.ProyectoInvitaciones.Add(entity);

        var url = InvitationUrl(entity.Token);
        if (recipientEmail is not null)
        {
            // Se guarda en la bandeja de salida junto con la invitación; EmailOutboxWorker lo envía.
            var inviter = await users.GetByIdAsync(userId, cancellationToken);
            var subject = $"Invitación: {proyecto.Nombre}";
            db.CorreosSalida.Add(new CorreoSalida
            {
                Destinatario = recipientEmail,
                NombreDestinatario = recipientName,
                Asunto = subject.Length > 300 ? subject[..300] : subject,
                // El código viaja en el correo; EmailOutboxWorker vacía CuerpoHtml al enviarlo.
                CuerpoHtml = EmailTemplates.Invitation(
                    proyecto.Nombre, inviter?.NombreUsuario, url, entity.ExpiraEn, code, entity.MaxUsos,
                    heading: "Te invitaron a ver un proyecto", verb: "ver", buttonText: "Ver proyecto"),
                CreadoEn = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        return new ProyectoInvitationCreatedDto(
            entity.Id, entity.Token, url, code, entity.MaxUsos, entity.ExpiraEn, recipientEmail is not null);
    }

    public async Task<bool> RevokeInvitationAsync(long id, int userId, long invitationId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        var invitation = await db.ProyectoInvitaciones.SingleOrDefaultAsync(
            x => x.Id == invitationId && x.ProyectoId == id &&
                 (x.Estado == BlogInvitationStates.Pending || x.Estado == BlogInvitationStates.Accepted),
            cancellationToken);
        if (invitation is null)
        {
            return false;
        }

        invitation.Estado = BlogInvitationStates.Revoked;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteInvitationAsync(long id, int userId, long invitationId, CancellationToken cancellationToken)
    {
        var proyecto = await db.Proyectos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Proyecto no encontrado.");
        await RequireOwnerOrPermissionAsync(proyecto, userId, "proyectos.compartir", cancellationToken);

        return await db.ProyectoInvitaciones
            .Where(x => x.Id == invitationId && x.ProyectoId == id)
            .ExecuteDeleteAsync(cancellationToken) == 1;
    }

    public async Task<(int StatusCode, ProyectoReadDto? Result)> ReadByInvitationAsync(
        string token, string? codigo, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var invitation = await db.ProyectoInvitaciones.SingleOrDefaultAsync(x => x.Token == token, cancellationToken);
        if (invitation is null ||
            invitation.Estado is not (BlogInvitationStates.Pending or BlogInvitationStates.Accepted) ||
            (invitation.ExpiraEn.HasValue && invitation.ExpiraEn <= now))
        {
            return (404, null);
        }

        var proyecto = await ProyectosWithDocumentos().SingleOrDefaultAsync(x => x.Id == invitation.ProyectoId, cancellationToken);
        if (proyecto is null)
        {
            return (404, null);
        }

        if (invitation.MaxUsos.HasValue && invitation.Usos >= invitation.MaxUsos)
        {
            return (404, null);
        }

        // El código se exige siempre que se lea con el token, aunque quien abre tenga sesión.
        if (invitation.CodigoHash is not null &&
            (string.IsNullOrEmpty(codigo) || !BCrypt.Net.BCrypt.Verify(codigo, invitation.CodigoHash)))
        {
            return (403, null);
        }

        // Cuenta la lectura de forma atómica para que dos aperturas simultáneas no superen el máximo.
        var counted = await db.ProyectoInvitaciones
            .Where(x => x.Id == invitation.Id && (x.MaxUsos == null || x.Usos < x.MaxUsos))
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Usos, x => x.Usos + 1), cancellationToken);
        if (counted != 1)
        {
            return (404, null);
        }

        if (invitation.Estado == BlogInvitationStates.Pending)
        {
            invitation.Estado = BlogInvitationStates.Accepted;
            invitation.AceptadaEn = now;
            await db.SaveChangesAsync(cancellationToken);
        }

        // La invitación es una concesión explícita, igual que el enlace: cada documento adjunto solo
        // se incluye si está publicado (y validado si sigue el flujo de revisión).
        var documentos = proyecto.Documentos
            .Where(x => x.Blog.EliminadoEn == null && BlogAccessService.IsPublishedForReaders(BlogMapping.ToAccessInfo(x.Blog)))
            .OrderBy(x => x.AgregadoEn)
            .Select(x => new ProyectoDocumentoPublicoDto(
                x.BlogId, x.Blog.Titulo, x.Blog.Descripcion, x.Blog.Categoria,
                markdownRenderer.Render(x.Blog.ContenidoMd),
                BlogMapping.ResolvePdfUrl(x.Blog.ContenidoPdfMediaId, x.Blog.Media)))
            .ToArray();

        return (200, new ProyectoReadDto(proyecto.Id, proyecto.Nombre, proyecto.Descripcion, proyecto.ActualizadoEn, documentos));
    }

    /// <summary>Lector público del frontend (<c>/proyecto/invitacion/:token</c>), fuera del panel.</summary>
    private string InvitationUrl(string token) =>
        $"{emailOptions.CurrentValue.UrlFrontendRaiz()}/proyecto/invitacion/{Uri.EscapeDataString(token)}";

    private IQueryable<Proyecto> ProyectosWithDocumentos() =>
        db.Proyectos.AsNoTracking()
            .Include(x => x.Documentos).ThenInclude(x => x.Blog).ThenInclude(x => x.Media);

    private async Task<bool> CanViewAsync(Proyecto proyecto, int userId, CancellationToken cancellationToken) =>
        proyecto.CreadoPorId == userId ||
        await permissions.HasAsync(userId, "proyectos.ver-todos", cancellationToken);

    private async Task RequireOwnerOrPermissionAsync(
        Proyecto proyecto, int userId, string permission, CancellationToken cancellationToken)
    {
        if (proyecto.CreadoPorId != userId && !await permissions.HasAsync(userId, permission, cancellationToken))
        {
            throw new ForbiddenException();
        }
    }

    /// <summary>Solo se puede adjuntar un documento que el propio usuario ya pueda ver, para que el
    /// enlace del proyecto no filtre contenido al que no tendría acceso de otra forma.</summary>
    private async Task EnsureCanAttachAsync(long blogId, int userId, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.AsNoTracking()
            .Include(x => x.AreasDestino).Include(x => x.CargosDestino)
            .SingleOrDefaultAsync(x => x.Id == blogId && x.EliminadoEn == null, cancellationToken)
            ?? throw new NotFoundException("El documento indicado no existe.");

        var access = await blogAccess.PuedeVerAsync(
            BlogMapping.ToAccessInfo(blog), userId, null, null, cancellationToken);
        if (!access.Allowed)
        {
            throw new ForbiddenException();
        }
    }

    private string? UnprotectLinkCode(string? protectedCode)
    {
        if (protectedCode is null)
        {
            return null;
        }

        try
        {
            return linkCodeProtector.Unprotect(protectedCode);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private string SharedLinkUrl(string token) =>
        $"{emailOptions.CurrentValue.UrlFrontendRaiz()}/proyecto/compartido/{Uri.EscapeDataString(token)}";

    private static ProyectoDto ToDto(Proyecto proyecto) =>
        new(proyecto.Id, proyecto.Nombre, proyecto.Descripcion, proyecto.CreadoPorId,
            proyecto.CreadoEn, proyecto.ActualizadoEn,
            proyecto.Documentos
                .Where(x => x.Blog.EliminadoEn == null)
                .OrderBy(x => x.AgregadoEn)
                .Select(x => new ProyectoDocumentoDto(
                    x.BlogId, x.Blog.Titulo, x.Blog.Slug, x.Blog.Categoria, x.Blog.Estado, x.AgregadoPorId, x.AgregadoEn))
                .ToArray());
}
