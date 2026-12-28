// Infrastructure/Database/IDbConnectionFactory.cs
using System.Data;

namespace ApiRespaldoDocumental.Infrastructure.Database;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
    Task<IDbConnection> CreateOpenConnectionAsync();
}