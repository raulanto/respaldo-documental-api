using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Database;
using Dapper;

namespace ApiRespaldoDocumental.Infrastructure.Repositories;

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public RefreshTokenRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task CreateAsync(RefreshToken token)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            INSERT INTO autentificacion.RefreshTokens
                (Token, UsuarioId, Expiracion, Revocado, FechaCreacion)
            VALUES
                (@Token, @UsuarioId, @Expiracion, @Revocado, @FechaCreacion);
            """;

        await connection.ExecuteAsync(sql, token);
    }

    public async Task<RefreshToken?> GetByTokenAsync(string token)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            SELECT Id, Token, UsuarioId, Expiracion, Revocado, FechaCreacion
            FROM autentificacion.RefreshTokens
            WHERE Token = @Token;
            """;

        return await connection.QuerySingleOrDefaultAsync<RefreshToken>(sql, new { Token = token });
    }

    public async Task RevokeAsync(string token)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            UPDATE autentificacion.RefreshTokens
            SET Revocado = 1
            WHERE Token = @Token;
            """;

        await connection.ExecuteAsync(sql, new { Token = token });
    }

    public async Task RevokeAllByUserAsync(int usuarioId)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync();
        const string sql = """
            UPDATE autentificacion.RefreshTokens
            SET Revocado = 1
            WHERE UsuarioId = @UsuarioId AND Revocado = 0;
            """;

        await connection.ExecuteAsync(sql, new { UsuarioId = usuarioId });
    }
}
