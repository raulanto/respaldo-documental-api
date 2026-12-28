namespace ApiRespaldoDocumental.Extensions;

/// <summary>Nombres de políticas registradas en el arranque y usadas por controladores y pipeline.</summary>
public static class ApiPolicies
{
    /// <summary>CORS: cualquier origen, método y encabezado (ver deuda técnica en AGENTS.md).</summary>
    public const string CorsAllowAll = "AllowAll";

    /// <summary>Rate limiting de la lectura pública por enlace o invitación: 20 solicitudes por IP y minuto.</summary>
    public const string BlogSharedRead = "BlogSharedRead";
}
