using ApiRespaldoDocumental.Application.Notifications;
using ApiRespaldoDocumental.Infrastructure.Notifications;

namespace ApiRespaldoDocumental.Extensions;

/// <summary>Correo: configuración SMTP, bandeja de salida persistente y correos de cuenta.</summary>
public static class NotificationsServiceCollectionExtensions
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<NotificationEmailBuilder>();
        services.AddScoped<AccountEmailService>();

        // Convierte eventos en correos y los envía con reintentos (ver AGENTS.md, notificaciones).
        services.AddHostedService<EmailOutboxWorker>();

        return services;
    }
}
