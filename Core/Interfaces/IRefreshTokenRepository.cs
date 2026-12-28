using ApiRespaldoDocumental.Domain.Entities;

namespace ApiRespaldoDocumental.Core.Interfaces;

public interface IRefreshTokenRepository
{
    Task CreateAsync(RefreshToken token);
    Task<RefreshToken?> GetByTokenAsync(string token);
    Task RevokeAsync(string token);
    Task RevokeAllByUserAsync(int usuarioId);
}
