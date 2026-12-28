using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Core.Services;
using ApiRespaldoDocumental.Infrastructure.Auth;
using ApiRespaldoDocumental.Infrastructure.Repositories;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Identidad: JWT, autenticación, usuarios, refresh tokens, auditoría y fotos de perfil.</summary>
public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddJwtAuthentication(configuration);
        services.AddHttpContextAccessor();

        services.AddScoped<IAuditHelper, AuditHelper>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddSingleton<LoginAttemptLimiter>();
        services.AddSingleton<IUserAvatarStorage, LocalUserAvatarStorage>();

        return services;
    }
}
