using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class BlogMaintenanceService(
    IServiceScopeFactory scopeFactory,
    ILogger<BlogMaintenanceService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Falló el mantenimiento de blogs.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var now = DateTime.UtcNow;

        await db.BlogInvitaciones
            .Where(x => x.Estado == BlogInvitationStates.Pending && x.ExpiraEn != null && x.ExpiraEn <= now)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.Estado, BlogInvitationStates.Expired), cancellationToken);

        var orphaned = await db.BlogMedia
            .Where(x => x.BlogId == null && x.CreadoEn <= now.AddHours(-24))
            .OrderBy(x => x.CreadoEn)
            .Take(100)
            .ToListAsync(cancellationToken);
        foreach (var media in orphaned)
        {
            await storage.DeleteAsync(media.RutaStorage, cancellationToken);
            db.BlogMedia.Remove(media);
        }

        if (orphaned.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Se limpiaron {MediaCount} archivos huérfanos de blogs.", orphaned.Count);
        }
    }
}
