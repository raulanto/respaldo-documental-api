using ApiRespaldoDocumental.Domain.Blogs;

namespace ApiRespaldoDocumental.Domain.Notifications;

/// <summary>Eventos del flujo documental que generan correos.</summary>
public static class EmailNotificationTypes
{
    /// <summary>Se publicó un documento de una categoría de <c>EmailSettings:CategoriasNotificarPublicacion</c>. Destinatarios: su audiencia.</summary>
    public const string Published = "PUBLICADO";

    /// <summary>Se envió una versión a revisión. Destinatarios: los revisores asignados.</summary>
    public const string InReview = "EN_REVISION";

    /// <summary>Todos los revisores validaron la versión. Destinatarios: autor y quien envió la versión.</summary>
    public const string Validated = "VALIDADO";
}

public static class EmailNotificationStates
{
    public const string Pending = "PENDIENTE";
    public const string Processed = "PROCESADA";
    public const string Failed = "ERROR";
}

public static class OutgoingEmailStates
{
    public const string Pending = "PENDIENTE";
    public const string Sent = "ENVIADO";
    public const string Failed = "ERROR";
}

/// <summary>Evento pendiente de convertir en correos (<c>documentos.NotificacionesCorreo</c>).</summary>
public class NotificacionCorreo
{
    public long Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public long BlogId { get; set; }
    public Blog Blog { get; set; } = null!;
    public long? VersionId { get; set; }
    public BlogVersion? Version { get; set; }
    public string Estado { get; set; } = EmailNotificationStates.Pending;
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? ProcesadoEn { get; set; }
}

/// <summary>Correo individual en la bandeja de salida (<c>documentos.CorreosSalida</c>).</summary>
public class CorreoSalida
{
    public long Id { get; set; }
    public long? NotificacionId { get; set; }
    public NotificacionCorreo? Notificacion { get; set; }
    public string Destinatario { get; set; } = string.Empty;
    public string? NombreDestinatario { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public string CuerpoHtml { get; set; } = string.Empty;
    public string Estado { get; set; } = OutgoingEmailStates.Pending;
    public int Intentos { get; set; }
    public DateTime? ProximoIntentoEn { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? EnviadoEn { get; set; }
}
