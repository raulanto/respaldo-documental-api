using System.Security.Claims;
using ApiRespaldoDocumental.Common;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

public abstract class ManagementControllerBase : ControllerBase
{
    protected int ActorId
    {
        get
        {
            var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
            return int.TryParse(value, out var id)
                ? id
                : throw new UnauthorizedException("Token inválido o mal formado.");
        }
    }
}
