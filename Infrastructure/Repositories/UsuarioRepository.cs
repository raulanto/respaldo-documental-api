// Infrastructure/Repositories/UsuarioRepository.cs
using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Database;
using ApiRespaldoDocumental.Core.Services;
using Dapper;

namespace ApiRespaldoDocumental.Infrastructure.Repositories;

public class UsuarioRepository : IUsuarioRepository
{
    private const string UserSelect = """
        SELECT u.Id, u.NombreUsuario, u.Correo, u.PasswordHash, u.Activo, u.FechaCreacion,
               u.AreaId, a.Nombre AS AreaNombre, u.CargoId, c.Nombre AS CargoNombre, u.FotoPerfilRuta
        FROM autentificacion.Usuarios u
        LEFT JOIN autentificacion.Areas a ON a.Id = u.AreaId
        LEFT JOIN autentificacion.Cargos c ON c.Id = u.CargoId
        """;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IAuditHelper _auditHelper;

    public UsuarioRepository(IDbConnectionFactory connectionFactory, IAuditHelper auditHelper)
    {
        _connectionFactory = connectionFactory;
        _auditHelper = auditHelper;
    }

    public async Task<Usuario?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<Usuario>(
            new CommandDefinition(UserSelect + " WHERE u.Id = @Id;",
                new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<Usuario?> GetByTokenAsync(string usernameOrEmail)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<Usuario>(
            UserSelect + " WHERE u.Correo = @UserOrEmail OR u.NombreUsuario = @UserOrEmail;",
            new { UserOrEmail = usernameOrEmail });
    }

    public async Task<Usuario?> GetByUsernameAsync(
        string username, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<Usuario>(
            new CommandDefinition(UserSelect + " WHERE u.NombreUsuario = @Username;",
                new { Username = username }, cancellationToken: cancellationToken));
    }

    public async Task<Usuario?> GetByEmailAsync(
        string email, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<Usuario>(
            new CommandDefinition(UserSelect + " WHERE u.Correo = @Email;",
                new { Email = email }, cancellationToken: cancellationToken));
    }

    public async Task<int> CreateAsync(
        Usuario usuario, CancellationToken cancellationToken = default)
    {
        int newId = 0;
        await _auditHelper.ExecuteWithAuditAsync(
            "Usuario",
            "0",
            "CREATE",
            null,
            usuario,
            async () =>
            {
                using var connection = await _connectionFactory.CreateOpenConnectionAsync();
                var sql = @"
                    INSERT INTO autentificacion.Usuarios 
                    (NombreUsuario, Correo, PasswordHash, Activo, FechaCreacion, AreaId, CargoId, Area, Cargo)
                    OUTPUT INSERTED.Id
                    VALUES (@NombreUsuario, @Correo, @PasswordHash, @Activo, @FechaCreacion, @AreaId, @CargoId,
                        (SELECT Nombre FROM autentificacion.Areas WHERE Id = @AreaId),
                        (SELECT Nombre FROM autentificacion.Cargos WHERE Id = @CargoId));";

                newId = await connection.ExecuteScalarAsync<int>(
                    new CommandDefinition(sql, usuario, cancellationToken: cancellationToken));
            });
        return newId;
    }

    public async Task<bool> UpdateAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        var estadoAnterior = await GetByIdAsync(usuario.Id, cancellationToken);
        int result = 0;

        await _auditHelper.ExecuteWithAuditAsync(
            "Usuario",
            usuario.Id.ToString(),
            "UPDATE",
            estadoAnterior,
            usuario,
            async () =>
            {
                using var connection = await _connectionFactory.CreateOpenConnectionAsync();
                var sql = @"
                    UPDATE autentificacion.Usuarios 
                    SET NombreUsuario = @NombreUsuario, 
                        Correo = @Correo, 
                        PasswordHash = @PasswordHash, 
                        Activo = @Activo,
                        AreaId = @AreaId,
                        CargoId = @CargoId,
                        Area = (SELECT Nombre FROM autentificacion.Areas WHERE Id = @AreaId),
                        Cargo = (SELECT Nombre FROM autentificacion.Cargos WHERE Id = @CargoId)
                    WHERE Id = @Id";

                result = await connection.ExecuteAsync(new CommandDefinition(sql, usuario, cancellationToken: cancellationToken));
            });

        return result > 0;
    }

    public async Task<bool> UpdateFotoPerfilAsync(
        int id, string? fotoPerfilRuta, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        var result = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE autentificacion.Usuarios SET FotoPerfilRuta = @FotoPerfilRuta WHERE Id = @Id;",
            new { Id = id, FotoPerfilRuta = fotoPerfilRuta }, cancellationToken: cancellationToken));
        return result > 0;
    }

    public async Task<IEnumerable<Usuario>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        return await connection.QueryAsync<Usuario>(
            new CommandDefinition(UserSelect + ";", cancellationToken: cancellationToken));
    }

    public async Task<IEnumerable<string>> GetUserPermissionsAsync(
        int usuarioId, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        var sql = @"
            SELECT DISTINCT p.Nombre
            FROM autentificacion.Usuarios u
            JOIN autentificacion.Usuarios_Roles ur ON u.Id = ur.UsuarioId
            JOIN autentificacion.Roles r ON r.Id = ur.RolId AND r.Activo = 1
            JOIN autentificacion.Roles_Permisos rp ON ur.RolId = rp.RolId
            JOIN autentificacion.Permisos p ON rp.PermisoId = p.Id
            WHERE u.Id = @UsuarioId AND u.Activo = 1;";

        return await connection.QueryAsync<string>(
            new CommandDefinition(sql, new { UsuarioId = usuarioId }, cancellationToken: cancellationToken));
    }

    public async Task<IEnumerable<string>> GetUserRolesAsync(
        int usuarioId, CancellationToken cancellationToken = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        var sql = @"
            SELECT r.Nombre
            FROM autentificacion.Usuarios u
            JOIN autentificacion.Usuarios_Roles ur ON u.Id = ur.UsuarioId
            JOIN autentificacion.Roles r ON ur.RolId = r.Id AND r.Activo = 1
            WHERE u.Id = @UsuarioId AND u.Activo = 1;";

        return await connection.QueryAsync<string>(
            new CommandDefinition(sql, new { UsuarioId = usuarioId }, cancellationToken: cancellationToken));
    }
}
