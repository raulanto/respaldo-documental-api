using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Common;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/etiquetas")]
[Authorize]
public sealed class EtiquetasController(
    IBlogService blogs,
    IBlogPermissionService permissions,
    IValidator<CreateEtiquetaRequest> validator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = UserId();
        return Ok(ApiResponse<IReadOnlyList<EtiquetaDto>>.Success(await blogs.GetTagsAsync(cancellationToken)));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateEtiquetaRequest request, CancellationToken cancellationToken)
    {
        var userId = UserId();
        if (!await permissions.HasAsync(userId, "blogs.crear", cancellationToken))
        {
            throw new ForbiddenException();
        }
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(result.Errors.Select(x => x.ErrorMessage)));
        }
        var tag = await blogs.CreateTagAsync(request.Nombre, cancellationToken);
        return Ok(ApiResponse<EtiquetaDto>.Success(tag));
    }

    private int UserId()
    {
        var value = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        return int.TryParse(value, out var id) ? id : throw new UnauthorizedException("Token inválido.");
    }
}
