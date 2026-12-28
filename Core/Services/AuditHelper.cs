using System.Text.Json;
using System.Security.Claims;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using ApiRespaldoDocumental.Core.Interfaces;

namespace ApiRespaldoDocumental.Core.Services;

public class AuditHelper : IAuditHelper
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IBlogDbContext _db;

    public AuditHelper(IHttpContextAccessor httpContextAccessor, IBlogDbContext db)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
    }

    public async Task ExecuteWithAuditAsync(string entidad, string id, string operacion,
        object? anterior, object? nuevo,
        Func<Task> action)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var userName = user?.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value
                      ?? user?.FindFirst(ClaimTypes.Name)?.Value
                      ?? "Sistema/Anonimo";

        await action();

        var data = JsonSerializer.Serialize(new
        {
            EventType = operacion,
            CustomFields = new
            {
                Entidad = entidad,
                EntidadId = id,
                Usuario = userName,
                ValoresAnteriores = anterior,
                ValoresNuevos = nuevo
            }
        });
        _db.AuditoriaRegistros.Add(new AuditEntry
        {
            Entidad = entidad,
            EntidadId = id,
            Operacion = operacion,
            Data = data,
            UsuarioResponsable = userName,
            FechaEvento = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}