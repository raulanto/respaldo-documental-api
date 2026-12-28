using Microsoft.Extensions.Caching.Memory;

namespace ApiRespaldoDocumental.Infrastructure.Auth;

/// <summary>
/// Frena la prueba de contraseñas: hasta 5 intentos fallidos por cuenta e IP cada 15 minutos. Incluir la IP
/// evita que alguien bloquee desde otro equipo la cuenta de un usuario. Los contadores viven en memoria.
/// </summary>
public sealed class LoginAttemptLimiter(IMemoryCache cache)
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly Lock _lock = new();

    /// <summary>
    /// Cuenta el intento antes de comprobar la contraseña, para que varias solicitudes simultáneas no superen el límite.
    /// </summary>
    public void Register(string account, string? ip)
    {
        lock (_lock)
        {
            var attempts = cache.GetOrCreate(Key(account, ip), entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = Window;
                return new Counter();
            })!;
            if (attempts.Value >= MaxAttempts)
                throw new TooManyRequestsException(
                    "Demasiados intentos fallidos. Espera 15 minutos antes de volver a intentarlo.");
            attempts.Value++;
        }
    }

    /// <summary>Reinicia el contador tras un inicio de sesión correcto.</summary>
    public void Reset(string account, string? ip) => cache.Remove(Key(account, ip));

    private static string Key(string account, string? ip) => $"login-attempts:{account}:{ip}";

    private sealed class Counter
    {
        public int Value { get; set; }
    }
}
