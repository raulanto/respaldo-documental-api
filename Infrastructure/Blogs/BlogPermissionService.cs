using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Dapper;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class BlogPermissionService(IDbConnectionFactory connectionFactory) : IBlogPermissionService
{
    public async Task<bool> HasAsync(int userId, string permission, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS
            (
                SELECT 1
                FROM autentificacion.Usuarios_Roles ur
                INNER JOIN autentificacion.Usuarios u ON u.Id = ur.UsuarioId AND u.Activo = 1
                INNER JOIN autentificacion.Roles r ON r.Id = ur.RolId AND r.Activo = 1
                INNER JOIN autentificacion.Roles_Permisos rp ON rp.RolId = ur.RolId
                INNER JOIN autentificacion.Permisos p ON p.Id = rp.PermisoId
                WHERE ur.UsuarioId = @UserId AND p.Nombre = @Permission
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { UserId = userId, Permission = permission }, cancellationToken: cancellationToken));
    }

    public async Task<bool> IsAuthorOrHasAsync(long blogId, int userId, string permission, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS
            (
                SELECT 1 FROM documentos.Blogs
                WHERE Id = @BlogId AND CreadoPorId = @UserId AND EliminadoEn IS NULL
            ) OR EXISTS
            (
                SELECT 1
                FROM autentificacion.Usuarios_Roles ur
                INNER JOIN autentificacion.Usuarios u ON u.Id = ur.UsuarioId AND u.Activo = 1
                INNER JOIN autentificacion.Roles r ON r.Id = ur.RolId AND r.Activo = 1
                INNER JOIN autentificacion.Roles_Permisos rp ON rp.RolId = ur.RolId
                INNER JOIN autentificacion.Permisos p ON p.Id = rp.PermisoId
                WHERE ur.UsuarioId = @UserId AND p.Nombre = @Permission
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { BlogId = blogId, UserId = userId, Permission = permission }, cancellationToken: cancellationToken));
    }
}
