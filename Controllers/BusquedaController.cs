using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Application.Busqueda;
using ApiRespaldoDocumental.Application.Proyectos;
using ApiRespaldoDocumental.Common;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

/// <summary>Buscador global: documentos (de cualquier categoría visible) y proyectos, en una sola consulta por tipo.</summary>
[ApiController]
[Route("api/busqueda")]
public sealed class BusquedaController(
    IBlogService blogs,
    IProyectoService proyectos,
    IBlogPermissionService permissions) : ControllerBase
{
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BusquedaResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] string? q, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var term = q?.Trim() ?? string.Empty;
        var take = Math.Clamp(limit <= 0 ? 6 : limit, 1, 20);
        var userId = RequireUserId();
        var canSeeAll = await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken);
        var categorias = new List<string>();
        if (canSeeAll)
        {
            categorias.Add(BlogCategories.Blog);
            categorias.AddRange(BlogCategories.ListPermissions.Keys);
        }
        else
        {
            foreach (var (categoria, permiso) in BlogCategories.ListPermissions)
            {
                if (await permissions.HasAsync(userId, permiso, cancellationToken))
                {
                    categorias.Add(categoria);
                }
            }
        }

        // Sin texto (o un solo carácter): vista previa de lo más reciente por categoría, en vez de buscar.
        if (term.Length < 2)
        {
            const int recentPerCategory = 4;
            var recientes = new List<CategoriaRecientesDto>();
            foreach (var categoria in categorias)
            {
                var lista = await blogs.ListAsync(
                    new BlogQuery(Page: 1, PageSize: recentPerCategory, Categoria: categoria),
                    creatorId: null, cancellationToken, viewerId: canSeeAll ? null : userId);
                if (lista.Items.Count > 0)
                {
                    recientes.Add(new CategoriaRecientesDto(categoria, lista.Items));
                }
            }
            var proyectosRecientes = await proyectos.ListAsync(
                new ProyectoQuery(Page: 1, PageSize: recentPerCategory), userId, cancellationToken);

            return Ok(ApiResponse<BusquedaResultDto>.Success(
                new BusquedaResultDto([], proyectosRecientes.Items, recientes)));
        }

        // Secuencial: ambos servicios comparten el mismo BlogDbContext (scoped) y EF Core no
        // admite dos operaciones concurrentes sobre la misma instancia (lanzaba 500).
        var documentos = categorias.Count == 0
            ? new BlogListDto([], 1, take, 0)
            : await blogs.ListAsync(
                new BlogQuery(Page: 1, PageSize: take, Search: term, Categorias: categorias),
                creatorId: null, cancellationToken, viewerId: canSeeAll ? null : userId);
        var proyectosResult = await proyectos.ListAsync(
            new ProyectoQuery(Page: 1, PageSize: take, Search: term), userId, cancellationToken);

        return Ok(ApiResponse<BusquedaResultDto>.Success(
            new BusquedaResultDto(documentos.Items, proyectosResult.Items)));
    }

    private int RequireUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                    User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(value, out var userId)
            ? userId
            : throw new UnauthorizedException("Token inválido o sin identificador de usuario.");
    }
}
