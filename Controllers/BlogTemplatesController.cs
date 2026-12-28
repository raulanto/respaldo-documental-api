using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Common;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/blogs/plantillas")]
public sealed class BlogTemplatesController(
    IBlogTemplateService templates,
    IBlogPermissionService permissions,
    IValidator<BlogTemplateRequest> validator) : ControllerBase
{
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        return Ok(ApiResponse<IReadOnlyList<BlogTemplateDto>>.Success(await templates.GetAllAsync(cancellationToken)));
    }

    /// <summary>Público: solo contiene estilos y lo usa el lector de enlaces/invitaciones sin sesión.</summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(string id, CancellationToken cancellationToken)
    {
        var template = await templates.GetByIdAsync(id, cancellationToken);
        return template is null
            ? NotFound(ApiResponse<object>.Failure("Plantilla no encontrada."))
            : Ok(ApiResponse<BlogTemplateDto>.Success(template));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create([FromBody] BlogTemplateRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(cancellationToken);
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var template = await templates.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = template.Id }, ApiResponse<BlogTemplateDto>.Success(template));
    }

    [HttpPut("{id}")]
    [Authorize]
    public async Task<IActionResult> Update(string id, [FromBody] BlogTemplateRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(cancellationToken);
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var template = await templates.UpdateAsync(id, request, cancellationToken);
        return template is null
            ? NotFound(ApiResponse<object>.Failure("Plantilla no encontrada."))
            : Ok(ApiResponse<BlogTemplateDto>.Success(template, "Plantilla actualizada."));
    }

    [HttpDelete("{id}")]
    [Authorize]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(cancellationToken);
        return await templates.DeleteAsync(id, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Plantilla eliminada."))
            : NotFound(ApiResponse<object>.Failure("Plantilla no encontrada."));
    }

    private async Task RequirePermissionAsync(CancellationToken cancellationToken)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var userId = int.TryParse(value, out var id) ? id : throw new UnauthorizedException("Token inválido o sin identificador de usuario.");
        if (!await permissions.HasAsync(userId, "blogs.editar", cancellationToken))
        {
            throw new ForbiddenException();
        }
    }
}
