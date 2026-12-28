using ApiRespaldoDocumental.Application.Notifications;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>
/// Envío SMTP con MailKit usando la cuenta de <see cref="EmailSettings"/>.
/// Soporta el puerto 465 (SSL implícito) y 587/25 (STARTTLS); System.Net.Mail no soporta el 465.
/// </summary>
public sealed class SmtpEmailSender(IOptionsMonitor<EmailSettings> options) : IEmailSender
{
    public bool IsConfigured => options.CurrentValue.EstaConfigurado;

    public async Task SendBatchAsync(
        IReadOnlyList<EmailMessage> messages,
        Func<int, Exception?, Task> onResult,
        CancellationToken cancellationToken)
    {
        if (messages.Count == 0)
            return;

        var settings = options.CurrentValue;
        if (!settings.EstaConfigurado)
            throw new InvalidOperationException("EmailSettings no está habilitado o le faltan Host/CorreoRemitente.");

        using var client = new SmtpClient { Timeout = settings.TiempoEsperaSegundos * 1000 };
        var from = new MailboxAddress(settings.NombreRemitente, settings.CorreoRemitente);

        try
        {
            for (var index = 0; index < messages.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var message = messages[index];
                Exception? error = null;
                try
                {
                    // Conecta (o reconecta si el servidor cerró la sesión a mitad del lote).
                    if (!client.IsConnected)
                        await ConnectAsync(client, settings, cancellationToken);

                    var mime = new MimeMessage();
                    mime.From.Add(from);
                    mime.To.Add(new MailboxAddress(message.ToName ?? string.Empty, message.To));
                    mime.Subject = message.Subject;
                    mime.Body = BuildBody(message.HtmlBody);
                    await client.SendAsync(new MailKit.SendRequest(mime), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    error = exception;
                }

                await onResult(index, error);
            }
        }
        finally
        {
            if (client.IsConnected)
                await client.DisconnectAsync(true, CancellationToken.None);
        }
    }

    /// <summary>
    /// Cuerpo HTML; si usa <c>cid:logo-fincrece</c>, adjunta el logo como recurso embebido
    /// (se ve sin depender de que el frontend sea accesible desde internet).
    /// </summary>
    private static MimeEntity BuildBody(string html)
    {
        var builder = new BodyBuilder { HtmlBody = html };
        if (EmailTemplates.LogoPng is { } logo &&
            html.Contains($"cid:{EmailTemplates.LogoContentId}", StringComparison.Ordinal))
        {
            var resource = builder.LinkedResources.Add("logo-fincrece.png", logo, new ContentType("image", "png"));
            resource.ContentId = EmailTemplates.LogoContentId;
        }
        return builder.ToMessageBody();
    }

    private static async Task ConnectAsync(SmtpClient client, EmailSettings settings, CancellationToken cancellationToken)
    {
        var security = !settings.UsarSsl
            ? SecureSocketOptions.StartTlsWhenAvailable
            : settings.Puerto == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;

        await client.ConnectAsync(settings.Host, settings.Puerto, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.Contrasena))
        {
            var user = string.IsNullOrWhiteSpace(settings.Usuario) ? settings.CorreoRemitente : settings.Usuario;
            await client.AuthenticateAsync(user, settings.Contrasena, cancellationToken);
        }
    }
}
