// Core/Interfaces/IAuthService.cs
using System.ComponentModel.DataAnnotations;
using ApiRespaldoDocumental.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace ApiRespaldoDocumental.Core.Interfaces;

public record LoginRequest(string UsernameOrEmail, string Password);
public record RegisterRequest(string NombreUsuario, string Correo, string Password);
public record RefreshTokenRequest(string RefreshToken);
public record LogoutRequest(string RefreshToken);
public record AuthResponse(string Token, string RefreshToken, UsuarioProfile Profile);
public record UsuarioProfile(
    int Id,
    string NombreUsuario,
    string Correo,
    IEnumerable<string> Roles,
    IEnumerable<string> Permisos,
    int? AreaId,
    string? Area,
    int? CargoId,
    string? Cargo,
    string? FotoPerfilUrl = null);

/// <summary>Payload para asignar el área y el cargo de un usuario.</summary>
public sealed record UpdateUsuarioOrganizationRequest(
    int? AreaId,
    int? CargoId);
public record ChangePasswordRequest(string UserId, string NewPassword);
public record UpdatePasswordRequest(string CurrentPassword, string NewPassword);
/// <summary>Nuevo nombre de usuario del propio usuario autenticado.</summary>
public record UpdateUsernameRequest(string NombreUsuario);

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, string? ip);
    /// <summary>Crea una cuenta inactiva: no puede iniciar sesión hasta que un administrador la active.</summary>
    Task RegisterAsync(RegisterRequest request);
    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request);
    Task LogoutAsync(LogoutRequest request);
    /// <summary>
    /// Cambia la contraseña de cualquier usuario y cierra sus sesiones. Requiere <c>usuarios.editar</c> en quien lo solicita.
    /// </summary>
    Task<bool> ChangePasswordAsync(int actorId, ChangePasswordRequest request, CancellationToken cancellationToken);
    /// <summary>
    /// Cambia la contraseña propia, cierra todas las sesiones del usuario y devuelve tokens nuevos para la actual.
    /// </summary>
    Task<AuthResponse> UpdatePasswordAsync(int userId, UpdatePasswordRequest request);
    /// <summary>Cambia el nombre de usuario del propio usuario (único, 3 a 50 caracteres). Devuelve el perfil actualizado.</summary>
    Task<UsuarioProfile> UpdateUsernameAsync(int userId, UpdateUsernameRequest request, CancellationToken cancellationToken);
    Task<UsuarioProfile> GetProfileAsync(int userId);
    Task<UsuarioProfile> UpdateUserOrganizationAsync(
        int actorId, int targetUserId, UpdateUsuarioOrganizationRequest request, CancellationToken cancellationToken);
    Task<IEnumerable<UsuarioBasic>> GetUsuariosAsync(int actorId, CancellationToken cancellationToken);
    /// <summary>Sube (o reemplaza) la foto de perfil del propio usuario. PNG/JPG/WEBP/GIF, hasta 5 MB.</summary>
    Task<UsuarioProfile> UpdateProfilePhotoAsync(int userId, IFormFile file, CancellationToken cancellationToken);
    /// <summary>Quita la foto de perfil del propio usuario, si tiene una.</summary>
    Task<UsuarioProfile> DeleteProfilePhotoAsync(int userId, CancellationToken cancellationToken);
}

public record UsuarioBasic(
    int Id,
    string NombreUsuario,
    int? AreaId,
    string? Area,
    int? CargoId,
    string? Cargo,
    string? FotoPerfilUrl = null);
