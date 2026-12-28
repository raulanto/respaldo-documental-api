using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class BlogPermissionService(BlogDbContext db) : IBlogPermissionService
{
    public Task<bool> HasAsync(int userId, string permission, CancellationToken cancellationToken) =>
        db.Usuarios.AsNoTracking().AnyAsync(
            user => user.Id == userId && user.Activo &&
                    user.UsuariosRoles.Any(userRole =>
                        userRole.Rol.Activo &&
                        userRole.Rol.RolesPermisos.Any(rolePermission =>
                            rolePermission.Permiso.Nombre == permission)),
            cancellationToken);

    public async Task<bool> IsAuthorOrHasAsync(
        long blogId, int userId, string permission, CancellationToken cancellationToken) =>
        await db.Blogs.AsNoTracking().AnyAsync(
            blog => blog.Id == blogId && blog.CreadoPorId == userId && blog.EliminadoEn == null,
            cancellationToken) ||
        await HasAsync(userId, permission, cancellationToken);
}
