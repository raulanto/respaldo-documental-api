using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Authorize]
[Route("api/roles")]
public sealed class RolesController(IAdministrationService administration) : ManagementControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoleDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<RoleDto>>.Success(
            await administration.GetRolesAsync(ActorId, cancellationToken)));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<RoleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRole(int id, CancellationToken cancellationToken)
    {
        var role = await administration.GetRoleAsync(ActorId, id, cancellationToken);
        return role is null
            ? NotFound(ApiResponse<object>.Failure("Rol no encontrado."))
            : Ok(ApiResponse<RoleDto>.Success(role));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<RoleDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRole(
        [FromBody] CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await administration.CreateRoleAsync(ActorId, request, cancellationToken);
        return CreatedAtAction(nameof(GetRole), new { id = role.Id },
            ApiResponse<RoleDto>.Success(role, "Rol creado."));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<RoleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateRole(
        int id, [FromBody] UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await administration.UpdateRoleAsync(ActorId, id, request, cancellationToken);
        return role is null
            ? NotFound(ApiResponse<object>.Failure("Rol no encontrado."))
            : Ok(ApiResponse<RoleDto>.Success(role, "Rol actualizado."));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateRole(int id, CancellationToken cancellationToken) =>
        await administration.DeactivateRoleAsync(ActorId, id, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Rol no encontrado o ya inactivo."));

    [HttpGet("{id:int}/permisos")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PermissionDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRolePermissions(int id, CancellationToken cancellationToken)
    {
        var permissions = await administration.GetRolePermissionsAsync(ActorId, id, cancellationToken);
        return permissions is null
            ? NotFound(ApiResponse<object>.Failure("Rol no encontrado."))
            : Ok(ApiResponse<IReadOnlyList<PermissionDto>>.Success(permissions));
    }

    [HttpPost("{id:int}/permisos/{permissionId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddPermission(
        int id, int permissionId, CancellationToken cancellationToken) =>
        await administration.AddRolePermissionAsync(ActorId, id, permissionId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Rol o permiso no encontrado."));

    [HttpDelete("{id:int}/permisos/{permissionId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemovePermission(
        int id, int permissionId, CancellationToken cancellationToken) =>
        await administration.RemoveRolePermissionAsync(ActorId, id, permissionId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Asignación de permiso no encontrada."));
}

[ApiController]
[Authorize]
[Route("api/permisos")]
public sealed class PermisosController(IAdministrationService administration) : ManagementControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PermissionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPermissions(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<PermissionDto>>.Success(
            await administration.GetPermissionsAsync(ActorId, cancellationToken)));
}
