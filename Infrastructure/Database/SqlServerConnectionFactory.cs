using System.Data;
using Microsoft.Data.SqlClient;

namespace ApiRespaldoDocumental.Infrastructure.Database;

public class SqlServerConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlServerConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "ConnectionString 'DefaultConnection' no encontrada.");
    }

    public IDbConnection CreateConnection()
        => new SqlConnection(_connectionString);

    public async Task<IDbConnection> CreateOpenConnectionAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }
}