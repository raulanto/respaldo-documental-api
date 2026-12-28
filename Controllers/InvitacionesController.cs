using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/invitaciones")]
[Authorize]
public sealed class InvitacionesController(IBlogService blogs) : ControllerBase
{
    [HttpPost("{token}/aceptar")]
    public async Task<IActionResult> Accept(string token, CancellationToken cancellationToken)
    {
        var value = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(value, out var userId))
        {
            throw new UnauthorizedException("Token inválido o sin identificador de usuario.");
        }

        var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ??
                    User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Email)?.Value;
        return await blogs.AcceptInvitationAsync(userId, email, token, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Invitación aceptada."))
            : NotFound(ApiResponse<object>.Failure("Invitación no encontrada, no válida o no corresponde a tu usuario."));
    }
}