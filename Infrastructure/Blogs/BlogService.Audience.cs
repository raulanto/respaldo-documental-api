using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Visibilidad y audiencia (áreas/cargos destino), con aviso a los nuevos lectores de un documento ya publicado.</summary>
public sealed partial class BlogService
{
    public async Task<bool> SetVisibilityAsync(long id, string visibility, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs.SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return false;
        }

        var changed = blog.Visibilidad != visibility;
        blog.Visibilidad = visibility;
        blog.ActualizadoEn = DateTime.UtcNow;
        if (changed)
            await QueueAudienceChangedNotificationAsync(blog, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Un documento ya publicado puede ganar lectores después (de PRIVADO a PUBLICO/INVITADOS, o nuevas
    /// áreas/cargos destino). Registra otro aviso de publicación; <c>NotificationEmailBuilder</c> omite a
    /// quien ya recibió el aviso de esa misma publicación, así que solo les llega a los lectores nuevos.
    /// </summary>
    private async Task QueueAudienceChangedNotificationAsync(Blog blog, CancellationToken cancellationToken)
    {
        if (blog.Estado != BlogStates.Published ||
            blog.Visibilidad == BlogVisibilities.Private ||
            blog.EstadoAprobacion is not (BlogApprovalStates.NotRequired or BlogApprovalStates.Approved))
            return;

        // Misma publicación que el aviso original: la versión vigente, o ninguna (circular sin grupo, BLOG).
        var publishedVersionId = await db.BlogVersiones
            .Where(x => x.BlogId == blog.Id && x.Estado == BlogVersionStates.Published)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        db.NotificacionesCorreo.Add(new NotificacionCorreo
        {
            Tipo = EmailNotificationTypes.Published,
            Blog = blog,
            VersionId = publishedVersionId,
            CreadoEn = DateTime.UtcNow
        });
    }

    public async Task<bool> SetAudienceAsync(long id, UpdateBlogAudienceRequest request, CancellationToken cancellationToken)
    {
        var blog = await db.Blogs
            .Include(x => x.AreasDestino)
            .Include(x => x.CargosDestino)
            .SingleOrDefaultAsync(x => x.Id == id && x.EliminadoEn == null, cancellationToken);
        if (blog is null)
        {
            return false;
        }

        var areaIds = (request.AreaDestinoIds ?? Array.Empty<int>()).Distinct().ToArray();
        var cargoIds = (request.CargoDestinoIds ?? Array.Empty<int>()).Distinct().ToArray();
        var (areas, cargos) = await ValidateAudienceAsync(areaIds, cargoIds, blog.Categoria, cancellationToken);
        var newVisibility = request.Visibilidad?.Trim().ToUpperInvariant() ?? blog.Visibilidad;
        var audienceChanged =
            newVisibility != blog.Visibilidad ||
            !blog.AreasDestino.Select(x => x.AreaId).ToHashSet().SetEquals(areaIds) ||
            !blog.CargosDestino.Select(x => x.CargoId).ToHashSet().SetEquals(cargoIds);
        var firstArea = areas.FirstOrDefault();
        var firstCargo = cargos.FirstOrDefault();

        // Se aplica la diferencia: borrar y volver a insertar la misma clave (BlogId, AreaId)
        // en el mismo contexto falla al repetir la edición con destinos que ya existían.
        foreach (var removed in blog.AreasDestino.Where(x => !areaIds.Contains(x.AreaId)).ToList())
            blog.AreasDestino.Remove(removed);
        foreach (var area in areas.Where(a => blog.AreasDestino.All(x => x.AreaId != a.Id)))
            blog.AreasDestino.Add(new BlogAreaDestino { BlogId = blog.Id, AreaId = area.Id, Area = area });

        foreach (var removed in blog.CargosDestino.Where(x => !cargoIds.Contains(x.CargoId)).ToList())
            blog.CargosDestino.Remove(removed);
        foreach (var cargo in cargos.Where(c => blog.CargosDestino.All(x => x.CargoId != c.Id)))
            blog.CargosDestino.Add(new BlogCargoDestino { BlogId = blog.Id, CargoId = cargo.Id, Cargo = cargo });
        blog.AreaDestinoId = firstArea?.Id;
        blog.CargoDestinoId = firstCargo?.Id;
        blog.AreaDestino = firstArea;
        blog.CargoDestino = firstCargo;
        blog.AreaDestinoTexto = firstArea?.Nombre;
        blog.CargoDestinoTexto = firstCargo?.Nombre;
        blog.Visibilidad = newVisibility;
        blog.ActualizadoEn = DateTime.UtcNow;
        if (audienceChanged)
            await QueueAudienceChangedNotificationAsync(blog, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<(List<Area> Areas, List<Cargo> Cargos)> ValidateAudienceAsync(
        CreateBlogRequest request, CancellationToken cancellationToken)
    {
        var areaIds = (request.AreaDestinoIds ?? Array.Empty<int>())
            .Concat(request.AreaDestinoId.HasValue
                ? new[] { request.AreaDestinoId.Value }
                : Array.Empty<int>())
            .Distinct()
            .ToArray();
        var cargoIds = (request.CargoDestinoIds ?? Array.Empty<int>())
            .Concat(request.CargoDestinoId.HasValue
                ? new[] { request.CargoDestinoId.Value }
                : Array.Empty<int>())
            .Distinct()
            .ToArray();
        return ValidateAudienceAsync(areaIds, cargoIds, request.Categoria.Trim().ToUpperInvariant(), cancellationToken);
    }

    private async Task<(List<Area> Areas, List<Cargo> Cargos)> ValidateAudienceAsync(
        IReadOnlyList<int> areaIds, IReadOnlyList<int> cargoIds, string categoria, CancellationToken cancellationToken)
    {
        if (areaIds.Count == 0 && cargoIds.Count == 0)
            return ([], []);

        if (!BlogCategories.SupportsAudienceTargeting(categoria))
            throw new BadRequestException("Solo los documentos pueden tener áreas o cargos destino.");

        var areas = await db.Areas.Where(x => areaIds.Contains(x.Id) && x.Activo)
            .OrderBy(x => x.Nombre)
            .ToListAsync(cancellationToken);
        var cargos = await db.Cargos.Where(x => cargoIds.Contains(x.Id) && x.Activo && x.Area.Activo)
            .OrderBy(x => x.Nombre)
            .ToListAsync(cancellationToken);
        if (areas.Count != areaIds.Count)
            throw new BadRequestException("Una o más áreas destino no existen o están inactivas.");
        if (cargos.Count != cargoIds.Count)
            throw new BadRequestException("Uno o más cargos destino no existen o están inactivos.");

        return (areas, cargos);
    }
}
