using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Common;
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Notifications;

namespace ApiRespaldoDocumental.Infrastructure.Administration;

public sealed class AdministrationService(
    IAdministrationRepository repository,
    IUsuarioRepository users,
    IRefreshTokenRepository refreshTokens,
    AccountEmailService accountEmails) : IAdministrationService
{
    public Task<IReadOnlyList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken) =>
        repository.GetAreasAsync(cancellationToken);

    public Task<AreaDto?> GetAreaAsync(int id, CancellationToken cancellationToken) =>
        repository.GetAreaAsync(id, cancellationToken);

    public async Task<AreaDto> CreateAreaAsync(
        int actorId, CreateAreaRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        var name = request.Nombre.Trim();
        if (await repository.AreaNameExistsAsync(name, null, cancellationToken))
            throw new ConflictException("Ya existe un área con ese nombre.");

        var id = await repository.CreateAreaAsync(request with { Nombre = name }, cancellationToken);
        return await repository.GetAreaAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("No fue posible recuperar el área creada.");
    }

    public async Task<AreaDto?> UpdateAreaAsync(
        int actorId, int id, UpdateAreaRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        if (await repository.GetAreaAsync(id, cancellationToken) is null)
            return null;

        var name = request.Nombre.Trim();
        if (await repository.AreaNameExistsAsync(name, id, cancellationToken))
            throw new ConflictException("Ya existe un área con ese nombre.");

        if (!await repository.UpdateAreaAsync(id, request with { Nombre = name }, cancellationToken))
            return null;

        return await repository.GetAreaAsync(id, cancellationToken);
    }

    public async Task<bool> DeactivateAreaAsync(int actorId, int id, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        return await repository.DeactivateAreaAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<CargoDto>?> GetCargosAsync(
        int areaId, CancellationToken cancellationToken)
    {
        var area = await repository.GetAreaAsync(areaId, cancellationToken);
        return area is null || !area.Activo
            ? null
            : await repository.GetCargosAsync(areaId, cancellationToken);
    }

    public Task<CargoDto?> GetCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken) =>
        repository.GetCargoAsync(areaId, cargoId, cancellationToken);

    public async Task<CargoDto> CreateCargoAsync(
        int actorId, int areaId, CreateCargoRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        var area = await repository.GetAreaAsync(areaId, cancellationToken);
        if (area is null || !area.Activo)
            throw new NotFoundException("Área activa no encontrada.");

        var name = request.Nombre.Trim();
        if (await repository.CargoNameExistsAsync(areaId, name, null, cancellationToken))
            throw new ConflictException("Ya existe un cargo con ese nombre en el área.");

        var id = await repository.CreateCargoAsync(areaId, request with { Nombre = name }, cancellationToken);
        return await repository.GetCargoAsync(areaId, id, cancellationToken)
            ?? throw new InvalidOperationException("No fue posible recuperar el cargo creado.");
    }

    public async Task<CargoDto?> UpdateCargoAsync(
        int actorId, int areaId, int cargoId, UpdateCargoRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        var cargo = await repository.GetCargoAsync(areaId, cargoId, cancellationToken);
        if (cargo is null)
            return null;

        var name = request.Nombre.Trim();
        if (await repository.CargoNameExistsAsync(areaId, name, cargoId, cancellationToken))
            throw new ConflictException("Ya existe un cargo con ese nombre en el área.");

        if (!await repository.UpdateCargoAsync(
                areaId, cargoId, request with { Nombre = name }, cancellationToken))
            return null;

        return await repository.GetCargoAsync(areaId, cargoId, cancellationToken);
    }

    public async Task<bool> DeactivateCargoAsync(
        int actorId, int areaId, int cargoId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "areas.editar");
        return await repository.DeactivateCargoAsync(areaId, cargoId, cancellationToken);
    }

    public async Task<IReadOnlyList<ManagedUserDto>> GetUsersAsync(
        int actorId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var result = new List<ManagedUserDto>();
        foreach (var user in await users.GetAllAsync(cancellationToken))
            result.Add(await ToManagedUserAsync(user, cancellationToken));
        return result;
    }

    public async Task<ManagedUserDto?> GetUserAsync(
        int actorId, int id, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var user = await users.GetByIdAsync(id, cancellationToken);
        return user is null ? null : await ToManagedUserAsync(user, cancellationToken);
    }

    public async Task<ManagedUserDto> CreateUserAsync(
        int actorId, CreateManagedUserRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var username = request.NombreUsuario.Trim();
        var email = request.Correo.Trim();
        if (await users.GetByUsernameAsync(username, cancellationToken) is not null)
            throw new ConflictException("El nombre de usuario ya está en uso.");
        if (await users.GetByEmailAsync(email, cancellationToken) is not null)
            throw new ConflictException("El correo ya está en uso.");
        await RequireValidOrganizationAsync(request.AreaId, request.CargoId, cancellationToken);

        var user = new Usuario
        {
            NombreUsuario = username,
            Correo = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            AreaId = request.AreaId,
            CargoId = request.CargoId,
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        user.Id = await users.CreateAsync(user, cancellationToken);
        var created = await users.GetByIdAsync(user.Id, cancellationToken)
            ?? throw new InvalidOperationException("No fue posible recuperar el usuario creado.");
        await accountEmails.QueueAccountCreatedAsync(created, request.Password, cancellationToken);
        return await ToManagedUserAsync(created, cancellationToken);
    }

    public async Task<ManagedUserDto?> UpdateUserAsync(
        int actorId, int id, UpdateManagedUserRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
            return null;

        var username = request.NombreUsuario.Trim();
        var email = request.Correo.Trim();
        var userWithName = await users.GetByUsernameAsync(username, cancellationToken);
        if (userWithName is not null && userWithName.Id != id)
            throw new ConflictException("El nombre de usuario ya está en uso.");
        var userWithEmail = await users.GetByEmailAsync(email, cancellationToken);
        if (userWithEmail is not null && userWithEmail.Id != id)
            throw new ConflictException("El correo ya está en uso.");
        await RequireValidOrganizationAsync(request.AreaId, request.CargoId, cancellationToken);

        user.NombreUsuario = username;
        user.Correo = email;
        user.Activo = request.Activo;
        user.AreaId = request.AreaId;
        user.CargoId = request.CargoId;
        if (!await users.UpdateAsync(user, cancellationToken))
            return null;

        var updated = await users.GetByIdAsync(id, cancellationToken);
        return updated is null ? null : await ToManagedUserAsync(updated, cancellationToken);
    }

    public async Task<bool> DeactivateUserAsync(
        int actorId, int id, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null || !user.Activo)
            return false;
        user.Activo = false;
        return await users.UpdateAsync(user, cancellationToken);
    }

    public async Task<bool> ResetUserPasswordAsync(
        int actorId, int id, ResetUserPasswordRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.editar");
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
            return false;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        if (!await users.UpdateAsync(user, cancellationToken))
            return false;
        await refreshTokens.RevokeAllByUserAsync(user.Id);
        await accountEmails.QueuePasswordChangedAsync(user, request.Password, cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<UserRoleDto>?> GetUserRolesAsync(
        int actorId, int userId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.roles.editar");
        if (await users.GetByIdAsync(userId, cancellationToken) is null)
            return null;
        return await repository.GetUserRolesAsync(userId, cancellationToken);
    }

    public async Task<bool> AddUserRoleAsync(
        int actorId, int userId, int roleId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.roles.editar");
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.Activo)
            return false;
        var role = await repository.GetRoleAsync(roleId, cancellationToken);
        if (role is null || !role.Activo)
            return false;
        return await repository.AddUserRoleAsync(userId, roleId, cancellationToken);
    }

    public async Task<bool> RemoveUserRoleAsync(
        int actorId, int userId, int roleId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "usuarios.roles.editar");
        if (await users.GetByIdAsync(userId, cancellationToken) is null ||
            await repository.GetRoleAsync(roleId, cancellationToken) is null)
            return false;
        return await repository.RemoveUserRoleAsync(userId, roleId, cancellationToken);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(int actorId, CancellationToken cancellationToken)
    {
        await RequireAnyPermissionAsync(actorId, cancellationToken, "roles.editar", "usuarios.roles.editar");
        return await repository.GetRolesAsync(cancellationToken);
    }

    public async Task<RoleDto?> GetRoleAsync(int actorId, int id, CancellationToken cancellationToken)
    {
        await RequireAnyPermissionAsync(actorId, cancellationToken, "roles.editar", "usuarios.roles.editar");
        return await repository.GetRoleAsync(id, cancellationToken);
    }

    public async Task<RoleDto> CreateRoleAsync(
        int actorId, CreateRoleRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        var name = request.Nombre.Trim();
        if (await repository.RoleNameExistsAsync(name, null, cancellationToken))
            throw new ConflictException("Ya existe un rol con ese nombre.");
        var id = await repository.CreateRoleAsync(request with { Nombre = name }, cancellationToken);
        return await repository.GetRoleAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("No fue posible recuperar el rol creado.");
    }

    public async Task<RoleDto?> UpdateRoleAsync(
        int actorId, int id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        if (await repository.GetRoleAsync(id, cancellationToken) is null)
            return null;
        var name = request.Nombre.Trim();
        if (await repository.RoleNameExistsAsync(name, id, cancellationToken))
            throw new ConflictException("Ya existe un rol con ese nombre.");
        if (!await repository.UpdateRoleAsync(id, request with { Nombre = name }, cancellationToken))
            return null;
        return await repository.GetRoleAsync(id, cancellationToken);
    }

    public async Task<bool> DeactivateRoleAsync(
        int actorId, int id, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        return await repository.DeactivateRoleAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(
        int actorId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        return await repository.GetPermissionsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionDto>?> GetRolePermissionsAsync(
        int actorId, int roleId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        if (await repository.GetRoleAsync(roleId, cancellationToken) is null)
            return null;
        return await repository.GetRolePermissionsAsync(roleId, cancellationToken);
    }

    public async Task<bool> AddRolePermissionAsync(
        int actorId, int roleId, int permissionId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        if (await repository.GetRoleAsync(roleId, cancellationToken) is null)
            return false;
        if (!(await repository.GetPermissionsAsync(cancellationToken)).Any(x => x.Id == permissionId))
            return false;
        return await repository.AddRolePermissionAsync(roleId, permissionId, cancellationToken);
    }

    public async Task<bool> RemoveRolePermissionAsync(
        int actorId, int roleId, int permissionId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, cancellationToken, "roles.editar");
        if (await repository.GetRoleAsync(roleId, cancellationToken) is null ||
            !(await repository.GetPermissionsAsync(cancellationToken)).Any(x => x.Id == permissionId))
            return false;
        return await repository.RemoveRolePermissionAsync(roleId, permissionId, cancellationToken);
    }

    private async Task<ManagedUserDto> ToManagedUserAsync(Usuario user, CancellationToken cancellationToken)
    {
        var roles = await repository.GetUserRolesAsync(user.Id, cancellationToken);
        var permissions = await users.GetUserPermissionsAsync(user.Id, cancellationToken);
        return new ManagedUserDto(
            user.Id, user.NombreUsuario, user.Correo, user.Activo,
            user.AreaId, user.AreaNombre, user.CargoId, user.CargoNombre,
            roles, permissions.ToArray(), UsuarioMapping.ResolveFotoPerfilUrl(user.FotoPerfilRuta));
    }

    private async Task RequireValidOrganizationAsync(
        int? areaId, int? cargoId, CancellationToken cancellationToken)
    {
        if (!await repository.ValidateOrganizationAsync(areaId, cargoId, cancellationToken))
            throw new BadRequestException("El área o el cargo no existe, está inactivo o no pertenece al área indicada.");
    }

    private async Task RequirePermissionAsync(
        int actorId, CancellationToken cancellationToken, string permission)
    {
        if (!await repository.HasPermissionAsync(actorId, permission, cancellationToken))
            throw new ForbiddenException();
    }

    private async Task RequireAnyPermissionAsync(
        int actorId, CancellationToken cancellationToken, params string[] permissions)
    {
        foreach (var permission in permissions)
        {
            if (await repository.HasPermissionAsync(actorId, permission, cancellationToken))
                return;
        }
        throw new ForbiddenException();
    }
}
