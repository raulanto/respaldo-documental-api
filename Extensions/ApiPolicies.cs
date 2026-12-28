namespace ApiRespaldoDocumental.Extensions;

/// <summary>Nombres de políticas registradas en el arranque y usadas por controladores y pipeline.</summary>
public static class ApiPolicies
{
    /// <summary>CORS: solo el frontend (<c>EmailSettings:UrlFrontend</c>) y los orígenes de <c>Cors:OrigenesPermitidos</c>.</summary>
    public const string CorsFrontend = "Frontend";

    /// <summary>Rate limiting de login y registro: 30 solicitudes por IP y minuto.</summary>
    public const string AuthPublic = "AuthPublic";

    /// <summary>Rate limiting de la lectura pública por enlace o invitación: 20 solicitudes por IP y minuto.</summary>
    public const string BlogSharedRead = "BlogSharedRead";
}
