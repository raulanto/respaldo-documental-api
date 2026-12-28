// Core/Services/AuthService.cs
using System.Security.Cryptography;
using System.Text;
using ApiRespaldoDocumental.Common;
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Infrastructure.Notifications;
namespace ApiRespaldoDocumental.Core.Services;

public class AuthService : IAuthService
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IConfiguration _configuration;
    private readonly IAdministrationRepository _administrationRepository;
    private readonly AccountEmailService _accountEmails;
    private readonly IUserAvatarStorage _avatarStorage;

    private const long MaxAvatarBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> AllowedAvatarTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif"
    };

    public AuthService(
        IUsuarioRepository usuarioRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IConfiguration configuration,
        IAdministrationRepository administrationRepository,
        AccountEmailService accountEmails,
        IUserAvatarStorage avatarStorage)
    {
        _usuarioRepository = usuarioRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _configuration = configuration;
        _administrationRepository = administrationRepository;
        _accountEmails = accountEmails;
        _avatarStorage = avatarStorage;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var usuario = await _usuarioRepository.GetByTokenAsync(request.UsernameOrEmail);

        if (usuario == null || !usuario.Activo)
            throw new UnauthorizedException("Credenciales incorrectas o usuario inactivo.");

        if (!BCrypt.Net.BCrypt.Verify(request.Password, usuario.PasswordHash))
            throw new UnauthorizedException("Credenciales incorrectas.");

        var permisos = await _usuarioRepository.GetUserPermissionsAsync(usuario.Id);
        var roles = await _usuarioRepository.GetUserRolesAsync(usuario.Id);
        var accessToken = JwtExtensions.GenerateToken(usuario, roles, _configuration);
        var refreshToken = await CreateAndStoreRefreshTokenAsync(usuario.Id);
        var profile = ToProfile(usuario, roles, permisos);

        return new AuthResponse(accessToken, refreshToken, profile);
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var existingUser = await _usuarioRepository.GetByUsernameAsync(request.NombreUsuario);
        if (existingUser != null)
            throw new ConflictException("El nombre de usuario ya está en uso.");

        var existingEmail = await _usuarioRepository.GetByEmailAsync(request.Correo);
        if (existingEmail != null)
            throw new ConflictException("El correo ya está en uso.");

        var nuevoUsuario = new Usuario
        {
            NombreUsuario = request.NombreUsuario,
            Correo = request.Correo,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };

        nuevoUsuario.Id = await _usuarioRepository.CreateAsync(nuevoUsuario);

        // By default, new users have no permissions until an admin assigns a role
        var permisos = new List<string>();
        var roles = new List<string>();
        var accessToken = JwtExtensions.GenerateToken(nuevoUsuario, roles, _configuration);
        var refreshToken = await CreateAndStoreRefreshTokenAsync(nuevoUsuario.Id);
        var profile = ToProfile(nuevoUsuario, roles, permisos);

        return new AuthResponse(accessToken, refreshToken, profile);
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request)
    {
        var storedToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken);

        if (storedToken == null || storedToken.Revocado || storedToken.Expiracion <= DateTime.UtcNow)
            throw new UnauthorizedException("Refresh token inválido o expirado.");

        var usuario = await _usuarioRepository.GetByIdAsync(storedToken.UsuarioId);
        if (usuario == null || !usuario.Activo)
            throw new UnauthorizedException("Usuario inactivo o no encontrado.");

        // Rotación: invalidar el token actual y emitir uno nuevo
        await _refreshTokenRepository.RevokeAsync(request.RefreshToken);

        var permisos = await _usuarioRepository.GetUserPermissionsAsync(usuario.Id);
        var roles = await _usuarioRepository.GetUserRolesAsync(usuario.Id);
        var newAccessToken = JwtExtensions.GenerateToken(usuario, roles, _configuration);
        var newRefreshToken = await CreateAndStoreRefreshTokenAsync(usuario.Id);
        var profile = ToProfile(usuario, roles, permisos);

        return new AuthResponse(newAccessToken, newRefreshToken, profile);
    }

    public async Task LogoutAsync(LogoutRequest request)
    {
        var storedToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken);
        if (storedToken != null && !storedToken.Revocado)
            await _refreshTokenRepository.RevokeAsync(request.RefreshToken);
    }

    public async Task<bool> ChangePasswordAsync(
        int actorId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        if (!await _administrationRepository.HasPermissionAsync(actorId, "usuarios.editar", cancellationToken))
            throw new ForbiddenException();

        if (!int.TryParse(request.UserId, out int parsedUserId))
            throw new BadRequestException("UserId inválido.");

        var usuario = await _usuarioRepository.GetByIdAsync(parsedUserId, cancellationToken);
        if (usuario == null)
            throw new NotFoundException("Usuario no encontrado.");

        usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        if (!await _usuarioRepository.UpdateAsync(usuario, cancellationToken))
            return false;
        await _refreshTokenRepository.RevokeAllByUserAsync(usuario.Id);
        await _accountEmails.QueuePasswordChangedAsync(usuario, request.NewPassword, cancellationToken);
        return true;
    }

    public async Task<AuthResponse> UpdatePasswordAsync(int userId, UpdatePasswordRequest request)
    {
        var usuario = await _usuarioRepository.GetByIdAsync(userId);
        if (usuario == null)
            throw new NotFoundException("Usuario no encontrado.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, usuario.PasswordHash))
            throw new UnauthorizedException("La contraseña actual no coincide.");

        usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        if (!await _usuarioRepository.UpdateAsync(usuario))
            throw new NotFoundException("Usuario no encontrado.");

        // Cierra todas las sesiones y emite tokens nuevos para que solo continúe la que hizo el cambio
        await _refreshTokenRepository.RevokeAllByUserAsync(userId);

        var permisos = await _usuarioRepository.GetUserPermissionsAsync(userId);
        var roles = await _usuarioRepository.GetUserRolesAsync(userId);
        var accessToken = JwtExtensions.GenerateToken(usuario, roles, _configuration);
        var refreshToken = await CreateAndStoreRefreshTokenAsync(userId);
        var profile = ToProfile(usuario, roles, permisos);

        return new AuthResponse(accessToken, refreshToken, profile);
    }

    public async Task<UsuarioProfile> UpdateUsernameAsync(
        int userId, UpdateUsernameRequest request, CancellationToken cancellationToken)
    {
        var nombre = request.NombreUsuario?.Trim() ?? string.Empty;
        if (nombre.Length < 3 || nombre.Length > 50)
            throw new BadRequestException("El nombre de usuario debe tener entre 3 y 50 caracteres.");
        if (nombre.Any(char.IsWhiteSpace))
            throw new BadRequestException("El nombre de usuario no puede tener espacios.");
        if (nombre.Contains('@'))
            throw new BadRequestException("El nombre de usuario no puede contener '@' (se confundiría con un correo al iniciar sesión).");

        var usuario = await _usuarioRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Usuario no encontrado.");
        if (!string.Equals(usuario.NombreUsuario, nombre, StringComparison.Ordinal))
        {
            var existente = await _usuarioRepository.GetByUsernameAsync(nombre, cancellationToken);
            if (existente is not null && existente.Id != userId)
                throw new ConflictException("Ese nombre de usuario ya está en uso.");

            usuario.NombreUsuario = nombre;
            if (!await _usuarioRepository.UpdateAsync(usuario, cancellationToken))
                throw new NotFoundException("Usuario no encontrado.");
        }

        var permisos = await _usuarioRepository.GetUserPermissionsAsync(userId, cancellationToken);
        var roles = await _usuarioRepository.GetUserRolesAsync(userId, cancellationToken);
        return ToProfile(usuario, roles, permisos);
    }

    public async Task<UsuarioProfile> GetProfileAsync(int userId)
    {
        var usuario = await _usuarioRepository.GetByIdAsync(userId);
        if (usuario == null)
            throw new NotFoundException("Usuario no encontrado.");

        var permisos = await _usuarioRepository.GetUserPermissionsAsync(userId);
        var roles = await _usuarioRepository.GetUserRolesAsync(userId);
        return ToProfile(usuario, roles, permisos);
    }

    public async Task<UsuarioProfile> UpdateUserOrganizationAsync(
        int actorId, int targetUserId, UpdateUsuarioOrganizationRequest request, CancellationToken cancellationToken)
    {
        var permissions = await _usuarioRepository.GetUserPermissionsAsync(actorId, cancellationToken);
        if (!permissions.Contains("usuarios.editar", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException();

        var usuario = await _usuarioRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (usuario == null)
            throw new NotFoundException("Usuario no encontrado.");

        if (!await _administrationRepository.ValidateOrganizationAsync(
                request.AreaId, request.CargoId, cancellationToken))
            throw new BadRequestException("El cargo debe estar activo y pertenecer al área indicada.");

        usuario.AreaId = request.AreaId;
        usuario.CargoId = request.CargoId;
        if (!await _usuarioRepository.UpdateAsync(usuario, cancellationToken))
            throw new NotFoundException("Usuario no encontrado.");

        var updatedUser = await _usuarioRepository.GetByIdAsync(targetUserId, cancellationToken)
            ?? throw new NotFoundException("Usuario no encontrado.");
        var roles = await _usuarioRepository.GetUserRolesAsync(targetUserId, cancellationToken);
        var updatedPermissions = await _usuarioRepository.GetUserPermissionsAsync(targetUserId, cancellationToken);
        return ToProfile(updatedUser, roles, updatedPermissions);
    }

    public async Task<IEnumerable<UsuarioBasic>> GetUsuariosAsync(
        int actorId, CancellationToken cancellationToken)
    {
        if (!await _administrationRepository.HasPermissionAsync(actorId, "usuarios.editar", cancellationToken))
            throw new ForbiddenException();
        var usuarios = await _usuarioRepository.GetAllAsync(cancellationToken);
        return usuarios.Select(u => new UsuarioBasic(
            u.Id, u.NombreUsuario, u.AreaId, u.AreaNombre, u.CargoId, u.CargoNombre,
            UsuarioMapping.ResolveFotoPerfilUrl(u.FotoPerfilRuta)));
    }

    public async Task<UsuarioProfile> UpdateProfilePhotoAsync(
        int userId, IFormFile file, CancellationToken cancellationToken)
    {
        var usuario = await _usuarioRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Usuario no encontrado.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedAvatarTypes.TryGetValue(extension, out var expectedMime) ||
            !string.Equals(expectedMime, file.ContentType, StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("La foto debe ser PNG, JPG, WEBP o GIF.");
        if (file.Length == 0 || file.Length > MaxAvatarBytes)
            throw new BadRequestException($"La foto no puede superar {MaxAvatarBytes / 1024 / 1024} MB.");

        await using var input = file.OpenReadStream();
        await ValidateAvatarSignatureAsync(input, extension, cancellationToken);
        input.Position = 0;
        var storagePath = await _avatarStorage.SaveAsync(input, extension, cancellationToken);

        if (!await _usuarioRepository.UpdateFotoPerfilAsync(userId, storagePath, cancellationToken))
        {
            await _avatarStorage.DeleteAsync(storagePath, cancellationToken);
            throw new NotFoundException("Usuario no encontrado.");
        }

        if (usuario.FotoPerfilRuta is not null)
        {
            await _avatarStorage.DeleteAsync(usuario.FotoPerfilRuta, cancellationToken);
        }

        var roles = await _usuarioRepository.GetUserRolesAsync(userId, cancellationToken);
        var permisos = await _usuarioRepository.GetUserPermissionsAsync(userId, cancellationToken);
        usuario.FotoPerfilRuta = storagePath;
        return ToProfile(usuario, roles, permisos);
    }

    public async Task<UsuarioProfile> DeleteProfilePhotoAsync(int userId, CancellationToken cancellationToken)
    {
        var usuario = await _usuarioRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Usuario no encontrado.");

        if (usuario.FotoPerfilRuta is not null)
        {
            if (!await _usuarioRepository.UpdateFotoPerfilAsync(userId, null, cancellationToken))
                throw new NotFoundException("Usuario no encontrado.");
            await _avatarStorage.DeleteAsync(usuario.FotoPerfilRuta, cancellationToken);
            usuario.FotoPerfilRuta = null;
        }

        var roles = await _usuarioRepository.GetUserRolesAsync(userId, cancellationToken);
        var permisos = await _usuarioRepository.GetUserPermissionsAsync(userId, cancellationToken);
        return ToProfile(usuario, roles, permisos);
    }

    private static async Task ValidateAvatarSignatureAsync(
        Stream stream, string extension, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        var read = await stream.ReadAsync(header, cancellationToken);
        var valid = extension switch
        {
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".gif" => read >= 6 && (Encoding.ASCII.GetString(header, 0, 6) is "GIF87a" or "GIF89a"),
            ".webp" => read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" &&
                       Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            _ => false
        };
        if (!valid)
        {
            throw new BadRequestException("El contenido del archivo no coincide con su tipo.");
        }
    }

    private static UsuarioProfile ToProfile(
        Usuario usuario, IEnumerable<string> roles, IEnumerable<string> permisos) =>
        new(usuario.Id, usuario.NombreUsuario, usuario.Correo, roles, permisos,
            usuario.AreaId, usuario.AreaNombre, usuario.CargoId, usuario.CargoNombre,
            UsuarioMapping.ResolveFotoPerfilUrl(usuario.FotoPerfilRuta));

    private async Task<string> CreateAndStoreRefreshTokenAsync(int usuarioId)
    {
        var tokenValue = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var expirationDays = double.Parse(
            _configuration["JwtSettings:RefreshTokenExpirationDays"] ?? "7");

        await _refreshTokenRepository.CreateAsync(new RefreshToken
        {
            Token = tokenValue,
            UsuarioId = usuarioId,
            Expiracion = DateTime.UtcNow.AddDays(expirationDays),
            Revocado = false,
            FechaCreacion = DateTime.UtcNow
        });

        return tokenValue;
    }
}
