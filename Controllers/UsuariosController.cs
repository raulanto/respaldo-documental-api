using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Authorize]
[Route("api/usuarios")]
public sealed class UsuariosController(IAdministrationService administration) : ManagementControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ManagedUserDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<ManagedUserDto>>.Success(
            await administration.GetUsersAsync(ActorId, cancellationToken)));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ManagedUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUser(int id, CancellationToken cancellationToken)
    {
        var user = await administration.GetUserAsync(ActorId, id, cancellationToken);
        return user is null
            ? NotFound(ApiResponse<object>.Failure("Usuario no encontrado."))
            : Ok(ApiResponse<ManagedUserDto>.Success(user));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ManagedUserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateManagedUserRequest request, CancellationToken cancellationToken)
    {
        var user = await administration.CreateUserAsync(ActorId, request, cancellationToken);
        return CreatedAtAction(nameof(GetUser), new { id = user.Id },
            ApiResponse<ManagedUserDto>.Success(user, "Usuario creado."));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ManagedUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateUser(
        int id, [FromBody] UpdateManagedUserRequest request, CancellationToken cancellationToken)
    {
        var user = await administration.UpdateUserAsync(ActorId, id, request, cancellationToken);
        return user is null
            ? NotFound(ApiResponse<object>.Failure("Usuario no encontrado."))
            : Ok(ApiResponse<ManagedUserDto>.Success(user, "Usuario actualizado."));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateUser(int id, CancellationToken cancellationToken) =>
        await administration.DeactivateUserAsync(ActorId, id, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Usuario no encontrado o ya inactivo."));

    [HttpPut("{id:int}/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        int id, [FromBody] ResetUserPasswordRequest request, CancellationToken cancellationToken) =>
        await administration.ResetUserPasswordAsync(ActorId, id, request, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Usuario no encontrado."));

    [HttpGet("{id:int}/roles")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UserRoleDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserRoles(int id, CancellationToken cancellationToken)
    {
        var roles = await administration.GetUserRolesAsync(ActorId, id, cancellationToken);
        return roles is null
            ? NotFound(ApiResponse<object>.Failure("Usuario no encontrado."))
            : Ok(ApiResponse<IReadOnlyList<UserRoleDto>>.Success(roles));
    }

    [HttpPost("{id:int}/roles/{roleId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddUserRole(
        int id, int roleId, CancellationToken cancellationToken) =>
        await administration.AddUserRoleAsync(ActorId, id, roleId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Usuario o rol activo no encontrado."));

    [HttpDelete("{id:int}/roles/{roleId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveUserRole(
        int id, int roleId, CancellationToken cancellationToken) =>
        await administration.RemoveUserRoleAsync(ActorId, id, roleId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Asignación de rol no encontrada."));
}
