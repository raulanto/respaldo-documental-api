using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Grupos revisores y sus integrantes.</summary>
public sealed partial class BlogService
{
    public async Task<IReadOnlyList<ReviewGroupDto>> GetReviewGroupsAsync(
        int actorId, CancellationToken cancellationToken)
    {
        var canManage = await permissions.HasAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var canReview = await permissions.HasAsync(actorId, "documentos.aprobar", cancellationToken);
        if (!canManage && !canReview)
            throw new ForbiddenException();

        var query = db.GruposRevision.AsNoTracking().Include(x => x.Usuarios).AsQueryable();
        if (!canManage)
            query = query.Where(x => x.Activo);
        var groups = await query.OrderBy(x => x.Nombre).ToListAsync(cancellationToken);
        return groups.Select(ToReviewGroupDto).ToArray();
    }

    public async Task<ReviewGroupDto?> GetReviewGroupAsync(
        int actorId, int groupId, CancellationToken cancellationToken)
    {
        var canManage = await permissions.HasAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var canReview = await permissions.HasAsync(actorId, "documentos.aprobar", cancellationToken);
        if (!canManage && !canReview)
            throw new ForbiddenException();

        var group = await db.GruposRevision.AsNoTracking()
            .Include(x => x.Usuarios)
            .SingleOrDefaultAsync(
                x => x.Id == groupId && (canManage || x.Activo), cancellationToken);
        return group is null ? null : ToReviewGroupDto(group);
    }

    public async Task<ReviewGroupDto> CreateReviewGroupAsync(
        int actorId, CreateReviewGroupRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var name = NormalizeRequiredName(request.Nombre, 120, "El nombre del grupo es obligatorio.");
        if (await db.GruposRevision.AnyAsync(x => x.Nombre == name, cancellationToken))
            throw new ConflictException("Ya existe un grupo revisor con ese nombre.");

        var group = new DocumentoGrupoRevision { Nombre = name, Activo = true };
        db.GruposRevision.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        return ToReviewGroupDto(group);
    }

    public async Task<ReviewGroupDto?> UpdateReviewGroupAsync(
        int actorId, int groupId, UpdateReviewGroupRequest request, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var group = await db.GruposRevision.Include(x => x.Usuarios)
            .SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken);
        if (group is null)
            return null;
        var name = NormalizeRequiredName(request.Nombre, 120, "El nombre del grupo es obligatorio.");
        if (await db.GruposRevision.AnyAsync(
                x => x.Id != groupId && x.Nombre == name, cancellationToken))
            throw new ConflictException("Ya existe un grupo revisor con ese nombre.");
        group.Nombre = name;
        group.Activo = request.Activo;
        await db.SaveChangesAsync(cancellationToken);
        return ToReviewGroupDto(group);
    }

    public async Task<bool> AddReviewGroupMemberAsync(
        int actorId, int groupId, int userId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var group = await db.GruposRevision.SingleOrDefaultAsync(
            x => x.Id == groupId && x.Activo, cancellationToken);
        if (group is null)
            return false;
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.Activo)
            return false;
        var exists = await db.UsuariosGruposRevision.AnyAsync(
            x => x.GrupoId == groupId && x.UsuarioId == userId, cancellationToken);
        if (!exists)
        {
            db.UsuariosGruposRevision.Add(new DocumentoGrupoUsuario
            {
                GrupoId = groupId,
                UsuarioId = userId
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        return true;
    }

    public async Task<bool> RemoveReviewGroupMemberAsync(
        int actorId, int groupId, int userId, CancellationToken cancellationToken)
    {
        await RequirePermissionAsync(actorId, "documentos.grupos.editar", cancellationToken);
        var membership = await db.UsuariosGruposRevision.SingleOrDefaultAsync(
            x => x.GrupoId == groupId && x.UsuarioId == userId, cancellationToken);
        if (membership is null)
            return false;
        db.UsuariosGruposRevision.Remove(membership);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static ReviewGroupDto ToReviewGroupDto(DocumentoGrupoRevision group) =>
        new(group.Id, group.Nombre, group.Activo,
            group.Usuarios.OrderBy(x => x.UsuarioId).Select(x => x.UsuarioId).ToArray());

    private async Task RequirePermissionAsync(
        int userId, string permission, CancellationToken cancellationToken)
    {
        if (!await permissions.HasAsync(userId, permission, cancellationToken))
            throw new ForbiddenException();
    }

    private static string NormalizeRequiredName(string value, int maxLength, string errorMessage)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new BadRequestException(errorMessage);
        return normalized;
    }
}
