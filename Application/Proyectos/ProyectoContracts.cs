namespace ApiRespaldoDocumental.Application.Proyectos;

/// <summary>Un blog/documento (de cualquier categoría) adjunto a un proyecto.</summary>
public sealed record ProyectoDocumentoDto(
    long BlogId,
    string Titulo,
    string Slug,
    string Categoria,
    string Estado,
    int AgregadoPorId,
    DateTime AgregadoEn);

public sealed record ProyectoDto(
    long Id,
    string Nombre,
    string? Descripcion,
    int CreadoPorId,
    DateTime CreadoEn,
    DateTime ActualizadoEn,
    IReadOnlyList<ProyectoDocumentoDto> Documentos);

public sealed record ProyectoSummaryDto(
    long Id,
    string Nombre,
    string? Descripcion,
    int CreadoPorId,
    int TotalDocumentos,
    DateTime CreadoEn,
    DateTime ActualizadoEn);

public sealed record ProyectoListDto(
    IReadOnlyList<ProyectoSummaryDto> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record ProyectoQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null);

public sealed record CreateProyectoRequest(
    string Nombre,
    string? Descripcion,
    IReadOnlyList<long>? BlogIds = null);

public sealed record UpdateProyectoRequest(
    string Nombre,
    string? Descripcion);

public sealed record AddProyectoDocumentRequest(long BlogId);

/// <summary><c>Codigo</c>: como en <c>BlogLinkDto</c>; solo para quien administra el enlace.</summary>
public sealed record ProyectoLinkDto(
    long Id, string Token, string Url, bool RequiereCodigo, string? Codigo,
    DateTime? ExpiraEn, int? MaxUsos, int Usos, bool Revocado, DateTime CreadoEn);

public sealed record ProyectoLinkCreatedDto(
    long Id, string Token, string Url, string? Codigo, DateTime? ExpiraEn, int? MaxUsos);

public sealed record CreateProyectoLinkRequest(
    string? Codigo = null,
    DateTimeOffset? ExpiraEn = null,
    int? MaxUsos = null);

/// <summary><c>Codigo</c>: como en <c>ProyectoLinkDto</c>; solo para quien administra la invitación.</summary>
public sealed record ProyectoInvitationDto(
    long Id, int? UsuarioId, string? Email, string Estado, bool Revocada, string Url,
    bool RequiereCodigo, string? Codigo, int? MaxUsos, int Usos,
    DateTime? ExpiraEn, DateTime CreadoEn, DateTime? AceptadaEn);

/// <summary><c>CorreoEnviado</c>: se dejó un correo en la bandeja de salida para el invitado (incluye el código).</summary>
public sealed record ProyectoInvitationCreatedDto(
    long Id, string Token, string Url, string? Codigo, int? MaxUsos, DateTime? ExpiraEn, bool CorreoEnviado);

/// <summary>
/// <c>Codigo</c>: obligatorio si la invitación es por <c>Email</c>; se envía en el correo y se pide al abrirla.
/// <c>MaxUsos</c>: máximo de lecturas con el token (null = ilimitadas).
/// </summary>
public sealed record CreateProyectoInvitationRequest(
    int? UsuarioId, string? Email, DateTimeOffset? ExpiraEn, string? Codigo = null, int? MaxUsos = null);

/// <summary>
/// Lectura pública (enlace, sin sesión): solo los documentos publicados (y validados si aplica),
/// con su contenido ya listo para mostrarse (igual que un <c>BlogReadDto</c>, sin control de cambios).
/// </summary>
public sealed record ProyectoDocumentoPublicoDto(
    long BlogId, string Titulo, string? Descripcion, string Categoria,
    string ContenidoHtml, string? ContenidoPdfUrl);

public sealed record ProyectoReadDto(
    long Id,
    string Nombre,
    string? Descripcion,
    DateTime ActualizadoEn,
    IReadOnlyList<ProyectoDocumentoPublicoDto> Documentos);

public interface IProyectoService
{
    Task<ProyectoDto> CreateAsync(int userId, CreateProyectoRequest request, CancellationToken cancellationToken);
    Task<ProyectoDto?> GetByIdAsync(long id, int userId, CancellationToken cancellationToken);
    Task<ProyectoListDto> ListAsync(ProyectoQuery query, int userId, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(long id, int userId, UpdateProyectoRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(long id, int userId, CancellationToken cancellationToken);
    Task<ProyectoDto?> AddDocumentAsync(long id, int userId, long blogId, CancellationToken cancellationToken);
    Task<bool> RemoveDocumentAsync(long id, int userId, long blogId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProyectoLinkDto>> GetLinksAsync(long id, int userId, CancellationToken cancellationToken);
    Task<ProyectoLinkCreatedDto> CreateLinkAsync(
        long id, int userId, CreateProyectoLinkRequest request, CancellationToken cancellationToken);
    Task<bool> RevokeLinkAsync(long id, int userId, long linkId, CancellationToken cancellationToken);
    /// <summary>Borra el enlace definitivamente (vs. <see cref="RevokeLinkAsync"/>, que solo lo desactiva).</summary>
    Task<bool> DeleteLinkAsync(long id, int userId, long linkId, CancellationToken cancellationToken);
    /// <summary>Lectura pública con el token del enlace: 200, 403 (código incorrecto) o 404 (inválido/vencido/agotado).</summary>
    Task<(int StatusCode, ProyectoReadDto? Result)> ReadByTokenAsync(
        string token, string? codigo, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProyectoInvitationDto>> GetInvitationsAsync(long id, int userId, CancellationToken cancellationToken);
    Task<ProyectoInvitationCreatedDto> CreateInvitationAsync(
        long id, int userId, CreateProyectoInvitationRequest request, CancellationToken cancellationToken);
    Task<bool> RevokeInvitationAsync(long id, int userId, long invitationId, CancellationToken cancellationToken);
    /// <summary>Borra la invitación definitivamente (vs. <see cref="RevokeInvitationAsync"/>, que solo la desactiva).</summary>
    Task<bool> DeleteInvitationAsync(long id, int userId, long invitationId, CancellationToken cancellationToken);
    /// <summary>Lectura pública con el token de invitación: 200 (y la marca aceptada), 403 (código incorrecto)
    /// o 404 (inválida/revocada/vencida/agotada).</summary>
    Task<(int StatusCode, ProyectoReadDto? Result)> ReadByInvitationAsync(
        string token, string? codigo, CancellationToken cancellationToken);
}
