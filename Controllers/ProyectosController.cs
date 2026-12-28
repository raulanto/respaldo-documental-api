using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Application.Proyectos;
using ApiRespaldoDocumental.Common;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/proyectos")]
public sealed class ProyectosController(
    IProyectoService proyectos,
    IBlogPermissionService permissions,
    IValidator<CreateProyectoRequest> createValidator,
    IValidator<UpdateProyectoRequest> updateValidator,
    IValidator<AddProyectoDocumentRequest> addDocumentValidator,
    IValidator<CreateProyectoLinkRequest> linkValidator,
    IValidator<CreateProyectoInvitationRequest> invitationValidator) : ControllerBase
{
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreateProyectoRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!await permissions.HasAsync(userId, "proyectos.crear", cancellationToken))
        {
            throw new ForbiddenException();
        }
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var proyecto = await proyectos.CreateAsync(userId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = proyecto.Id }, ApiResponse<ProyectoDto>.Success(proyecto));
    }

    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ProyectoQuery query, CancellationToken cancellationToken)
    {
        var result = await proyectos.ListAsync(query, RequireUserId(), cancellationToken);
        return Ok(ApiResponse<ProyectoListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    [HttpGet("{id:long}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        var proyecto = await proyectos.GetByIdAsync(id, RequireUserId(), cancellationToken);
        return proyecto is null
            ? NotFound(ApiResponse<object>.Failure("Proyecto no encontrado."))
            : Ok(ApiResponse<ProyectoDto>.Success(proyecto));
    }

    [HttpPut("{id:long}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateProyectoRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var updated = await proyectos.UpdateAsync(id, RequireUserId(), request, cancellationToken);
        return updated ? NoContent() : NotFound(ApiResponse<object>.Failure("Proyecto no encontrado."));
    }

    [HttpDelete("{id:long}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var deleted = await proyectos.DeleteAsync(id, RequireUserId(), cancellationToken);
        return deleted ? NoContent() : NotFound(ApiResponse<object>.Failure("Proyecto no encontrado."));
    }

    [HttpPost("{id:long}/documentos")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddDocument(
        long id, [FromBody] AddProyectoDocumentRequest request, CancellationToken cancellationToken)
    {
        var validation = await addDocumentValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var proyecto = await proyectos.AddDocumentAsync(id, RequireUserId(), request.BlogId, cancellationToken);
        return proyecto is null
            ? NotFound(ApiResponse<object>.Failure("Proyecto no encontrado."))
            : Ok(ApiResponse<ProyectoDto>.Success(proyecto, "Documento agregado al proyecto."));
    }

    [HttpDelete("{id:long}/documentos/{blogId:long}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveDocument(long id, long blogId, CancellationToken cancellationToken)
    {
        var removed = await proyectos.RemoveDocumentAsync(id, RequireUserId(), blogId, cancellationToken);
        return removed
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("El proyecto no tiene ese documento."));
    }

    [HttpGet("{id:long}/enlaces")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ProyectoLinkDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLinks(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<ProyectoLinkDto>>.Success(
            await proyectos.GetLinksAsync(id, RequireUserId(), cancellationToken)));

    [HttpPost("{id:long}/enlaces")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoLinkCreatedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateLink(
        long id, [FromBody] CreateProyectoLinkRequest request, CancellationToken cancellationToken)
    {
        var validation = await linkValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var link = await proyectos.CreateLinkAsync(id, RequireUserId(), request, cancellationToken);
        return Ok(ApiResponse<ProyectoLinkCreatedDto>.Success(link, "Enlace creado."));
    }

    [HttpDelete("{id:long}/enlaces/{linkId:long}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeLink(long id, long linkId, CancellationToken cancellationToken) =>
        await proyectos.RevokeLinkAsync(id, RequireUserId(), linkId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Enlace no encontrado."));

    [HttpDelete("{id:long}/enlaces/{linkId:long}/permanente")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteLink(long id, long linkId, CancellationToken cancellationToken) =>
        await proyectos.DeleteLinkAsync(id, RequireUserId(), linkId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Enlace no encontrado."));

    [HttpGet("{id:long}/invitaciones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ProyectoInvitationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvitations(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<ProyectoInvitationDto>>.Success(
            await proyectos.GetInvitationsAsync(id, RequireUserId(), cancellationToken)));

    [HttpPost("{id:long}/invitaciones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProyectoInvitationCreatedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateInvitation(
        long id, [FromBody] CreateProyectoInvitationRequest request, CancellationToken cancellationToken)
    {
        var validation = await invitationValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var invitation = await proyectos.CreateInvitationAsync(id, RequireUserId(), request, cancellationToken);
        return Ok(ApiResponse<ProyectoInvitationCreatedDto>.Success(invitation,
            invitation.CorreoEnviado ? "Invitación creada; se envió el enlace por correo." : "Invitación creada."));
    }

    [HttpDelete("{id:long}/invitaciones/{invitationId:long}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeInvitation(long id, long invitationId, CancellationToken cancellationToken) =>
        await proyectos.RevokeInvitationAsync(id, RequireUserId(), invitationId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Invitación no encontrada."));

    /// <summary>Elimina la invitación definitivamente (su enlace deja de funcionar y sale del listado).</summary>
    [HttpDelete("{id:long}/invitaciones/{invitationId:long}/permanente")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteInvitation(long id, long invitationId, CancellationToken cancellationToken) =>
        await proyectos.DeleteInvitationAsync(id, RequireUserId(), invitationId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Invitación no encontrada."));

    /// <summary>Lee un proyecto con el token de una invitación, sin sesión (lector público del frontend).</summary>
    [HttpGet("invitacion/{token}")]
    [AllowAnonymous]
    [EnableRateLimiting("BlogSharedRead")]
    [ProducesResponseType(typeof(ApiResponse<ProyectoReadDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReadInvitation(string token, [FromQuery] string? codigo, CancellationToken cancellationToken)
    {
        var (statusCode, result) = await proyectos.ReadByInvitationAsync(token, codigo, cancellationToken);
        return statusCode switch
        {
            200 => Ok(ApiResponse<ProyectoReadDto>.Success(result)),
            403 => StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Failure("Código de acceso incorrecto.")),
            _ => NotFound(ApiResponse<object>.Failure("Invitación no válida, revocada o expirada."))
        };
    }

    /// <summary>Lectura pública con el token del enlace: ver el proyecto y sus documentos sin sesión.</summary>
    [HttpGet("compartido/{token}")]
    [AllowAnonymous]
    [EnableRateLimiting("BlogSharedRead")]
    [ProducesResponseType(typeof(ApiResponse<ProyectoReadDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReadShared(string token, [FromQuery] string? codigo, CancellationToken cancellationToken)
    {
        var (statusCode, result) = await proyectos.ReadByTokenAsync(token, codigo, cancellationToken);
        return statusCode switch
        {
            200 => Ok(ApiResponse<ProyectoReadDto>.Success(result)),
            403 => StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Failure("Código de acceso incorrecto.")),
            _ => NotFound(ApiResponse<object>.Failure("Proyecto no encontrado."))
        };
    }

    private int RequireUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                    User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(value, out var userId)
            ? userId
            : throw new UnauthorizedException("Token inválido o sin identificador de usuario.");
    }
}
