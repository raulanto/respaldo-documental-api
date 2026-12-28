using ApiRespaldoDocumental.Extensions;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Common;
using ApiRespaldoDocumental.Domain.Blogs;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Route("api/blogs")]
public sealed class BlogsController(
    IBlogService blogs,
    IBlogPermissionService permissions,
    IBlogAccessService access,
    IValidator<CreateBlogRequest> createValidator,
    IValidator<UpdateBlogRequest> updateValidator,
    IValidator<CreateBlogVersionRequest> versionValidator,
    IValidator<CreateBlogLinkRequest> linkValidator,
    IValidator<CreateBlogInvitationRequest> invitationValidator,
    IValidator<UpdateBlogAudienceRequest> audienceValidator) : ControllerBase
{
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create([FromBody] CreateBlogRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequirePermissionAsync(userId, "blogs.crear", cancellationToken);
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var blog = await blogs.CreateAsync(userId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = blog.Id }, ApiResponse<BlogDto>.Success(blog));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> List([FromQuery] BlogQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var categoria = string.IsNullOrWhiteSpace(query.Categoria) ? null : query.Categoria.Trim().ToUpperInvariant();
        var canSeeAll = await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken);
        if (categoria is not null && BlogCategories.ListPermissions.TryGetValue(categoria, out var categoryPermission))
        {
            if (!canSeeAll &&
                !await permissions.HasAsync(userId, categoryPermission, cancellationToken))
            {
                throw new ForbiddenException();
            }
        }
        else
        {
            await RequirePermissionAsync(userId, "blogs.ver-todos", cancellationToken);
        }
        if (!ValidPage(query))
        {
            return BadRequest(ApiResponse<object>.Failure("La página debe ser mayor que cero y el tamaño de página debe estar entre 1 y 100."));
        }

        // Sin blogs.ver-todos se oculta lo PRIVADO ajeno (salvo a quien deba validarlo).
        var result = await blogs.ListAsync(query, null, cancellationToken, canSeeAll ? null : userId);
        return Ok(ApiResponse<BlogListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    /// <summary>
    /// Total por categoría de lo que el usuario vería en <c>GET /api/blogs?categoria=</c> (para los badges del menú).
    /// Solo incluye las categorías que puede listar: todas con <c>blogs.ver-todos</c>, si no las de sus permisos
    /// <c>blog-ver-*</c>.
    /// </summary>
    [HttpGet("conteos")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BlogCategoryCountDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CountByCategory(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var canSeeAll = await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken);
        var categories = new List<string>();
        if (canSeeAll)
        {
            categories.Add(BlogCategories.Blog);
            categories.AddRange(BlogCategories.ListPermissions.Keys);
        }
        else
        {
            foreach (var (category, permission) in BlogCategories.ListPermissions)
            {
                if (await permissions.HasAsync(userId, permission, cancellationToken))
                {
                    categories.Add(category);
                }
            }
        }

        var counts = await blogs.CountByCategoryAsync(categories, canSeeAll ? null : userId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BlogCategoryCountDto>>.Success(counts));
    }

    /// <summary>Lista documentos publicados y validados visibles para el usuario autenticado.</summary>
    [HttpGet("disponibles")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AvailableDocuments([FromQuery] BlogQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!ValidPage(query))
        {
            return BadRequest(ApiResponse<object>.Failure("La página debe ser mayor que cero y el tamaño de página debe estar entre 1 y 100."));
        }

        var result = await blogs.ListAvailableDocumentsAsync(query, userId, cancellationToken);
        return Ok(ApiResponse<BlogListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    /// <summary>Lista documentos pendientes de validación para usuarios con el permiso correspondiente.</summary>
    [HttpGet("pendientes-validacion")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PendingApprovals([FromQuery] BlogQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!ValidPage(query))
        {
            return BadRequest(ApiResponse<object>.Failure("La página debe ser mayor que cero y el tamaño de página debe estar entre 1 y 100."));
        }

        var result = await blogs.ListPendingApprovalsAsync(query, userId, cancellationToken);
        return Ok(ApiResponse<BlogListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    /// <summary>Lista las versiones pendientes de validar e incluye el ID exacto de cada versión.</summary>
    [HttpGet("pendientes-validacion/versiones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PendingVersions([FromQuery] BlogQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!ValidPage(query))
        {
            return BadRequest(ApiResponse<object>.Failure("La página debe ser mayor que cero y el tamaño de página debe estar entre 1 y 100."));
        }

        var result = await blogs.ListPendingVersionsAsync(query, userId, cancellationToken);
        return Ok(ApiResponse<BlogVersionListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    [HttpGet("mis-blogs")]
    [Authorize]
    public async Task<IActionResult> MyBlogs([FromQuery] BlogQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!await permissions.HasAsync(userId, "blogs.crear", cancellationToken) &&
            !await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken))
        {
            throw new ForbiddenException();
        }
        if (!ValidPage(query))
        {
            return BadRequest(ApiResponse<object>.Failure("La página debe ser mayor que cero y el tamaño de página debe estar entre 1 y 100."));
        }

        var result = await blogs.ListAsync(query, userId, cancellationToken);
        return Ok(ApiResponse<BlogListDto>.SuccessPaged(
            result,
            new PaginationMeta(result.Page, result.PageSize, result.Total,
                (int)Math.Ceiling(result.Total / (double)result.PageSize),
                result.Page * result.PageSize < result.Total, result.Page > 1)));
    }

    /// <summary>Descarga el PDF adjunto del contenido (<c>contenidoPdfMediaId</c>) como archivo adjunto.</summary>
    [HttpGet("{id:long}/pdf")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadPdf(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.pdf.descargar", cancellationToken);
        var file = await blogs.GetContenidoPdfFileAsync(id, cancellationToken);
        if (file is null || !System.IO.File.Exists(file.RutaStorage))
        {
            return NotFound(ApiResponse<object>.Failure("El contenido no tiene un PDF adjunto disponible."));
        }

        var stream = System.IO.File.OpenRead(file.RutaStorage);
        return File(stream, file.MimeType, file.NombreOriginal);
    }

    [HttpGet("{id:long}")]
    [Authorize]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        var blog = await blogs.GetByIdAsync(id, cancellationToken);
        if (blog is null)
        {
            return NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
        }

        var userId = RequireUserId();
        var allowed = blog.Categoria != BlogCategories.Blog
            ? blog.CreadoPorId == userId ||
              await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken) ||
              await permissions.HasAsync(userId, "documentos.aprobar", cancellationToken) ||
              await blogs.IsVersionReviewerAsync(id, userId, cancellationToken) ||
              (await access.PuedeVerAsync(
                  BlogMapping.ToAccessInfo(blog), userId, null, null, cancellationToken)).Allowed
            : blog.CreadoPorId == userId ||
              await permissions.HasAsync(userId, "blogs.ver-todos", cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException();
        }

        return Ok(ApiResponse<BlogDto>.Success(blog));
    }

    [HttpPut("{id:long}")]
    [Authorize]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateBlogRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.editar", cancellationToken);
        if (!await blogs.UpdateAsync(id, userId, request, cancellationToken))
        {
            return NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
        }

        return Ok(ApiResponse<object>.Success(null, "Blog actualizado."));
    }

    [HttpGet("{id:long}/versiones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BlogVersionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVersions(long id, CancellationToken cancellationToken)
    {
        var versions = await blogs.GetVersionsAsync(id, RequireUserId(), cancellationToken);
        return versions is null
            ? NotFound(ApiResponse<object>.Failure("Documento no encontrado."))
            : Ok(ApiResponse<IReadOnlyList<BlogVersionDto>>.Success(versions));
    }

    [HttpGet("{id:long}/versiones/{versionId:long}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersion(long id, long versionId, CancellationToken cancellationToken)
    {
        var versions = await blogs.GetVersionsAsync(id, RequireUserId(), cancellationToken);
        var version = versions?.SingleOrDefault(x => x.Id == versionId);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version));
    }

    [HttpPost("{id:long}/versiones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateVersion(
        long id, [FromBody] CreateBlogVersionRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.editar", cancellationToken);
        var validation = await versionValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));

        var version = await blogs.CreateVersionAsync(id, userId, request, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento no encontrado."))
            : CreatedAtAction(nameof(GetVersion), new { id, versionId = version.Id },
                ApiResponse<BlogVersionDto>.Success(version, "Versión enviada al grupo para validación."));
    }

    [HttpPost("{id:long}/versiones/{versionId:long}/validaciones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApproveVersion(
        long id, long versionId, CancellationToken cancellationToken)
    {
        var version = await blogs.ApproveVersionAsync(
            id, versionId, RequireUserId(), cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version,
                version.Estado == BlogVersionStates.Approved
                    ? "Todos los revisores aprobaron la versión."
                    : "Validación individual registrada."));
    }

    [HttpPost("{id:long}/versiones/{versionId:long}/publicar")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PublishVersion(
        long id, long versionId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.publicar", cancellationToken);
        var version = await blogs.PublishVersionAsync(id, versionId, userId, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version, "Versión publicada."));
    }

    /// <summary>Cambia el número visible de la versión (p. ej. de 2.0.1 a 2.1.2). No crea versión ni pasa por revisión.</summary>
    [HttpPatch("{id:long}/versiones/{versionId:long}/etiqueta")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetVersionLabel(
        long id, long versionId, [FromBody] UpdateVersionLabelRequest request, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "documentos.versiones.editar", cancellationToken);
        var version = await blogs.SetVersionLabelAsync(id, versionId, request.Etiqueta, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version, "Número de versión actualizado."));
    }

    /// <summary>Crea un borrador a partir de una versión existente (contenido, grupo y apartados).</summary>
    [HttpPost("{id:long}/versiones/{versionId:long}/duplicar")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DuplicateVersion(
        long id, long versionId, [FromBody] DuplicateVersionRequest? request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "documentos.versiones.editar", cancellationToken);
        var version = await blogs.DuplicateVersionAsync(id, versionId, userId, request?.Etiqueta, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : CreatedAtAction(nameof(GetVersion), new { id, versionId = version.Id },
                ApiResponse<BlogVersionDto>.Success(version, "Borrador creado a partir de la versión."));
    }

    /// <summary>Envía un borrador a validación (o publica la circular sin grupo) sin abrir el editor.</summary>
    [HttpPost("{id:long}/versiones/{versionId:long}/enviar")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SubmitDraftVersion(long id, long versionId, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "documentos.versiones.editar", cancellationToken);
        var version = await blogs.SubmitDraftVersionAsync(id, versionId, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version,
                version.Estado == BlogVersionStates.Published ? "Versión publicada." : "Versión enviada a validación."));
    }

    /// <summary>Elimina una versión (borrado lógico). La versión publicada vigente no puede eliminarse.</summary>
    /// <summary>
    /// Edita la descripción de la modificación que aparece en el control de cambios del documento.
    /// No crea versión ni pasa por revisión; vacía vuelve a mostrar los apartados afectados.
    /// </summary>
    [HttpPatch("{id:long}/versiones/{versionId:long}/descripcion")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetVersionChangeDescription(
        long id, long versionId, [FromBody] UpdateVersionChangeDescriptionRequest request,
        CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "documentos.versiones.editar", cancellationToken);
        var version = await blogs.SetVersionChangeDescriptionAsync(id, versionId, request.Descripcion, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version, "Descripción de la modificación actualizada."));
    }

    [HttpDelete("{id:long}/versiones/{versionId:long}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteVersion(long id, long versionId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "documentos.versiones.eliminar", cancellationToken);
        return await blogs.DeleteVersionAsync(id, versionId, userId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."));
    }

    [HttpPost("{id:long}/versiones/{versionId:long}/reactivar")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogVersionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReactivateVersion(
        long id, long versionId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.publicar", cancellationToken);
        var version = await blogs.ReactivateVersionAsync(id, versionId, userId, cancellationToken);
        return version is null
            ? NotFound(ApiResponse<object>.Failure("Documento o versión no encontrada."))
            : Ok(ApiResponse<BlogVersionDto>.Success(version, "Versión reactivada."));
    }

    [HttpDelete("{id:long}")]
    [Authorize]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.eliminar", cancellationToken);
        return await blogs.DeleteAsync(id, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Blog eliminado."))
            : NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
    }

    [HttpPatch("{id:long}/estado")]
    [Authorize]
    public async Task<IActionResult> SetState(long id, [FromBody] UpdateBlogStateRequest request, CancellationToken cancellationToken)
    {
        var state = request.Estado.Trim().ToUpperInvariant();
        if (state is not (BlogStates.Draft or BlogStates.Published or BlogStates.Archived))
        {
            return BadRequest(ApiResponse<object>.Failure("Estado no válido."));
        }

        var userId = RequireUserId();
        var permission = state == BlogStates.Published ? "blogs.publicar" : "blogs.editar";
        await RequireAuthorOrPermissionAsync(id, userId, permission, cancellationToken);
        return await blogs.SetStateAsync(id, state, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Estado actualizado."))
            : NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
    }

    /// <summary>Registra la validación de un documento pendiente.</summary>
    [HttpPost("{id:long}/validaciones")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Approve(long id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await RequirePermissionAsync(userId, "documentos.aprobar", cancellationToken);
        return await blogs.ApproveAsync(id, userId, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Documento validado."))
            : NotFound(ApiResponse<object>.Failure("Documento no encontrado."));
    }

    /// <summary>
    /// Reemplaza las áreas/cargos destino sin tocar el contenido ni requerir nueva validación.
    /// Aplica a todas las categorías de documento (circulares, manuales, procedimientos, políticas);
    /// un BLOG solo admite listas vacías. Se puede llamar tantas veces como se edite el documento.
    /// </summary>
    [HttpPatch("{id:long}/destino")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetAudience(long id, [FromBody] UpdateBlogAudienceRequest request, CancellationToken cancellationToken)
    {
        var validation = await audienceValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.editar", cancellationToken);
        return await blogs.SetAudienceAsync(id, request, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Destino actualizado."))
            : NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
    }

    /// <summary>
    /// Cambia la plantilla visual del contenido sin editarlo: no crea versión, no pasa por revisión ni
    /// notifica. <c>plantillaId</c> null vuelve al estilo por defecto.
    /// </summary>
    [HttpPatch("{id:long}/plantilla")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetTemplate(long id, [FromBody] UpdateBlogTemplateRequest request, CancellationToken cancellationToken)
    {
        if (request.PlantillaId is { Length: > 32 })
        {
            return BadRequest(ApiResponse<object>.Failure("La plantilla no es válida."));
        }

        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.editar", cancellationToken);
        return await blogs.SetTemplateAsync(id, request.PlantillaId, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Plantilla actualizada."))
            : NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
    }

    [HttpPatch("{id:long}/visibilidad")]
    [Authorize]
    public async Task<IActionResult> SetVisibility(long id, [FromBody] UpdateBlogVisibilityRequest request, CancellationToken cancellationToken)
    {
        var visibility = request.Visibilidad.Trim().ToUpperInvariant();
        if (visibility is not (BlogVisibilities.Private or BlogVisibilities.Invited or BlogVisibilities.Public))
        {
            return BadRequest(ApiResponse<object>.Failure("Visibilidad no válida."));
        }

        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return await blogs.SetVisibilityAsync(id, visibility, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Visibilidad actualizada."))
            : NotFound(ApiResponse<object>.Failure("Blog no encontrado."));
    }

    [HttpPost("media")]
    [Authorize]
    [RequestSizeLimit(210 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 210 * 1024 * 1024)]
    public async Task<IActionResult> UploadMedia(IFormFile file, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!await permissions.HasAsync(userId, "blogs.crear", cancellationToken) &&
            !await permissions.HasAsync(userId, "blogs.editar", cancellationToken))
        {
            throw new ForbiddenException();
        }

        return Ok(ApiResponse<BlogMediaDto>.Success(
            await blogs.UploadMediaAsync(userId, file, cancellationToken), "Archivo cargado."));
    }

    [HttpGet("leer/{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> Read(string slug, CancellationToken cancellationToken)
    {
        var result = await blogs.ReadBySlugAsync(slug, OptionalUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        return result is null
            ? NotFound(ApiResponse<object>.Failure("Blog no encontrado."))
            : Ok(ApiResponse<BlogReadDto>.Success(result));
    }

    [HttpGet("compartido/{token}")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiPolicies.BlogSharedRead)]
    public async Task<IActionResult> ReadShared(string token, [FromQuery] string? codigo, CancellationToken cancellationToken)
    {
        var (statusCode, result) = await blogs.ReadByTokenAsync(
            token, codigo, OptionalUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        return statusCode switch
        {
            200 => Ok(ApiResponse<BlogReadDto>.Success(result)),
            403 => StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Failure("Código de acceso incorrecto.")),
            _ => NotFound(ApiResponse<object>.Failure("Blog no encontrado."))
        };
    }

    /// <summary>Lee un contenido con el token de una invitación, sin sesión (lector público del frontend).</summary>
    [HttpGet("invitacion/{token}")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiPolicies.BlogSharedRead)]
    [ProducesResponseType(typeof(ApiResponse<BlogReadDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status410Gone)]
    public async Task<IActionResult> ReadInvitation(
        string token, [FromQuery] string? codigo, CancellationToken cancellationToken)
    {
        var (statusCode, result) = await blogs.ReadByInvitationAsync(
            token, codigo, OptionalUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        return statusCode switch
        {
            200 => Ok(ApiResponse<BlogReadDto>.Success(result)),
            403 => StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Failure("Código de acceso incorrecto.")),
            409 => Conflict(ApiResponse<object>.Failure("El contenido todavía no está publicado.")),
            410 => StatusCode(StatusCodes.Status410Gone,
                ApiResponse<object>.Failure("La invitación alcanzó su número máximo de lecturas.")),
            _ => NotFound(ApiResponse<object>.Failure("Invitación no válida, revocada o expirada."))
        };
    }

    [HttpGet("{id:long}/vistas")]
    [Authorize]
    public async Task<IActionResult> GetViewStats(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.ver-todos", cancellationToken);
        var stats = await blogs.GetViewStatsAsync(id, cancellationToken);
        return stats is null
            ? NotFound(ApiResponse<object>.Failure("Blog no encontrado."))
            : Ok(ApiResponse<BlogViewStatsDto>.Success(stats));
    }

    /// <summary>Registra que el usuario autenticado ya leyó una circular publicada.</summary>
    [HttpPost("{id:long}/acuse")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<BlogAcuseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegistrarAcuse(long id, CancellationToken cancellationToken)
    {
        var acuse = await blogs.RegistrarAcuseAsync(id, RequireUserId(), cancellationToken);
        return acuse is null
            ? NotFound(ApiResponse<object>.Failure("Circular no encontrada."))
            : Ok(ApiResponse<BlogAcuseDto>.Success(acuse, "Acuse de enterado registrado."));
    }

    /// <summary>Lista quién ha confirmado haber leído la circular y cuándo.</summary>
    [HttpGet("{id:long}/acuses")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BlogAcuseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAcuses(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.ver-todos", cancellationToken);
        var acuses = await blogs.GetAcusesAsync(id, cancellationToken);
        return acuses is null
            ? NotFound(ApiResponse<object>.Failure("Circular no encontrada."))
            : Ok(ApiResponse<IReadOnlyList<BlogAcuseDto>>.Success(acuses));
    }

    [HttpGet("{id:long}/enlaces")]
    [Authorize]
    public async Task<IActionResult> GetLinks(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BlogLinkDto>>.Success(await blogs.GetLinksAsync(id, cancellationToken)));
    }

    [HttpPost("{id:long}/enlaces")]
    [Authorize]
    public async Task<IActionResult> CreateLink(long id, [FromBody] CreateBlogLinkRequest request, CancellationToken cancellationToken)
    {
        var validation = await linkValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.compartir", cancellationToken);
        var link = await blogs.CreateLinkAsync(id, userId, request, cancellationToken);
        return Ok(ApiResponse<BlogLinkCreatedDto>.Success(link, "Enlace creado."));
    }

    [HttpDelete("{id:long}/enlaces/{linkId:long}")]
    [Authorize]
    public async Task<IActionResult> RevokeLink(long id, long linkId, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return await blogs.RevokeLinkAsync(id, linkId, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Enlace revocado."))
            : NotFound(ApiResponse<object>.Failure("Enlace no encontrado."));
    }

    /// <summary>Elimina el enlace definitivamente (deja de funcionar y sale del listado).</summary>
    [HttpDelete("{id:long}/enlaces/{linkId:long}/permanente")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteLink(long id, long linkId, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return await blogs.DeleteLinkAsync(id, linkId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Enlace no encontrado."));
    }

    [HttpGet("{id:long}/invitaciones")]
    [Authorize]
    public async Task<IActionResult> GetInvitations(long id, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BlogInvitationDto>>.Success(await blogs.GetInvitationsAsync(id, cancellationToken)));
    }

    [HttpPost("{id:long}/invitaciones")]
    [Authorize]
    public async Task<IActionResult> CreateInvitation(long id, [FromBody] CreateBlogInvitationRequest request, CancellationToken cancellationToken)
    {
        var validation = await invitationValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.ValidationError(validation.Errors.Select(x => x.ErrorMessage)));
        }

        var userId = RequireUserId();
        await RequireAuthorOrPermissionAsync(id, userId, "blogs.compartir", cancellationToken);
        var invitation = await blogs.CreateInvitationAsync(id, userId, request, cancellationToken);
        return Ok(ApiResponse<BlogInvitationCreatedDto>.Success(invitation,
            invitation.CorreoEnviado ? "Invitación creada; se envió el enlace por correo." : "Invitación creada."));
    }

    [HttpDelete("{id:long}/invitaciones/{invitationId:long}")]
    [Authorize]
    public async Task<IActionResult> RevokeInvitation(long id, long invitationId, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return await blogs.RevokeInvitationAsync(id, invitationId, cancellationToken)
            ? Ok(ApiResponse<object>.Success(null, "Invitación revocada."))
            : NotFound(ApiResponse<object>.Failure("Invitación no encontrada."));
    }

    /// <summary>Elimina la invitación definitivamente (su enlace deja de funcionar y sale del listado).</summary>
    [HttpDelete("{id:long}/invitaciones/{invitationId:long}/permanente")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteInvitation(long id, long invitationId, CancellationToken cancellationToken)
    {
        await RequireAuthorOrPermissionAsync(id, RequireUserId(), "blogs.compartir", cancellationToken);
        return await blogs.DeleteInvitationAsync(id, invitationId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Invitación no encontrada."));
    }

    private int RequireUserId() =>
        OptionalUserId() ?? throw new UnauthorizedException("Token inválido o sin identificador de usuario.");

    private int? OptionalUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                    User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(value, out var userId) ? userId : null;
    }

    private async Task RequirePermissionAsync(int userId, string permission, CancellationToken cancellationToken)
    {
        if (!await permissions.HasAsync(userId, permission, cancellationToken))
        {
            throw new ForbiddenException();
        }
    }

    private async Task RequireAuthorOrPermissionAsync(long blogId, int userId, string permission, CancellationToken cancellationToken)
    {
        if (!await permissions.IsAuthorOrHasAsync(blogId, userId, permission, cancellationToken))
        {
            throw new ForbiddenException();
        }
    }

    private static bool ValidPage(BlogQuery query) => query.Page is > 0 and <= 1_000_000 &&
                                                      query.PageSize is > 0 and <= 100;
}
