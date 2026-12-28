using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Infrastructure.Database;
using Dapper;

namespace ApiRespaldoDocumental.Infrastructure.Administration;

public sealed class AdministrationRepository(IDbConnectionFactory connectionFactory)
    : IAdministrationRepository
{
    public async Task<bool> HasPermissionAsync(int userId, string permission, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM autentificacion.Usuarios u
                INNER JOIN autentificacion.Usuarios_Roles ur ON ur.UsuarioId = u.Id
                INNER JOIN autentificacion.Roles r ON r.Id = ur.RolId AND r.Activo = 1
                INNER JOIN autentificacion.Roles_Permisos rp ON rp.RolId = r.Id
                INNER JOIN autentificacion.Permisos p ON p.Id = rp.PermisoId
                WHERE u.Id = @UserId AND u.Activo = 1 AND p.Nombre = @Permission
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql, new { UserId = userId, Permission = permission }, cancellationToken: cancellationToken));
    }

    public async Task<bool> ValidateOrganizationAsync(int? areaId, int? cargoId, CancellationToken cancellationToken)
    {
        if (cargoId.HasValue && !areaId.HasValue)
        {
            return false;
        }

        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN
                (@AreaId IS NULL OR EXISTS (
                    SELECT 1 FROM autentificacion.Areas
                    WHERE Id = @AreaId AND Activo = 1
                ))
                AND (@CargoId IS NULL OR EXISTS (
                    SELECT 1 FROM autentificacion.Cargos
                    WHERE Id = @CargoId AND AreaId = @AreaId AND Activo = 1
                ))
            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql, new { AreaId = areaId, CargoId = cargoId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> AreaNameExistsAsync(string name, int? exceptId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM autentificacion.Areas
                WHERE Nombre = @Name AND (@ExceptId IS NULL OR Id <> @ExceptId)
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql, new { Name = name, ExceptId = exceptId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> CargoNameExistsAsync(
        int areaId, string name, int? exceptId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM autentificacion.Cargos
                WHERE AreaId = @AreaId AND Nombre = @Name AND (@ExceptId IS NULL OR Id <> @ExceptId)
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql, new { AreaId = areaId, Name = name, ExceptId = exceptId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> RoleNameExistsAsync(string name, int? exceptId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM autentificacion.Roles
                WHERE Nombre = @Name AND (@ExceptId IS NULL OR Id <> @ExceptId)
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql, new { Name = name, ExceptId = exceptId }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<AreaDto>> GetAreasAsync(CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Nombre, Descripcion, Activo
            FROM autentificacion.Areas
            WHERE Activo = 1
            ORDER BY Nombre;
            """;
        var rows = await connection.QueryAsync<AreaDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<AreaDto?> GetAreaAsync(int id, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Nombre, Descripcion, Activo
            FROM autentificacion.Areas
            WHERE Id = @Id;
            """;
        return await connection.QuerySingleOrDefaultAsync<AreaDto>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<int> CreateAreaAsync(CreateAreaRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            INSERT INTO autentificacion.Areas (Nombre, Descripcion, Activo)
            OUTPUT INSERTED.Id
            VALUES (@Nombre, @Descripcion, 1);
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { Nombre = request.Nombre.Trim(), Descripcion = Normalize(request.Descripcion) },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> UpdateAreaAsync(int id, UpdateAreaRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        using var transaction = connection.BeginTransaction();
        const string sql = """
            UPDATE autentificacion.Areas
            SET Nombre = @Nombre, Descripcion = @Descripcion, Activo = @Activo
            WHERE Id = @Id;
            """;
        var parameters = new
        {
            Id = id,
            Nombre = request.Nombre.Trim(),
            Descripcion = Normalize(request.Descripcion),
            request.Activo
        };
        var updated = await connection.ExecuteAsync(new CommandDefinition(
            sql, parameters, transaction, cancellationToken: cancellationToken));
        if (updated == 1)
        {
            const string syncLegacyNamesSql = """
                UPDATE autentificacion.Usuarios SET Area = @Nombre WHERE AreaId = @Id;
                UPDATE documentos.Blogs SET AreaDestino = @Nombre WHERE AreaDestinoId = @Id;
                """;
            await connection.ExecuteAsync(new CommandDefinition(
                syncLegacyNamesSql, parameters, transaction, cancellationToken: cancellationToken));
        }
        transaction.Commit();
        return updated == 1;
    }

    public async Task<bool> DeactivateAreaAsync(int id, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = "UPDATE autentificacion.Areas SET Activo = 0 WHERE Id = @Id AND Activo = 1;";
        return await connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id },
            cancellationToken: cancellationToken)) == 1;
    }

    public async Task<IReadOnlyList<CargoDto>> GetCargosAsync(int areaId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT c.Id, c.AreaId, c.Nombre, c.Descripcion, c.Activo
            FROM autentificacion.Cargos c
            INNER JOIN autentificacion.Areas a ON a.Id = c.AreaId AND a.Activo = 1
            WHERE c.AreaId = @AreaId AND c.Activo = 1
            ORDER BY c.Nombre;
            """;
        var rows = await connection.QueryAsync<CargoDto>(
            new CommandDefinition(sql, new { AreaId = areaId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<CargoDto?> GetCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, AreaId, Nombre, Descripcion, Activo
            FROM autentificacion.Cargos
            WHERE AreaId = @AreaId AND Id = @CargoId;
            """;
        return await connection.QuerySingleOrDefaultAsync<CargoDto>(
            new CommandDefinition(sql, new { AreaId = areaId, CargoId = cargoId }, cancellationToken: cancellationToken));
    }

    public async Task<int> CreateCargoAsync(int areaId, CreateCargoRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            INSERT INTO autentificacion.Cargos (AreaId, Nombre, Descripcion, Activo)
            OUTPUT INSERTED.Id
            VALUES (@AreaId, @Nombre, @Descripcion, 1);
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { AreaId = areaId, Nombre = request.Nombre.Trim(), Descripcion = Normalize(request.Descripcion) },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> UpdateCargoAsync(
        int areaId, int cargoId, UpdateCargoRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        using var transaction = connection.BeginTransaction();
        const string sql = """
            UPDATE autentificacion.Cargos
            SET Nombre = @Nombre, Descripcion = @Descripcion, Activo = @Activo
            WHERE AreaId = @AreaId AND Id = @CargoId;
            """;
        var parameters = new
        {
            AreaId = areaId,
            CargoId = cargoId,
            Nombre = request.Nombre.Trim(),
            Descripcion = Normalize(request.Descripcion),
            request.Activo
        };
        var updated = await connection.ExecuteAsync(new CommandDefinition(
            sql, parameters, transaction, cancellationToken: cancellationToken));
        if (updated == 1)
        {
            const string syncLegacyNamesSql = """
                UPDATE autentificacion.Usuarios SET Cargo = @Nombre WHERE CargoId = @CargoId;
                UPDATE documentos.Blogs SET CargoDestino = @Nombre WHERE CargoDestinoId = @CargoId;
                """;
            await connection.ExecuteAsync(new CommandDefinition(
                syncLegacyNamesSql, parameters, transaction, cancellationToken: cancellationToken));
        }
        transaction.Commit();
        return updated == 1;
    }

    public async Task<bool> DeactivateCargoAsync(int areaId, int cargoId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            UPDATE autentificacion.Cargos
            SET Activo = 0
            WHERE AreaId = @AreaId AND Id = @CargoId AND Activo = 1;
            """;
        return await connection.ExecuteAsync(new CommandDefinition(sql,
            new { AreaId = areaId, CargoId = cargoId }, cancellationToken: cancellationToken)) == 1;
    }

    public async Task<IReadOnlyList<UserRoleDto>> GetUserRolesAsync(int userId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT r.Id, r.Nombre, r.Activo
            FROM autentificacion.Usuarios_Roles ur
            INNER JOIN autentificacion.Roles r ON r.Id = ur.RolId
            WHERE ur.UsuarioId = @UserId
            ORDER BY r.Nombre;
            """;
        var rows = await connection.QueryAsync<UserRoleDto>(
            new CommandDefinition(sql, new { UserId = userId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<bool> AddUserRoleAsync(int userId, int roleId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            IF NOT EXISTS (
                SELECT 1 FROM autentificacion.Usuarios_Roles
                WHERE UsuarioId = @UserId AND RolId = @RoleId
            )
                INSERT INTO autentificacion.Usuarios_Roles (UsuarioId, RolId)
                SELECT @UserId, @RoleId
                WHERE EXISTS (SELECT 1 FROM autentificacion.Usuarios WHERE Id = @UserId AND Activo = 1)
                  AND EXISTS (SELECT 1 FROM autentificacion.Roles WHERE Id = @RoleId AND Activo = 1);

            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM autentificacion.Usuarios_Roles
                WHERE UsuarioId = @UserId AND RolId = @RoleId
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql,
            new { UserId = userId, RoleId = roleId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> RemoveUserRoleAsync(int userId, int roleId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            DELETE FROM autentificacion.Usuarios_Roles
            WHERE UsuarioId = @UserId AND RolId = @RoleId;
            """;
        return await connection.ExecuteAsync(new CommandDefinition(sql,
            new { UserId = userId, RoleId = roleId }, cancellationToken: cancellationToken)) == 1;
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Nombre, Descripcion, Activo
            FROM autentificacion.Roles
            ORDER BY Nombre;
            """;
        var rows = await connection.QueryAsync<RoleDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<RoleDto?> GetRoleAsync(int id, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Nombre, Descripcion, Activo
            FROM autentificacion.Roles
            WHERE Id = @Id;
            """;
        return await connection.QuerySingleOrDefaultAsync<RoleDto>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<int> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            INSERT INTO autentificacion.Roles (Nombre, Descripcion, Activo)
            OUTPUT INSERTED.Id
            VALUES (@Nombre, @Descripcion, 1);
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql,
            new { Nombre = request.Nombre.Trim(), Descripcion = Normalize(request.Descripcion) },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> UpdateRoleAsync(int id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            UPDATE autentificacion.Roles
            SET Nombre = @Nombre, Descripcion = @Descripcion, Activo = @Activo
            WHERE Id = @Id;
            """;
        return await connection.ExecuteAsync(new CommandDefinition(sql,
            new { Id = id, Nombre = request.Nombre.Trim(), Descripcion = Normalize(request.Descripcion), request.Activo },
            cancellationToken: cancellationToken)) == 1;
    }

    public async Task<bool> DeactivateRoleAsync(int id, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = "UPDATE autentificacion.Roles SET Activo = 0 WHERE Id = @Id AND Activo = 1;";
        return await connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id },
            cancellationToken: cancellationToken)) == 1;
    }

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Nombre, Descripcion
            FROM autentificacion.Permisos
            ORDER BY Nombre;
            """;
        var rows = await connection.QueryAsync<PermissionDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<PermissionDto>?> GetRolePermissionsAsync(
        int roleId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT p.Id, p.Nombre, p.Descripcion
            FROM autentificacion.Roles_Permisos rp
            INNER JOIN autentificacion.Permisos p ON p.Id = rp.PermisoId
            WHERE rp.RolId = @RoleId
            ORDER BY p.Nombre;
            """;
        var rows = await connection.QueryAsync<PermissionDto>(
            new CommandDefinition(sql, new { RoleId = roleId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<bool> AddRolePermissionAsync(
        int roleId, int permissionId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            IF NOT EXISTS (
                SELECT 1 FROM autentificacion.Roles_Permisos
                WHERE RolId = @RoleId AND PermisoId = @PermissionId
            )
                INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
                SELECT @RoleId, @PermissionId
                WHERE EXISTS (SELECT 1 FROM autentificacion.Roles WHERE Id = @RoleId)
                  AND EXISTS (SELECT 1 FROM autentificacion.Permisos WHERE Id = @PermissionId);

            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM autentificacion.Roles_Permisos
                WHERE RolId = @RoleId AND PermisoId = @PermissionId
            ) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END;
            """;
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql,
            new { RoleId = roleId, PermissionId = permissionId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> RemoveRolePermissionAsync(
        int roleId, int permissionId, CancellationToken cancellationToken)
    {
        using var connection = await connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            DELETE FROM autentificacion.Roles_Permisos
            WHERE RolId = @RoleId AND PermisoId = @PermissionId;
            """;
        return await connection.ExecuteAsync(new CommandDefinition(sql,
            new { RoleId = roleId, PermissionId = permissionId }, cancellationToken: cancellationToken)) == 1;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
