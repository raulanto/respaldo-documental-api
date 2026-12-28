namespace ApiRespaldoDocumental.Application.Notifications;

/// <summary>Correo individual (un destinatario por mensaje para no exponer direcciones entre usuarios).</summary>
public sealed record EmailMessage(string To, string? ToName, string Subject, string HtmlBody);

/// <summary>Transporte SMTP. Los correos no se envían directamente: se guardan en <c>documentos.CorreosSalida</c> y los envía <c>EmailOutboxWorker</c>.</summary>
public interface IEmailSender
{
    /// <summary>True si <c>EmailSettings</c> está habilitado y completo; si no, los correos esperan en la bandeja.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Envía los mensajes reutilizando una conexión. Tras cada mensaje invoca <paramref name="onResult"/>
    /// con su índice y la excepción (null si se envió), para registrar el resultado de inmediato.
    /// </summary>
    Task SendBatchAsync(
        IReadOnlyList<EmailMessage> messages,
        Func<int, Exception?, Task> onResult,
        CancellationToken cancellationToken);
}
