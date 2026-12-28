namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>Sección <c>EmailSettings</c> de appsettings: cuenta SMTP del servicio de envío de correos.</summary>
public sealed class EmailSettings
{
    public const string SectionName = "EmailSettings";

    /// <summary>Si es false (o falta <see cref="Host"/>), los correos solo se registran en el log.</summary>
    public bool Habilitado { get; set; }

    /// <summary>Servidor SMTP, p. ej. smtp.gmail.com o smtp.office365.com.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>465 = SSL implícito; 587 o 25 = STARTTLS (con <see cref="UsarSsl"/> en true).</summary>
    public int Puerto { get; set; } = 587;

    public bool UsarSsl { get; set; } = true;

    /// <summary>Usuario de autenticación SMTP; si se deja vacío se usa <see cref="CorreoRemitente"/>.</summary>
    public string Usuario { get; set; } = string.Empty;

    /// <summary>Contraseña SMTP (en Gmail/Office 365 con 2FA, una contraseña de aplicación).</summary>
    public string Contrasena { get; set; } = string.Empty;

    /// <summary>Dirección desde la que salen los correos.</summary>
    public string CorreoRemitente { get; set; } = string.Empty;

    public string NombreRemitente { get; set; } = "Respaldo Documental";

    /// <summary>URL base del frontend para construir los enlaces de los correos.</summary>
    public string UrlFrontend { get; set; } = "http://localhost:4200";

    /// <summary>
    /// Raíz del frontend, sin el segmento <c>/dashboard</c> si <see cref="UrlFrontend"/> lo trae.
    /// La usan las rutas fuera del panel (lector público <c>/blog/...</c> y <c>/auth/login</c>),
    /// que bajo <c>/dashboard</c> pasarían por el guard de sesión y mandarían al login.
    /// </summary>
    public string UrlFrontendRaiz()
    {
        var url = UrlFrontend.TrimEnd('/');
        const string dashboard = "/dashboard";
        return url.EndsWith(dashboard, StringComparison.OrdinalIgnoreCase)
            ? url[..^dashboard.Length]
            : url;
    }

    public int TiempoEsperaSegundos { get; set; } = 30;

    /// <summary>Cada cuánto revisa la bandeja de salida (<c>documentos.CorreosSalida</c>).</summary>
    public int IntervaloEnvioSegundos { get; set; } = 15;

    /// <summary>Intentos por correo antes de marcarlo como ERROR (espera creciente: 1, 5, 15, 60, 240 min).</summary>
    public int MaxIntentos { get; set; } = 5;

    /// <summary>Días que se conservan los correos ENVIADOS antes de borrarlos (0 = no borrar).</summary>
    public int DiasConservarEnviados { get; set; } = 90;

    /// <summary>Categorías cuya publicación se notifica a la audiencia (por defecto, todas).</summary>
    public string[] CategoriasNotificarPublicacion { get; set; } =
        ["BLOG", "CIRCULARES", "MANUALES", "PROCEDIMIENTOS", "POLITICAS", "CODIGOS", "REGLAMENTOS", "LINEAMIENTOS", "GUIAS", "PLANES", "PROGRAMAS"];

    public bool EstaConfigurado =>
        Habilitado && !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(CorreoRemitente);
}
