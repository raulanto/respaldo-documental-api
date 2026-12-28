using System.Net;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.Extensions.Options;

namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>
/// Encola en <c>documentos.CorreosSalida</c> los correos de cuenta: alta de usuario y cambio de contraseña
/// hecho por un administrador. Los envía <see cref="EmailOutboxWorker"/>, que vacía el cuerpo al enviarlos
/// para que la contraseña no quede guardada en la base.
/// </summary>
public sealed class AccountEmailService(
    BlogDbContext db,
    IOptionsMonitor<EmailSettings> options,
    ILogger<AccountEmailService> logger)
{
    public Task QueueAccountCreatedAsync(Usuario user, string password, CancellationToken cancellationToken) =>
        QueueAsync(
            user,
            "Tu cuenta en Respaldo Documental fue creada",
            EmailTemplates.Layout(
                "Bienvenido a Respaldo Documental",
                $"""
                <p>Hola <strong>{WebUtility.HtmlEncode(user.NombreUsuario)}</strong>, se creó tu cuenta.</p>
                {Credentials(user, password)}
                <p>Te recomendamos cambiar esta contraseña por una propia desde el panel, en <strong>Configuración</strong>.</p>
                """,
                "Iniciar sesión",
                LoginUrl()),
            cancellationToken);

    public Task QueuePasswordChangedAsync(Usuario user, string password, CancellationToken cancellationToken) =>
        QueueAsync(
            user,
            "Tu contraseña de Respaldo Documental fue cambiada",
            EmailTemplates.Layout(
                "Tu contraseña fue cambiada",
                $"""
                <p>Hola <strong>{WebUtility.HtmlEncode(user.NombreUsuario)}</strong>, un administrador cambió la contraseña de tu cuenta.</p>
                {Credentials(user, password)}
                <p>Si gustas poner tu propia contraseña, puedes cambiarla desde el panel, en <strong>Configuración</strong>.</p>
                <p style="{EmailTemplates.NoteStyle}">Si no solicitaste este cambio, comunícate con el administrador del sistema.</p>
                """,
                "Iniciar sesión",
                LoginUrl()),
            cancellationToken);

    private async Task QueueAsync(Usuario user, string subject, string html, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.Correo))
            return;

        // El usuario ya quedó guardado (Dapper); si falla el encolado no se revierte la operación.
        try
        {
            db.CorreosSalida.Add(new CorreoSalida
            {
                Destinatario = user.Correo.Trim(),
                NombreDestinatario = user.NombreUsuario,
                Asunto = subject,
                CuerpoHtml = html,
                Estado = OutgoingEmailStates.Pending,
                CreadoEn = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "No se pudo encolar el correo de cuenta para el usuario {UserId}.", user.Id);
        }
    }

    private static string Credentials(Usuario user, string password) =>
        $"""
        <table role="presentation" cellspacing="0" cellpadding="0"
               style="{EmailTemplates.HighlightBoxStyle}">
          <tr><td style="padding:4px 12px 4px 0;color:{EmailTemplates.Muted}">Usuario</td><td style="padding:4px 0"><strong>{WebUtility.HtmlEncode(user.NombreUsuario)}</strong></td></tr>
          <tr><td style="padding:4px 12px 4px 0;color:{EmailTemplates.Muted}">Correo</td><td style="padding:4px 0">{WebUtility.HtmlEncode(user.Correo)}</td></tr>
          <tr><td style="padding:4px 12px 4px 0;color:{EmailTemplates.Muted}">Contraseña</td><td style="padding:4px 0;font-family:Consolas,monospace;color:{EmailTemplates.Heading}"><strong>{WebUtility.HtmlEncode(password)}</strong></td></tr>
        </table>
        """;

    private string LoginUrl() => $"{options.CurrentValue.UrlFrontendRaiz()}/auth/login";
}
