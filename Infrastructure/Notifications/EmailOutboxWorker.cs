using ApiRespaldoDocumental.Application.Notifications;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiRespaldoDocumental.Infrastructure.Notifications;

/// <summary>
/// Procesa la bandeja de salida cada <c>EmailSettings:IntervaloEnvioSegundos</c>:
/// <list type="number">
/// <item>Convierte los eventos PENDIENTE de <c>NotificacionesCorreo</c> en filas de <c>CorreosSalida</c>
/// (en la misma transacción en la que el evento pasa a PROCESADA).</item>
/// <item>Envía los correos PENDIENTE cuya hora de reintento llegó y guarda el resultado de cada uno.</item>
/// <item>Borra los ENVIADOS más antiguos que <c>DiasConservarEnviados</c>.</item>
/// </list>
/// Si SMTP no está configurado, los correos esperan en la tabla y salen cuando se configure.
/// Diseñado para una sola instancia de la API.
/// </summary>
public sealed class EmailOutboxWorker(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<EmailSettings> options,
    ILogger<EmailOutboxWorker> logger) : BackgroundService
{
    private const int NotificationBatchSize = 20;
    private const int EmailBatchSize = 50;
    private static readonly int[] RetryDelaysMinutes = [1, 5, 15, 60, 240];
    /// <summary>Tiempo que un correo queda reservado para esta instancia mientras se envía.</summary>
    private static readonly TimeSpan ClaimLease = TimeSpan.FromMinutes(15);
    private DateTime lastCleanup = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpandNotificationsAsync(stoppingToken);
                await SendPendingAsync(stoppingToken);
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Falló el procesamiento de la bandeja de correos.");
            }

            var delay = TimeSpan.FromSeconds(Math.Max(5, options.CurrentValue.IntervaloEnvioSegundos));
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ExpandNotificationsAsync(CancellationToken cancellationToken)
    {
        List<long> ids;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
            ids = await db.NotificacionesCorreo.AsNoTracking()
                .Where(x => x.Estado == EmailNotificationStates.Pending)
                .OrderBy(x => x.Id)
                .Select(x => x.Id)
                .Take(NotificationBatchSize)
                .ToListAsync(cancellationToken);
        }

        // Un ámbito por evento: si uno falla, sus cambios a medias no contaminan a los demás.
        foreach (var id in ids)
            await ExpandNotificationAsync(id, cancellationToken);
    }

    private async Task ExpandNotificationAsync(long id, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
        var builder = scope.ServiceProvider.GetRequiredService<NotificationEmailBuilder>();
        var notification = await db.NotificacionesCorreo.SingleAsync(x => x.Id == id, cancellationToken);
        if (notification.Estado != EmailNotificationStates.Pending)
            return; // Otra instancia ya la procesó entre la consulta del lote y ahora.
        try
        {
            var messages = await builder.BuildAsync(notification, cancellationToken);
            var now = DateTime.UtcNow;
            db.CorreosSalida.AddRange(messages.Select(message => new CorreoSalida
            {
                NotificacionId = notification.Id,
                Destinatario = Truncate(message.To, 256)!,
                NombreDestinatario = Truncate(message.ToName, 150),
                Asunto = Truncate(message.Subject, 300)!,
                CuerpoHtml = message.HtmlBody,
                CreadoEn = now
            }));
            notification.Estado = EmailNotificationStates.Processed;
            notification.ProcesadoEn = now;
            notification.UltimoError = null;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Notificación {Id} ({Tipo}) del documento {BlogId}: {Count} correos en cola.",
                notification.Id, notification.Tipo, notification.BlogId, messages.Count);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "No se pudo procesar la notificación {Id}.", id);
            db.ChangeTracker.Clear();
            var maxAttempts = Math.Max(1, options.CurrentValue.MaxIntentos);
            // Solo si sigue PENDIENTE: si falló porque otra instancia la procesó a la vez (índice único
            // NotificacionId + Destinatario), no se debe regresar a PENDIENTE.
            await db.NotificacionesCorreo
                .Where(x => x.Id == id && x.Estado == EmailNotificationStates.Pending)
                .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.Intentos, x => x.Intentos + 1)
                .SetProperty(x => x.UltimoError, Truncate(exception.Message, 1000))
                .SetProperty(x => x.Estado, x => x.Intentos + 1 >= maxAttempts
                    ? EmailNotificationStates.Failed
                    : EmailNotificationStates.Pending), cancellationToken);
        }
    }

    private async Task SendPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        if (!sender.IsConfigured)
            return;

        var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
        var now = DateTime.UtcNow;
        var candidateIds = await db.CorreosSalida.AsNoTracking()
            .Where(x => x.Estado == OutgoingEmailStates.Pending &&
                        (x.ProximoIntentoEn == null || x.ProximoIntentoEn <= now))
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .Take(EmailBatchSize)
            .ToListAsync(cancellationToken);
        if (candidateIds.Count == 0)
            return;

        // Reserva atómica de cada correo antes de enviarlo: se mueve su ProximoIntentoEn al futuro solo si
        // sigue disponible. Si otra instancia de la API (u otro ciclo) ya lo tomó, el UPDATE afecta 0 filas
        // y aquí se omite; así un correo no sale dos veces. Si el proceso muere a mitad del envío, la reserva
        // vence y el correo se reintenta.
        var leaseUntil = now.Add(ClaimLease);
        var claimedIds = new List<long>(candidateIds.Count);
        foreach (var id in candidateIds)
        {
            var claimed = await db.CorreosSalida
                .Where(x => x.Id == id && x.Estado == OutgoingEmailStates.Pending &&
                            (x.ProximoIntentoEn == null || x.ProximoIntentoEn <= now))
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.ProximoIntentoEn, leaseUntil), cancellationToken);
            if (claimed == 1)
                claimedIds.Add(id);
        }
        if (claimedIds.Count == 0)
            return;

        var emails = await db.CorreosSalida
            .Where(x => claimedIds.Contains(x.Id))
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);
        if (emails.Count == 0)
            return;

        var maxAttempts = Math.Max(1, options.CurrentValue.MaxIntentos);
        var sent = 0;
        var messages = emails
            .Select(x => new EmailMessage(x.Destinatario, x.NombreDestinatario, x.Asunto, x.CuerpoHtml))
            .ToArray();

        // Se guarda tras cada correo para no reenviarlo si la API se detiene a mitad del lote.
        await sender.SendBatchAsync(messages, async (index, error) =>
        {
            var email = emails[index];
            email.Intentos++;
            if (error is null)
            {
                email.Estado = OutgoingEmailStates.Sent;
                email.EnviadoEn = DateTime.UtcNow;
                email.UltimoError = null;
                email.ProximoIntentoEn = null;
                // No se conserva el cuerpo ya enviado: los correos de cuenta llevan la contraseña.
                email.CuerpoHtml = string.Empty;
                sent++;
            }
            else
            {
                logger.LogWarning(error, "Falló el envío del correo {Id} (intento {Intento}).", email.Id, email.Intentos);
                email.UltimoError = Truncate(error.GetBaseException().Message, 1000);
                if (email.Intentos >= maxAttempts)
                {
                    email.Estado = OutgoingEmailStates.Failed;
                    email.ProximoIntentoEn = null;
                }
                else
                {
                    var delay = RetryDelaysMinutes[Math.Min(email.Intentos - 1, RetryDelaysMinutes.Length - 1)];
                    email.ProximoIntentoEn = DateTime.UtcNow.AddMinutes(delay);
                }
            }

            await db.SaveChangesAsync(CancellationToken.None);
        }, cancellationToken);

        logger.LogInformation("Bandeja de correos: {Sent} de {Total} enviados.", sent, emails.Count);
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        var days = options.CurrentValue.DiasConservarEnviados;
        if (days <= 0 || DateTime.UtcNow - lastCleanup < TimeSpan.FromHours(6))
            return;

        lastCleanup = DateTime.UtcNow;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
        var limit = DateTime.UtcNow.AddDays(-days);
        var deleted = await db.CorreosSalida
            .Where(x => x.Estado == OutgoingEmailStates.Sent && x.EnviadoEn < limit)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
            logger.LogInformation("Se borraron {Count} correos enviados con más de {Days} días.", deleted, days);
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];
}
