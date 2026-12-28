using System.Net;

namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>
/// Plantilla HTML común de los correos, con el logo y la paleta del frontend
/// (<c>src/app/styles_theme-colors.scss</c>). Estilos en línea para compatibilidad con clientes de correo.
/// </summary>
internal static class EmailTemplates
{
    /// <summary>Content-ID del logo; <see cref="SmtpEmailSender"/> lo adjunta embebido si el HTML lo usa.</summary>
    public const string LogoContentId = "logo-fincrece";

    // Paleta del tema del frontend (tonos de las paletas primaria y secundaria).
    public const string Primary = "#385D96";        // primary 40: botones y enlaces
    public const string PrimaryDark = "#1F3A74";    // primary 30: azul del logo, franja superior
    public const string Heading = "#00142E";        // primary 10: títulos
    public const string Text = "#1E3048";           // secondary 20: texto
    public const string Muted = "#617697";          // secondary 50: notas
    public const string Surface = "#EAF0FA";        // secondary 95: fondo de página y recuadros
    public const string Border = "#D5E2F5";         // secondary 90: bordes y separadores

    /// <summary>Estilo de un recuadro destacado (credenciales, código de acceso).</summary>
    public const string HighlightBoxStyle =
        $"margin:16px 0;background:{Surface};border-left:4px solid {Primary};border-radius:6px;padding:12px 16px;font-size:14px";

    /// <summary>Estilo de un párrafo de nota secundaria.</summary>
    public const string NoteStyle = $"font-size:13px;color:{Muted}";

    public static string Invitation(
        string blogTitle, string? inviterName, string readUrl, DateTime? expiresAtUtc,
        string? accessCode = null, int? maxReads = null,
        string heading = "Te invitaron a consultar un documento",
        string verb = "consultar", string buttonText = "Ver documento")
    {
        var code = accessCode is null
            ? string.Empty
            : $"""
              <p style="margin:20px 0 6px">Al abrirlo se te pedirá este código de acceso:</p>
              <div style="{HighlightBoxStyle};font-size:22px;font-weight:700;letter-spacing:3px;color:{Heading};font-family:Consolas,'Courier New',monospace">{WebUtility.HtmlEncode(accessCode)}</div>
              <p style="{NoteStyle}">No compartas este código: junto con el enlace, da acceso al documento.</p>
              """;
        var reads = maxReads is null
            ? string.Empty
            : $"<p style=\"{NoteStyle}\">Puedes abrir el documento hasta {maxReads.Value} {(maxReads.Value == 1 ? "vez" : "veces")}.</p>";
        var from = string.IsNullOrWhiteSpace(inviterName)
            ? "Recibiste"
            : $"<strong>{WebUtility.HtmlEncode(inviterName)}</strong> te envió";
        var expiry = expiresAtUtc is null
            ? string.Empty
            : $"<p style=\"{NoteStyle}\">La invitación vence el {expiresAtUtc.Value:dd/MM/yyyy HH:mm} (UTC).</p>";
        return Layout(
            heading,
            $"""
            <p>{from} una invitación para {verb} <strong>{WebUtility.HtmlEncode(blogTitle)}</strong>.</p>
            <p>Puedes abrirlo directamente desde el botón; no necesitas entrar al panel.</p>
            {code}
            {reads}
            {expiry}
            """,
            buttonText,
            readUrl);
    }

    /// <param name="bodyHtml">HTML ya escapado por quien llama.</param>
    public static string Layout(string heading, string bodyHtml, string? buttonText, string? buttonUrl)
    {
        var button = buttonText is null || buttonUrl is null
            ? string.Empty
            : $"""
              <table role="presentation" cellspacing="0" cellpadding="0" style="margin:28px 0 8px">
                <tr><td style="border-radius:8px;background:{Primary}">
                  <a href="{WebUtility.HtmlEncode(buttonUrl)}"
                     style="display:inline-block;padding:12px 26px;border-radius:8px;background:{Primary};color:#ffffff;text-decoration:none;font-weight:600;font-size:15px">
                    {WebUtility.HtmlEncode(buttonText)}
                  </a>
                </td></tr>
              </table>
              <p style="font-size:12px;color:{Muted};margin:0;word-break:break-all">Si el botón no funciona, copia este enlace:<br>
                <a href="{WebUtility.HtmlEncode(buttonUrl)}" style="color:{Primary}">{WebUtility.HtmlEncode(buttonUrl)}</a></p>
              """;

        return $"""
            <!DOCTYPE html>
            <html lang="es">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta name="color-scheme" content="light">
              <title>{WebUtility.HtmlEncode(heading)}</title>
            </head>
            <body style="margin:0;padding:0;background:{Surface};font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:{Text}">
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:{Surface}">
                <tr><td align="center" style="padding:28px 12px">
                  <table role="presentation" width="600" cellspacing="0" cellpadding="0"
                         style="width:100%;max-width:600px;background:#ffffff;border:1px solid {Border};border-radius:12px;overflow:hidden">
                    <tr><td style="height:6px;line-height:6px;font-size:0;background:{PrimaryDark}">&nbsp;</td></tr>
                    <tr><td align="center" style="padding:24px 32px 18px;border-bottom:1px solid {Border}">
                      <img src="cid:{LogoContentId}" width="140" alt="Fincrece"
                           style="display:block;width:140px;max-width:140px;height:auto;border:0">
                    </td></tr>
                    <tr><td style="padding:28px 32px 32px">
                      <h1 style="font-size:21px;line-height:1.3;margin:0 0 16px;color:{Heading};font-weight:700">{WebUtility.HtmlEncode(heading)}</h1>
                      <div style="font-size:15px;line-height:1.6;color:{Text}">{bodyHtml}</div>
                      {button}
                    </td></tr>
                    <tr><td style="padding:16px 32px;background:{Surface};border-top:1px solid {Border}">
                      <p style="font-size:12px;line-height:1.5;color:{Muted};margin:0">
                        <strong style="color:{PrimaryDark}">Fincrece · Respaldo Documental</strong><br>
                        Este es un mensaje automático; no respondas a este correo.
                      </p>
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    /// <summary>Logo embebido en el ensamblado (<c>Resources/Email/logo-fincrece.png</c>); null si no está.</summary>
    public static byte[]? LogoPng => logo.Value;

    private static readonly Lazy<byte[]?> logo = new(() =>
    {
        using var stream = typeof(EmailTemplates).Assembly.GetManifestResourceStream("ApiRespaldoDocumental.EmailLogo.png");
        if (stream is null)
            return null;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    });
}
