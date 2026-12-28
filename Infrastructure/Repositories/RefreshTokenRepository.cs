using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Repositories;

public sealed class RefreshTokenRepository(BlogDbContext db) : IRefreshTokenRepository
{
    public async Task CreateAsync(RefreshToken token)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();
    }

    public Task<RefreshToken?> GetByTokenAsync(string token) =>
        db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(x => x.Token == token);

    public async Task RevokeAsync(string token)
    {
        await db.RefreshTokens
            .Where(x => x.Token == token)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Revocado, true));
    }

    public async Task RevokeAllByUserAsync(int usuarioId)
    {
        await db.RefreshTokens
            .Where(x => x.UsuarioId == usuarioId && !x.Revocado)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Revocado, true));
    }
}
