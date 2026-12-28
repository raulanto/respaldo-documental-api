using System.Security.Cryptography;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Infrastructure.Notifications;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Enlaces compartidos e invitaciones: alta, revocación, borrado y lectura por token.</summary>
public sealed partial class BlogService
{
    private readonly IDataProtector linkCodeProtector =
        dataProtection.CreateProtector("ApiRespaldoDocumental.BlogEnlaces.Codigo");

    public async Task<IReadOnlyList<BlogLinkDto>> GetLinksAsync(long blogId, CancellationToken cancellationToken) =>
        (await db.BlogEnlaces.AsNoTracking().Where(x => x.BlogId == blogId)
            .OrderByDescending(x => x.CreadoEn)
            .ToListAsync(cancellationToken))
            .Select(x => new BlogLinkDto(
                x.Id, x.Token, SharedLinkUrl(x.Token), x.CodigoHash is not null, UnprotectLinkCode(x.CodigoCifrado),
                x.ExpiraEn, x.MaxUsos, x.Usos, x.RevocadoEn.HasValue, x.CreadoEn))
            .ToArray();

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
        catch (CryptographicException)
        {
            // Claves de Data Protection rotadas o perdidas: el enlace sigue validando con el hash.
            return null;
        }
    }

    public async Task<BlogLinkCreatedDto> CreateLinkAsync(
        long blogId, int userId, CreateBlogLinkRequest request, CancellationToken cancellationToken)
    {
        var code = request.Codigo;
        var entity = new BlogEnlace
        {
            BlogId = blogId,
            Token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
            CodigoHash = code is null ? null : BCrypt.Net.BCrypt.HashPassword(code),
            CodigoCifrado = code is null ? null : linkCodeProtector.Protect(code),
            ExpiraEn = request.ExpiraEn?.UtcDateTime,
            MaxUsos = request.MaxUsos,
            CreadoPorId = userId,
            CreadoEn = DateTime.UtcNow
        };
        db.BlogEnlaces.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new BlogLinkCreatedDto(
            entity.Id, entity.Token, SharedLinkUrl(entity.Token), code, entity.ExpiraEn, entity.MaxUsos);
    }

    public async Task<bool> RevokeLinkAsync(long blogId, long linkId, CancellationToken cancellationToken)
    {
        var link = await db.BlogEnlaces.SingleOrDefaultAsync(
            x => x.Id == linkId && x.BlogId == blogId && x.RevocadoEn == null, cancellationToken);
        if (link is null)
        {
            return false;
        }

        link.RevocadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteLinkAsync(long blogId, long linkId, CancellationToken cancellationToken) =>
        await db.BlogEnlaces
            .Where(x => x.Id == linkId && x.BlogId == blogId)
            .ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<IReadOnlyList<BlogInvitationDto>> GetInvitationsAsync(long blogId, CancellationToken cancellationToken) =>
        (await db.BlogInvitaciones.AsNoTracking().Where(x => x.BlogId == blogId)
            .OrderByDescending(x => x.CreadoEn)
            .ToListAsync(cancellationToken))
            .Select(x => new BlogInvitationDto(
                x.Id, x.UsuarioId, x.Email, x.Estado, x.Estado == BlogInvitationStates.Revoked,
                InvitationUrl(x.Token), x.CodigoHash is not null, UnprotectLinkCode(x.CodigoCifrado),
                x.MaxUsos, x.Usos, x.ExpiraEn, x.CreadoEn, x.AceptadaEn))
            .ToArray();

    public async Task<BlogInvitationCreatedDto> CreateInvitationAsync(
        long blogId, int inviterId, CreateBlogInvitationRequest request, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.AsNoTracking()
            .Where(x => x.Id == blogId && x.EliminadoEn == null)
            .Select(x => new { x.Titulo })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Blog no encontrado.");

        // Invitación a un usuario del sistema: el correo sale a su cuenta. Por correo: a la dirección indicada.
        string? recipientEmail = request.Email?.Trim();
        string? recipientName = null;
        if (request.UsuarioId is int invitedUserId)
        {
            var invited = await users.GetByIdAsync(invitedUserId, cancellationToken);
            if (invited is null || !invited.Activo)
                throw new BadRequestException("El usuario invitado no existe o está inactivo.");
            if (await db.BlogInvitaciones.AnyAsync(
                    x => x.BlogId == blogId && x.UsuarioId == invitedUserId &&
                         (x.Estado == BlogInvitationStates.Pending || x.Estado == BlogInvitationStates.Accepted),
                    cancellationToken))
                throw new ConflictException("Ese usuario ya tiene una invitación activa para este contenido.");
            recipientEmail = string.IsNullOrWhiteSpace(invited.Correo) ? null : invited.Correo.Trim();
            recipientName = invited.NombreUsuario;
        }

        var code = string.IsNullOrWhiteSpace(request.Codigo) ? null : request.Codigo;
        var entity = new BlogInvitacion
        {
            BlogId = blogId,
            UsuarioId = request.UsuarioId,
            Email = request.Email?.Trim(),
            Token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
            ExpiraEn = request.ExpiraEn?.UtcDateTime,
            CodigoHash = code is null ? null : BCrypt.Net.BCrypt.HashPassword(code),
            CodigoCifrado = code is null ? null : linkCodeProtector.Protect(code),
            MaxUsos = request.MaxUsos,
            InvitadoPorId = inviterId,
            CreadoEn = DateTime.UtcNow
        };
        db.BlogInvitaciones.Add(entity);

        var url = InvitationUrl(entity.Token);
        if (recipientEmail is not null)
        {
            // Se guarda en la bandeja de salida junto con la invitación; EmailOutboxWorker lo envía.
            var inviter = await users.GetByIdAsync(inviterId, cancellationToken);
            var subject = $"Invitación: {blog.Titulo}";
            db.CorreosSalida.Add(new CorreoSalida
            {
                Destinatario = recipientEmail,
                NombreDestinatario = recipientName,
                Asunto = subject.Length > 300 ? subject[..300] : subject,
                // El código viaja en el correo; EmailOutboxWorker vacía CuerpoHtml al enviarlo.
                CuerpoHtml = EmailTemplates.Invitation(
                    blog.Titulo, inviter?.NombreUsuario, url, entity.ExpiraEn, code, entity.MaxUsos),
                CreadoEn = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        return new BlogInvitationCreatedDto(
            entity.Id, entity.Token, url, code, entity.MaxUsos, entity.ExpiraEn, recipientEmail is not null);
    }

    public async Task<bool> RevokeInvitationAsync(long blogId, long invitationId, CancellationToken cancellationToken)
    {
        var invitation = await db.BlogInvitaciones.SingleOrDefaultAsync(
            x => x.Id == invitationId && x.BlogId == blogId &&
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

    public async Task<bool> DeleteInvitationAsync(long blogId, long invitationId, CancellationToken cancellationToken) =>
        await db.BlogInvitaciones
            .Where(x => x.Id == invitationId && x.BlogId == blogId)
            .ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<bool> AcceptInvitationAsync(int userId, string? email, string token, CancellationToken cancellationToken)
    {
        var invitation = await db.BlogInvitaciones.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Token == token, cancellationToken);
        if (invitation is null || invitation.Estado != BlogInvitationStates.Pending ||
            (invitation.ExpiraEn.HasValue && invitation.ExpiraEn <= DateTime.UtcNow))
        {
            return false;
        }

        if ((invitation.UsuarioId.HasValue && invitation.UsuarioId != userId) ||
            (invitation.Email is not null &&
             !string.Equals(invitation.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var updated = await db.BlogInvitaciones
            .Where(x => x.Id == invitation.Id &&
                        x.Estado == BlogInvitationStates.Pending &&
                        (x.ExpiraEn == null || x.ExpiraEn > now) &&
                        (x.UsuarioId == null || x.UsuarioId == userId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.UsuarioId, userId)
                .SetProperty(x => x.Estado, BlogInvitationStates.Accepted)
                .SetProperty(x => x.AceptadaEn, now), cancellationToken);
        return updated == 1;
    }

    public async Task<(int StatusCode, BlogReadDto? Blog)> ReadByInvitationAsync(
        string token, string? code, int? userId, string? ip, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var invitation = await db.BlogInvitaciones.SingleOrDefaultAsync(x => x.Token == token, cancellationToken);
        if (invitation is null ||
            invitation.Estado is not (BlogInvitationStates.Pending or BlogInvitationStates.Accepted) ||
            (invitation.ExpiraEn.HasValue && invitation.ExpiraEn <= now))
        {
            return (404, null);
        }

        var blog = await BlogsWithDetails().SingleOrDefaultAsync(
            x => x.Id == invitation.BlogId && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return (404, null);
        }

        // La invitación es una concesión explícita: vale aunque sea PRIVADO o tenga destinos,
        // pero solo para contenido publicado (y validado si sigue el flujo de revisión).
        if (!BlogAccessService.IsPublishedForReaders(BlogMapping.ToAccessInfo(blog)))
        {
            await LogAccessAsync(blog.Id, userId, null, "INVITACION", false, ip, cancellationToken);
            return (409, null);
        }

        if (invitation.MaxUsos.HasValue && invitation.Usos >= invitation.MaxUsos)
        {
            await LogAccessAsync(blog.Id, userId, null, "INVITACION", false, ip, cancellationToken);
            return (410, null);
        }

        // El código se exige siempre que se lea con el token, aunque quien abre tenga sesión.
        if (invitation.CodigoHash is not null &&
            (string.IsNullOrEmpty(code) || !BCrypt.Net.BCrypt.Verify(code, invitation.CodigoHash)))
        {
            await LogAccessAsync(blog.Id, userId, null, "CODIGO", false, ip, cancellationToken);
            return (403, null);
        }

        // Cuenta la lectura de forma atómica para que dos aperturas simultáneas no superen el máximo.
        var counted = await db.BlogInvitaciones
            .Where(x => x.Id == invitation.Id && (x.MaxUsos == null || x.Usos < x.MaxUsos))
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Usos, x => x.Usos + 1), cancellationToken);
        if (counted != 1)
        {
            await LogAccessAsync(blog.Id, userId, null, "INVITACION", false, ip, cancellationToken);
            return (410, null);
        }

        if (invitation.Estado == BlogInvitationStates.Pending)
        {
            invitation.Estado = BlogInvitationStates.Accepted;
            invitation.AceptadaEn = now;
            // Si quien la abre tiene sesión y es el destinatario del correo, se le asocia para que también
            // la vea desde su panel. Solo si no tiene ya otra invitación activa (índice único por usuario).
            if (userId is int viewerId && invitation.UsuarioId is null && invitation.Email is not null)
            {
                var viewer = await users.GetByIdAsync(viewerId, cancellationToken);
                if (viewer is not null &&
                    string.Equals(viewer.Correo?.Trim(), invitation.Email, StringComparison.OrdinalIgnoreCase) &&
                    !await db.BlogInvitaciones.AnyAsync(
                        x => x.BlogId == blog.Id && x.UsuarioId == viewerId && x.Id != invitation.Id &&
                             (x.Estado == BlogInvitationStates.Pending || x.Estado == BlogInvitationStates.Accepted),
                        cancellationToken))
                {
                    invitation.UsuarioId = viewerId;
                }
            }
        }

        await LogAccessAsync(blog.Id, userId, null, "INVITACION", true, ip, cancellationToken);
        return (200, await CreateReadDtoAsync(blog, cancellationToken));
    }

    public async Task<(int StatusCode, BlogReadDto? Blog)> ReadByTokenAsync(
        string token, string? code, int? userId, string? ip, CancellationToken cancellationToken)
    {
        var link = await db.BlogEnlaces.AsNoTracking().SingleOrDefaultAsync(x => x.Token == token, cancellationToken);
        if (link is null)
        {
            return (404, null);
        }

        var blog = await BlogsWithDetails().SingleOrDefaultAsync(
            x => x.Id == link.BlogId && x.EliminadoEn == null, cancellationToken);
        if (blog is null || link.RevocadoEn.HasValue ||
            (link.ExpiraEn.HasValue && link.ExpiraEn <= DateTime.UtcNow) ||
            (link.MaxUsos.HasValue && link.Usos >= link.MaxUsos))
        {
            await LogAccessAsync(link.BlogId, userId, link.Id, "ENLACE", false, ip, cancellationToken);
            return (404, null);
        }

        var access = await accessService.PuedeVerAsync(
            BlogMapping.ToAccessInfo(blog), userId, token, code, cancellationToken);
        await LogAccessAsync(blog.Id, userId, link.Id, access.Method, access.Allowed, ip, cancellationToken);
        if (access.Allowed)
        {
            return (200, await CreateReadDtoAsync(blog, cancellationToken));
        }

        return access.Method == "CODIGO"
            ? (403, (BlogReadDto?)null)
            : (404, (BlogReadDto?)null);
    }

    private string FrontendUrl(string path) =>
        $"{emailOptions.CurrentValue.UrlFrontendRaiz()}/{path}";

    /// <summary>Lector público del frontend (<c>/blog/compartido/:token</c>), fuera del panel.</summary>
    private string SharedLinkUrl(string token) => FrontendUrl($"blog/compartido/{Uri.EscapeDataString(token)}");

    /// <summary>Lector público del frontend (<c>/blog/invitacion/:token</c>), fuera del panel.</summary>
    private string InvitationUrl(string token) => FrontendUrl($"blog/invitacion/{Uri.EscapeDataString(token)}");
}
