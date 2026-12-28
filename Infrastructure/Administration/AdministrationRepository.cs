using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Administration;

public sealed class AdministrationRepository(BlogDbContext db) : IAdministrationRepository
{
    public Task<bool> HasPermissionAsync(int userId, string permission, CancellationToken cancellationToken) =>
        db.Usuarios.AsNoTracking().AnyAsync(
            user => user.Id == userId && user.Activo &&
                    user.UsuariosRoles.Any(userRole =>
                        userRole.Rol.Activo &&
                        userRole.Rol.RolesPermisos.Any(rolePermission =>
                            rolePermission.Permiso.Nombre == permission)),
            cancellationToken);

    public async Task<bool> ValidateOrganizationAsync(
        int? areaId, int? cargoId, CancellationToken cancellationToken)
    {
        if (cargoId.HasValue && !areaId.HasValue)
            return false;

        if (areaId.HasValue && !await db.Areas.AsNoTracking().AnyAsync(
                x => x.Id == areaId.Value && x.Activo, cancellationToken))
            return false;

        return !cargoId.HasValue || await db.Cargos.AsNoTracking().AnyAsync(
            x => x.Id == cargoId.Value && x.AreaId == areaId && x.Activo, cancellationToken);
    }

    public Task<bool> AreaNameExistsAsync(
        string name, int? exceptId, CancellationToken cancellationToken) =>
        db.Areas.AsNoTracking().AnyAsync(
            x => x.Nombre == name && (!exceptId.HasValue || x.Id != exceptId.Value),
            cancellationToken);

    public Task<bool> CargoNameExistsAsync(
        int areaId, string name, int? exceptId, CancellationToken cancellationToken) =>
        db.Cargos.AsNoTracking().AnyAsync(
            x => x.AreaId == areaId && x.Nombre == name && (!exceptId.HasValue || x.Id != exceptId.Value),
            cancellationToken);

    public Task<bool> RoleNameExistsAsync(
        string name, int? exceptId, CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking().AnyAsync(
            x => x.Nombre == name && (!exceptId.HasValue || x.Id != exceptId.Value),
            cancellationToken);

    public async Task<IReadOnlyList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken) =>
        await db.Areas.AsNoTracking()
            .Where(x => x.Activo)
            .OrderBy(x => x.Nombre)
            .Select(x => new AreaDto(x.Id, x.Nombre, x.Descripcion, x.Activo))
            .ToListAsync(cancellationToken);

    public Task<AreaDto?> GetAreaAsync(int id, CancellationToken cancellationToken) =>
        db.Areas.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new AreaDto(x.Id, x.Nombre, x.Descripcion, x.Activo))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<int> CreateAreaAsync(CreateAreaRequest request, CancellationToken cancellationToken)
    {
        var area = new Area
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = Normalize(request.Descripcion),
            Activo = true
        };
        db.Areas.Add(area);
        await db.SaveChangesAsync(cancellationToken);
        return area.Id;
    }

    public async Task<bool> UpdateAreaAsync(
        int id, UpdateAreaRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var area = await db.Areas.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (area is null)
            return false;

        var name = request.Nombre.Trim();
        area.Nombre = name;
        area.Descripcion = Normalize(request.Descripcion);
        area.Activo = request.Activo;
        await db.SaveChangesAsync(cancellationToken);

        await db.Usuarios
            .Where(x => x.AreaId == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Area, name), cancellationToken);
        await db.Blogs
            .Where(x => x.AreaDestinoId == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.AreaDestinoTexto, name), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeactivateAreaAsync(int id, CancellationToken cancellationToken) =>
        await db.Areas
            .Where(x => x.Id == id && x.Activo)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Activo, false), cancellationToken) == 1;

    public async Task<IReadOnlyList<CargoDto>> GetCargosAsync(
        int areaId, CancellationToken cancellationToken) =>
        await db.Cargos.AsNoTracking()
            .Where(x => x.AreaId == areaId && x.Activo && x.Area.Activo)
            .OrderBy(x => x.Nombre)
            .Select(x => new CargoDto(x.Id, x.AreaId, x.Nombre, x.Descripcion, x.Activo))
            .ToListAsync(cancellationToken);

    public Task<CargoDto?> GetCargoAsync(
        int areaId, int cargoId, CancellationToken cancellationToken) =>
        db.Cargos.AsNoTracking()
            .Where(x => x.AreaId == areaId && x.Id == cargoId)
            .Select(x => new CargoDto(x.Id, x.AreaId, x.Nombre, x.Descripcion, x.Activo))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<int> CreateCargoAsync(
        int areaId, CreateCargoRequest request, CancellationToken cancellationToken)
    {
        var cargo = new Cargo
        {
            AreaId = areaId,
            Nombre = request.Nombre.Trim(),
            Descripcion = Normalize(request.Descripcion),
            Activo = true
        };
        db.Cargos.Add(cargo);
        await db.SaveChangesAsync(cancellationToken);
        return cargo.Id;
    }

    public async Task<bool> UpdateCargoAsync(
        int areaId, int cargoId, UpdateCargoRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var cargo = await db.Cargos.SingleOrDefaultAsync(
            x => x.AreaId == areaId && x.Id == cargoId, cancellationToken);
        if (cargo is null)
            return false;

        var name = request.Nombre.Trim();
        cargo.Nombre = name;
        cargo.Descripcion = Normalize(request.Descripcion);
        cargo.Activo = request.Activo;
        await db.SaveChangesAsync(cancellationToken);

        await db.Usuarios
            .Where(x => x.CargoId == cargoId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Cargo, name), cancellationToken);
        await db.Blogs
            .Where(x => x.CargoDestinoId == cargoId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.CargoDestinoTexto, name), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeactivateCargoAsync(
        int areaId, int cargoId, CancellationToken cancellationToken) =>
        await db.Cargos
            .Where(x => x.AreaId == areaId && x.Id == cargoId && x.Activo)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Activo, false), cancellationToken) == 1;

    public async Task<IReadOnlyList<UserRoleDto>> GetUserRolesAsync(
        int userId, CancellationToken cancellationToken) =>
        await db.UsuariosRoles.AsNoTracking()
            .Where(x => x.UsuarioId == userId)
            .OrderBy(x => x.Rol.Nombre)
            .Select(x => new UserRoleDto(x.Rol.Id, x.Rol.Nombre, x.Rol.Activo))
            .ToListAsync(cancellationToken);

    public async Task<bool> AddUserRoleAsync(
        int userId, int roleId, CancellationToken cancellationToken)
    {
        if (await db.UsuariosRoles.AnyAsync(
                x => x.UsuarioId == userId && x.RolId == roleId, cancellationToken))
            return true;

        var activeUser = await db.Usuarios.AsNoTracking()
            .AnyAsync(x => x.Id == userId && x.Activo, cancellationToken);
        var activeRole = await db.Roles.AsNoTracking()
            .AnyAsync(x => x.Id == roleId && x.Activo, cancellationToken);
        if (!activeUser || !activeRole)
            return false;

        db.UsuariosRoles.Add(new UsuarioRol { UsuarioId = userId, RolId = roleId });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveUserRoleAsync(
        int userId, int roleId, CancellationToken cancellationToken) =>
        await db.UsuariosRoles
            .Where(x => x.UsuarioId == userId && x.RolId == roleId)
            .ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking()
            .OrderBy(x => x.Nombre)
            .Select(x => new RoleDto(x.Id, x.Nombre, x.Descripcion, x.Activo))
            .ToListAsync(cancellationToken);

    public Task<RoleDto?> GetRoleAsync(int id, CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new RoleDto(x.Id, x.Nombre, x.Descripcion, x.Activo))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<int> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = new Rol
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = Normalize(request.Descripcion),
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);
        return role.Id;
    }

    public async Task<bool> UpdateRoleAsync(
        int id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await db.Roles.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (role is null)
            return false;

        role.Nombre = request.Nombre.Trim();
        role.Descripcion = Normalize(request.Descripcion);
        role.Activo = request.Activo;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeactivateRoleAsync(int id, CancellationToken cancellationToken) =>
        await db.Roles
            .Where(x => x.Id == id && x.Activo)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Activo, false), cancellationToken) == 1;

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken) =>
        await db.Permisos.AsNoTracking()
            .OrderBy(x => x.Nombre)
            .Select(x => new PermissionDto(x.Id, x.Nombre, x.Descripcion))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PermissionDto>?> GetRolePermissionsAsync(
        int roleId, CancellationToken cancellationToken) =>
        await db.RolesPermisos.AsNoTracking()
            .Where(x => x.RolId == roleId)
            .OrderBy(x => x.Permiso.Nombre)
            .Select(x => new PermissionDto(x.Permiso.Id, x.Permiso.Nombre, x.Permiso.Descripcion))
            .ToListAsync(cancellationToken);

    public async Task<bool> AddRolePermissionAsync(
        int roleId, int permissionId, CancellationToken cancellationToken)
    {
        if (await db.RolesPermisos.AnyAsync(
                x => x.RolId == roleId && x.PermisoId == permissionId, cancellationToken))
            return true;

        var roleExists = await db.Roles.AsNoTracking().AnyAsync(x => x.Id == roleId, cancellationToken);
        var permissionExists = await db.Permisos.AsNoTracking()
            .AnyAsync(x => x.Id == permissionId, cancellationToken);
        if (!roleExists || !permissionExists)
            return false;

        db.RolesPermisos.Add(new RolPermiso { RolId = roleId, PermisoId = permissionId });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveRolePermissionAsync(
        int roleId, int permissionId, CancellationToken cancellationToken) =>
        await db.RolesPermisos
            .Where(x => x.RolId == roleId && x.PermisoId == permissionId)
            .ExecuteDeleteAsync(cancellationToken) == 1;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
