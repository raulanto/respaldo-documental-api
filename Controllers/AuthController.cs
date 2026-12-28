using System.Security.Claims;
using ApiRespaldoDocumental.Common;
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Iniciar sesión en el sistema usando nombre de usuario o correo.
    /// </summary>
    [HttpPost("login")]
    [EnableRateLimiting(ApiPolicies.AuthPublic)]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString());
        return Ok(ApiResponse<AuthResponse>.Success(result, "Autenticación exitosa"));
    }

    /// <summary>
    /// Solicitar una cuenta. Queda inactiva, sin tokens, hasta que un administrador la active.
    /// </summary>
    [HttpPost("register")]
    [EnableRateLimiting(ApiPolicies.AuthPublic)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        await _authService.RegisterAsync(request);
        return Ok(ApiResponse<object>.Success(null, "Cuenta creada. Un administrador debe activarla antes de que puedas iniciar sesión."));
    }

    /// <summary>
    /// Cambiar la contraseña de un usuario con permiso de administración de usuarios.
    /// </summary>
    [HttpPut("cambiar-password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CambiarPassword(
        [FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(userIdString, out var actorId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var changed = await _authService.ChangePasswordAsync(actorId, request, cancellationToken);
        return changed
            ? Ok(ApiResponse<object>.Success(null, "Contraseña actualizada exitosamente"))
            : NotFound(ApiResponse<object>.Failure("No se pudo actualizar la contraseña."));
    }

    /// <summary>
    /// Actualizar la contraseña del usuario autenticado comprobando su contraseña actual.
    /// Cierra sus demás sesiones y devuelve tokens nuevos que reemplazan a los de la sesión actual.
    /// </summary>
    [HttpPut("actualizar-password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActualizarPassword([FromBody] UpdatePasswordRequest request)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        try
        {
            var result = await _authService.UpdatePasswordAsync(userId, request);
            return Ok(ApiResponse<AuthResponse>.Success(result, "La contraseña se cambio correctamente"));
        }
        catch (UnauthorizedException ex)
        {
            return Unauthorized(ApiResponse<object>.Failure(ex.Message));
        }
    }

    /// <summary>
    /// Cambiar el nombre de usuario del usuario autenticado. Debe ser único; se usa para iniciar sesión.
    /// El token actual conserva el nombre anterior en <c>unique_name</c> hasta el siguiente refresh.
    /// </summary>
    [HttpPut("nombre-usuario")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UsuarioProfile>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActualizarNombreUsuario(
        [FromBody] UpdateUsernameRequest request, CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var profile = await _authService.UpdateUsernameAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<UsuarioProfile>.Success(profile, "Nombre de usuario actualizado."));
    }

    /// <summary>
    /// Subir (o reemplazar) la foto de perfil del usuario autenticado. PNG/JPG/WEBP/GIF, hasta 5 MB.
    /// </summary>
    [HttpPut("foto-perfil")]
    [Authorize]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<UsuarioProfile>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateProfilePhoto(IFormFile file, CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var profile = await _authService.UpdateProfilePhotoAsync(userId, file, cancellationToken);
        return Ok(ApiResponse<UsuarioProfile>.Success(profile, "Foto de perfil actualizada."));
    }

    /// <summary>
    /// Quitar la foto de perfil del usuario autenticado.
    /// </summary>
    [HttpDelete("foto-perfil")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UsuarioProfile>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteProfilePhoto(CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var profile = await _authService.DeleteProfilePhotoAsync(userId, cancellationToken);
        return Ok(ApiResponse<UsuarioProfile>.Success(profile, "Foto de perfil eliminada."));
    }

    /// <summary>
    /// Obtener los datos del perfil del usuario autenticado.
    /// </summary>
    [HttpGet("perfil")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UsuarioProfile>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProfile()
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var profile = await _authService.GetProfileAsync(userId);
        return Ok(ApiResponse<UsuarioProfile>.Success(profile, "Perfil recuperado."));
    }

    /// <summary>
    /// Refrescar el access token usando un refresh token válido. Implementa rotación de tokens.
    /// </summary>
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var result = await _authService.RefreshTokenAsync(request);
        return Ok(ApiResponse<AuthResponse>.Success(result, "Token refrescado exitosamente"));
    }

    /// <summary>
    /// Cerrar sesión e invalidar el refresh token.
    /// </summary>
    [HttpPost("logout")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
    {
        await _authService.LogoutAsync(request);
        return Ok(ApiResponse<object>.Success(null, "Cierre de sesión exitoso."));
    }

    /// <summary>
    /// Listar usuarios (solo Id y Nombre)
    /// </summary>
    [HttpGet("usuarios")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<UsuarioBasic>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsuarios(CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(userIdString, out var actorId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var usuarios = await _authService.GetUsuariosAsync(actorId, cancellationToken);
        return Ok(ApiResponse<IEnumerable<UsuarioBasic>>.Success(usuarios, "Usuarios listados exitosamente"));
    }

    /// <summary>
    /// Actualizar el área y cargo de un usuario con permiso de administración de usuarios.
    /// </summary>
    [HttpPatch("usuarios/{id:int}/area-cargo")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UsuarioProfile>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUserOrganization(
        int id, [FromBody] UpdateUsuarioOrganizationRequest request, CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(userIdString, out var actorId))
            return Unauthorized(ApiResponse<object>.Failure("Token inválido o mal formado."));

        var profile = await _authService.UpdateUserOrganizationAsync(actorId, id, request, cancellationToken);
        return Ok(ApiResponse<UsuarioProfile>.Success(profile, "Área y cargo actualizados."));
    }
}
