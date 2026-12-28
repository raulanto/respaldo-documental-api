using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Authorize]
[Route("api/documentos/grupos-revision")]
public sealed class ReviewGroupsController(IBlogService blogs) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ReviewGroupDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroups(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<ReviewGroupDto>>.Success(
            await blogs.GetReviewGroupsAsync(RequireUserId(), cancellationToken)));

    [HttpGet("{groupId:int}")]
    [ProducesResponseType(typeof(ApiResponse<ReviewGroupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroup(int groupId, CancellationToken cancellationToken)
    {
        var group = await blogs.GetReviewGroupAsync(
            RequireUserId(), groupId, cancellationToken);
        return group is null
            ? NotFound(ApiResponse<object>.Failure("Grupo revisor no encontrado."))
            : Ok(ApiResponse<ReviewGroupDto>.Success(group));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ReviewGroupDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateGroup(
        [FromBody] CreateReviewGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await blogs.CreateReviewGroupAsync(RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetGroup), new { groupId = group.Id },
            ApiResponse<ReviewGroupDto>.Success(group, "Grupo revisor creado."));
    }

    [HttpPut("{groupId:int}")]
    [ProducesResponseType(typeof(ApiResponse<ReviewGroupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateGroup(
        int groupId, [FromBody] UpdateReviewGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await blogs.UpdateReviewGroupAsync(
            RequireUserId(), groupId, request, cancellationToken);
        return group is null
            ? NotFound(ApiResponse<object>.Failure("Grupo revisor no encontrado."))
            : Ok(ApiResponse<ReviewGroupDto>.Success(group, "Grupo revisor actualizado."));
    }

    [HttpPost("{groupId:int}/usuarios/{userId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddMember(
        int groupId, int userId, CancellationToken cancellationToken) =>
        await blogs.AddReviewGroupMemberAsync(
            RequireUserId(), groupId, userId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Grupo activo o usuario activo no encontrado."));

    [HttpDelete("{groupId:int}/usuarios/{userId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(
        int groupId, int userId, CancellationToken cancellationToken) =>
        await blogs.RemoveReviewGroupMemberAsync(
            RequireUserId(), groupId, userId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("La membresía del usuario no existe."));

    private int RequireUserId()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(userId, out var parsed))
            throw new UnauthorizedException("Token inválido o mal formado.");
        return parsed;
    }
}
