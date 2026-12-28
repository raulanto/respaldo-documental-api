using System.ComponentModel.DataAnnotations;

namespace ApiRespaldoDocumental.Application.Management;

/// <summary>Representa un área organizacional.</summary>
public sealed record AreaDto(int Id, string Nombre, string? Descripcion, bool Activo);
/// <summary>Representa un cargo asociado a un área.</summary>
public sealed record CargoDto(int Id, int AreaId, string Nombre, string? Descripcion, bool Activo);
/// <summary>Representa un permiso disponible en el sistema.</summary>
public sealed record PermissionDto(int Id, string Nombre, string? Descripcion);
/// <summary>Representa un rol y su estado.</summary>
public sealed record RoleDto(int Id, string Nombre, string? Descripcion, bool Activo);
/// <summary>Rol asignado a un usuario.</summary>
public sealed record UserRoleDto(int Id, string Nombre, bool Activo);
/// <summary>Perfil administrativo de un usuario, incluyendo roles y permisos heredados.</summary>
public sealed record ManagedUserDto(
    int Id,
    string NombreUsuario,
    string Correo,
    bool Activo,
    int? AreaId,
    string? Area,
    int? CargoId,
    string? Cargo,
    IReadOnlyList<UserRoleDto> Roles,
    IReadOnlyList<string> Permisos,
    string? FotoPerfilUrl = null);

/// <summary>Datos para crear un área organizacional.</summary>
public sealed record CreateAreaRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }
}

/// <summary>Datos para editar un área organizacional.</summary>
public sealed record UpdateAreaRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }

    public required bool Activo { get; init; }
}

/// <summary>Datos para crear un cargo dentro del área de la ruta.</summary>
public sealed record CreateCargoRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }
}

/// <summary>Datos para editar un cargo sin cambiar su área padre.</summary>
public sealed record UpdateCargoRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }

    public required bool Activo { get; init; }
}

/// <summary>Datos básicos para crear una cuenta administrativamente.</summary>
public sealed record CreateManagedUserRequest
{
    [Required, StringLength(50)]
    public required string NombreUsuario { get; init; }

    [Required, EmailAddress, StringLength(100)]
    public required string Correo { get; init; }

    [Required, StringLength(72, MinimumLength = 1)]
    public required string Password { get; init; }

    public int? AreaId { get; init; }
    public int? CargoId { get; init; }
}

/// <summary>Datos para editar el perfil administrativo de un usuario.</summary>
public sealed record UpdateManagedUserRequest
{
    [Required, StringLength(50)]
    public required string NombreUsuario { get; init; }

    [Required, EmailAddress, StringLength(100)]
    public required string Correo { get; init; }

    public required bool Activo { get; init; }
    public int? AreaId { get; init; }
    public int? CargoId { get; init; }
}

/// <summary>Contraseña nueva para restablecimiento administrativo.</summary>
public sealed record ResetUserPasswordRequest
{
    [Required, StringLength(72, MinimumLength = 1)]
    public required string Password { get; init; }
}

/// <summary>Datos básicos para crear un rol.</summary>
public sealed record CreateRoleRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }
}

/// <summary>Datos para editar o activar/desactivar un rol.</summary>
public sealed record UpdateRoleRequest
{
    [Required, StringLength(100)]
    public required string Nombre { get; init; }

    [StringLength(250)]
    public string? Descripcion { get; init; }

    public required bool Activo { get; init; }
}

public interface IAdministrationService
{
    Task<IReadOnlyList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken);
    Task<AreaDto?> GetAreaAsync(int id, CancellationToken cancellationToken);
    Task<AreaDto> CreateAreaAsync(int actorId, CreateAreaRequest request, CancellationToken cancellationToken);
    Task<AreaDto?> UpdateAreaAsync(int actorId, int id, UpdateAreaRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateAreaAsync(int actorId, int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CargoDto>?> GetCargosAsync(int areaId, CancellationToken cancellationToken);
    Task<CargoDto?> GetCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken);
    Task<CargoDto> CreateCargoAsync(int actorId, int areaId, CreateCargoRequest request, CancellationToken cancellationToken);
    Task<CargoDto?> UpdateCargoAsync(int actorId, int areaId, int cargoId, UpdateCargoRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateCargoAsync(int actorId, int areaId, int cargoId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ManagedUserDto>> GetUsersAsync(int actorId, CancellationToken cancellationToken);
    Task<ManagedUserDto?> GetUserAsync(int actorId, int id, CancellationToken cancellationToken);
    Task<ManagedUserDto> CreateUserAsync(int actorId, CreateManagedUserRequest request, CancellationToken cancellationToken);
    Task<ManagedUserDto?> UpdateUserAsync(int actorId, int id, UpdateManagedUserRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateUserAsync(int actorId, int id, CancellationToken cancellationToken);
    Task<bool> ResetUserPasswordAsync(int actorId, int id, ResetUserPasswordRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserRoleDto>?> GetUserRolesAsync(int actorId, int userId, CancellationToken cancellationToken);
    Task<bool> AddUserRoleAsync(int actorId, int userId, int roleId, CancellationToken cancellationToken);
    Task<bool> RemoveUserRoleAsync(int actorId, int userId, int roleId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleDto>> GetRolesAsync(int actorId, CancellationToken cancellationToken);
    Task<RoleDto?> GetRoleAsync(int actorId, int id, CancellationToken cancellationToken);
    Task<RoleDto> CreateRoleAsync(int actorId, CreateRoleRequest request, CancellationToken cancellationToken);
    Task<RoleDto?> UpdateRoleAsync(int actorId, int id, UpdateRoleRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateRoleAsync(int actorId, int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(int actorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PermissionDto>?> GetRolePermissionsAsync(int actorId, int roleId, CancellationToken cancellationToken);
    Task<bool> AddRolePermissionAsync(int actorId, int roleId, int permissionId, CancellationToken cancellationToken);
    Task<bool> RemoveRolePermissionAsync(int actorId, int roleId, int permissionId, CancellationToken cancellationToken);
}

public interface IAdministrationRepository
{
    Task<bool> HasPermissionAsync(int userId, string permission, CancellationToken cancellationToken);
    Task<bool> ValidateOrganizationAsync(int? areaId, int? cargoId, CancellationToken cancellationToken);
    Task<bool> AreaNameExistsAsync(string name, int? exceptId, CancellationToken cancellationToken);
    Task<bool> CargoNameExistsAsync(int areaId, string name, int? exceptId, CancellationToken cancellationToken);
    Task<bool> RoleNameExistsAsync(string name, int? exceptId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken);
    Task<AreaDto?> GetAreaAsync(int id, CancellationToken cancellationToken);
    Task<int> CreateAreaAsync(CreateAreaRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateAreaAsync(int id, UpdateAreaRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateAreaAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CargoDto>> GetCargosAsync(int areaId, CancellationToken cancellationToken);
    Task<CargoDto?> GetCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken);
    Task<int> CreateCargoAsync(int areaId, CreateCargoRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateCargoAsync(int areaId, int cargoId, UpdateCargoRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserRoleDto>> GetUserRolesAsync(int userId, CancellationToken cancellationToken);
    Task<bool> AddUserRoleAsync(int userId, int roleId, CancellationToken cancellationToken);
    Task<bool> RemoveUserRoleAsync(int userId, int roleId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken);
    Task<RoleDto?> GetRoleAsync(int id, CancellationToken cancellationToken);
    Task<int> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateRoleAsync(int id, UpdateRoleRequest request, CancellationToken cancellationToken);
    Task<bool> DeactivateRoleAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PermissionDto>?> GetRolePermissionsAsync(int roleId, CancellationToken cancellationToken);
    Task<bool> AddRolePermissionAsync(int roleId, int permissionId, CancellationToken cancellationToken);
    Task<bool> RemoveRolePermissionAsync(int roleId, int permissionId, CancellationToken cancellationToken);
}
