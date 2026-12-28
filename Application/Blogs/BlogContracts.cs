using ApiRespaldoDocumental.Domain.Blogs;

namespace ApiRespaldoDocumental.Application.Blogs;

public sealed record BlogDto(
    long Id,
    string Slug,
    string Titulo,
    string? Descripcion,
    string ContenidoMd,
    string? ContenidoHtml,
    // El id del PDF es necesario para editar: el formulario lo reenvía y, si faltara, el PDF se quitaría.
    long? ContenidoPdfMediaId,
    string? ContenidoPdfUrl,
    string? PortadaUrl,
    string Categoria,
    string? Codigo,
    string? TipoProceso,
    string? Macroproceso,
    string? Proceso,
    string? Subproceso,
    string? PlantillaId,
    string EstadoAprobacion,
    int? AprobadoPorId,
    DateTime? AprobadoEn,
    int? AreaDestinoId,
    string? AreaDestino,
    int? CargoDestinoId,
    string? CargoDestino,
    string Estado,
    string Visibilidad,
    int CreadoPorId,
    DateTime CreadoEn,
    DateTime? ActualizadoEn,
    DateTime? PublicadoEn,
    IReadOnlyList<EtiquetaDto> Etiquetas,
    IReadOnlyList<BlogMediaDto> Media,
    IReadOnlyList<BlogApprovalDto> Validaciones,
    IReadOnlyList<AreaDestinoDto> AreasDestino,
    IReadOnlyList<CargoDestinoDto> CargosDestino);

public sealed record BlogListDto(
    IReadOnlyList<BlogSummaryDto> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record BlogSummaryDto(
    long Id,
    string Slug,
    string Titulo,
    string? Descripcion,
    string? PortadaUrl,
    string Categoria,
    string? Codigo,
    string? TipoProceso,
    string? Macroproceso,
    string? Proceso,
    string? Subproceso,
    string? PlantillaId,
    string EstadoAprobacion,
    int? AreaDestinoId,
    string? AreaDestino,
    int? CargoDestinoId,
    string? CargoDestino,
    string Estado,
    string Visibilidad,
    int CreadoPorId,
    DateTime CreadoEn,
    IReadOnlyList<EtiquetaDto> Etiquetas,
    IReadOnlyList<AreaDestinoDto> AreasDestino,
    IReadOnlyList<CargoDestinoDto> CargosDestino);

public sealed record AreaDestinoDto(int Id, string Nombre);
public sealed record CargoDestinoDto(int Id, int AreaId, string Nombre);
public sealed record EtiquetaDto(int Id, string Nombre, string Slug);
public sealed record BlogMediaDto(long Id, string NombreOriginal, string Url, string MimeType, long TamanoBytes);
/// <summary>Ruta en disco del PDF adjunto de un blog/documento, para servirlo como descarga.</summary>
public sealed record BlogPdfFileDto(string RutaStorage, string NombreOriginal, string MimeType);
/// <summary><c>Url</c> se arma con <c>EmailSettings:UrlFrontend</c> y abre el lector público del frontend.
/// <c>Codigo</c>: código de acceso en texto, solo para quien administra el enlace; null si no tiene o
/// si no se puede descifrar (enlaces anteriores al cambio o claves de Data Protection perdidas).</summary>
public sealed record BlogLinkDto(
    long Id, string Token, string Url, bool RequiereCodigo, string? Codigo, DateTime? ExpiraEn, int? MaxUsos, int Usos,
    bool Revocado, DateTime CreadoEn);
public sealed record BlogLinkCreatedDto(
    long Id, string Token, string Url, string? Codigo, DateTime? ExpiraEn, int? MaxUsos);
/// <summary><c>Codigo</c>: como en <see cref="BlogLinkDto"/>. <c>Usos</c>: lecturas hechas con el token.</summary>
public sealed record BlogInvitationDto(
    long Id, int? UsuarioId, string? Email, string Estado, bool Revocada, string Url,
    bool RequiereCodigo, string? Codigo, int? MaxUsos, int Usos,
    DateTime? ExpiraEn, DateTime CreadoEn, DateTime? AceptadaEn);
/// <summary><c>CorreoEnviado</c>: se dejó un correo en la bandeja de salida para el invitado (incluye el código).</summary>
public sealed record BlogInvitationCreatedDto(
    long Id, string Token, string Url, string? Codigo, int? MaxUsos, DateTime? ExpiraEn, bool CorreoEnviado);
/// <summary><c>ControlCambios</c>: historial de versiones publicadas, de la más antigua a la vigente.</summary>
public sealed record BlogReadDto(
    BlogSummaryDto Blog, string ContenidoMd, string ContenidoHtml, string? ContenidoPdfUrl,
    IReadOnlyList<BlogChangeLogEntryDto> ControlCambios);
/// <summary>
/// Fila del control de cambios: número de versión, fecha de la modificación, responsable (grupo revisor que la validó) y
/// descripción (la editada a mano o, si no hay, los apartados afectados).
/// </summary>
public sealed record BlogChangeLogEntryDto(
    long VersionId, string Version, DateTimeOffset Fecha, string? Responsable, string? Descripcion);
public sealed record BlogAcuseDto(int UsuarioId, DateTime EnteradoEn);
/// <summary>Total de contenidos de una categoría que el usuario vería en su listado (<c>GET /api/blogs?categoria=</c>).</summary>
public sealed record BlogCategoryCountDto(string Categoria, int Total);
public sealed record BlogViewerDto(int UsuarioId, int Veces, DateTime PrimeraVez, DateTime UltimaVez);
public sealed record BlogViewStatsDto(
    long BlogId,
    int TotalVistas,
    int VistasAnonimas,
    IReadOnlyList<BlogViewerDto> Vistas);

public sealed record BlogTemplateFonts(string Titulo, string Subtitulo, string Contenido);
public sealed record BlogTemplateHeadingSizes(double H1, double H2, double H3, double H4, double H5, double H6);
public sealed record BlogTemplateColors(
    string Texto,
    string Enlaces,
    string Acento,
    string Primario,
    string TablaEncabezadoFondo,
    string TablaEncabezadoTexto,
    string TablaBorde,
    string TablaFilaAlterna,
    string CitaFondo);
public sealed record BlogTemplateHeadingColors(string H1, string H2, string H3, string H4, string H5, string H6);
/// <summary>Espaciado del contenido. Todas las medidas en em, salvo <c>AnchoContenido</c> (rem).</summary>
public sealed record BlogTemplateSpacing(
    double Interlineado,
    double EspacioParrafo,
    double EspacioBloques,
    double EspacioListas,
    double SangriaListas,
    double AnchoContenido);
/// <summary><c>Proceso</c> va al final con valor por defecto: las plantillas guardadas antes lo muestran.</summary>
public sealed record BlogTemplateHeader(
    bool Titulo, bool Descripcion, bool Codigo, bool TipoProceso,
    bool Macroproceso, bool Subproceso, bool Estado, bool Proceso = true,
    // Tabla de control de cambios al final del documento; las plantillas anteriores la muestran.
    bool ControlCambios = true);
/// <summary>Estilo de las tablas Markdown. <c>TamanoFuente</c> y <c>RadioBorde</c> en rem; <c>GrosorBorde</c> en px.</summary>
public sealed record BlogTemplateTable(
    string Estilo,
    string Densidad,
    double TamanoFuente,
    double GrosorBorde,
    double RadioBorde,
    bool AnchoCompleto,
    bool ResaltarFila,
    bool EncabezadoNegrita,
    string EncabezadoTransformacion,
    string EncabezadoAlineacion);
/// <summary>Estilo común de los títulos h1–h6. Espaciado de letras y márgenes en em.</summary>
public sealed record BlogTemplateHeadingStyle(
    int PesoFuente,
    double AlturaLinea,
    double EspaciadoLetras,
    string Transformacion,
    double MargenSuperior,
    double MargenInferior,
    string Decoracion,
    bool Numeracion,
    // Ajustes por nivel; null en plantillas anteriores (el frontend los toma de los valores generales).
    BlogTemplateHeadingLevels? Niveles = null);
/// <summary>Estilo propio de un nivel de título. <c>Alineacion</c> "heredar" sigue la alineación del contenido.</summary>
public sealed record BlogTemplateHeadingLevel(
    int PesoFuente, string Transformacion, string Decoracion, string Alineacion, bool Cursiva);
public sealed record BlogTemplateHeadingLevels(
    BlogTemplateHeadingLevel H1, BlogTemplateHeadingLevel H2, BlogTemplateHeadingLevel H3,
    BlogTemplateHeadingLevel H4, BlogTemplateHeadingLevel H5, BlogTemplateHeadingLevel H6);
public sealed record BlogTemplateQuote(string Estilo, bool Cursiva);
/// <summary>Controles del visor de PDF (ngx-extended-pdf-viewer) para contenidos con <c>ContenidoPdfMediaId</c>.</summary>
public sealed record BlogTemplatePdfViewer(
    // Con Markdown y PDF a la vez, cuál se muestra al entrar ("pdf" o "markdown"); quien lee puede cambiar de pestaña.
    string ContenidoInicial,
    bool MostrarBarraHerramientas,
    bool PermitirImprimir,
    bool PermitirDescargar,
    bool PermitirCopiarTexto,
    bool MostrarIndice,
    bool MostrarBuscador,
    bool PermitirRotar,
    bool MostrarControlesZoom,
    bool MostrarNavegacionPaginas,
    bool PermitirModoPresentacion,
    string ZoomInicial);

public sealed record BlogTemplateDto(
    string Id,
    string Nombre,
    bool MostrarIndice,
    string TocPosition,
    BlogTemplateFonts Fuentes,
    double ParagraphFontSize,
    BlogTemplateHeadingSizes Headings,
    BlogTemplateColors ColoresClaro,
    BlogTemplateColors ColoresOscuro,
    BlogTemplateHeadingColors ColoresEncabezadosClaro,
    BlogTemplateHeadingColors ColoresEncabezadosOscuro,
    BlogTemplateSpacing Espaciado,
    BlogTemplateHeader Encabezado,
    string HeaderStyle,
    string EstadoStyle,
    string Densidad,
    BlogTemplateTable Tabla,
    BlogTemplateHeadingStyle EstiloTitulos,
    BlogTemplateQuote Citas,
    string AlineacionContenido,
    BlogTemplatePdfViewer PdfViewer,
    DateTime CreadoEn,
    DateTime ActualizadoEn);

/// <summary>Cuerpo de creación y de reemplazo (PUT) de una plantilla; ambos comparten la misma forma.</summary>
public sealed record BlogTemplateRequest(
    string Nombre,
    bool MostrarIndice,
    string TocPosition,
    BlogTemplateFonts Fuentes,
    double ParagraphFontSize,
    BlogTemplateHeadingSizes Headings,
    BlogTemplateColors ColoresClaro,
    BlogTemplateColors ColoresOscuro,
    BlogTemplateHeadingColors ColoresEncabezadosClaro,
    BlogTemplateHeadingColors ColoresEncabezadosOscuro,
    BlogTemplateSpacing Espaciado,
    BlogTemplateHeader Encabezado,
    string HeaderStyle,
    string EstadoStyle,
    string Densidad,
    BlogTemplateTable Tabla,
    BlogTemplateHeadingStyle EstiloTitulos,
    BlogTemplateQuote Citas,
    string AlineacionContenido,
    BlogTemplatePdfViewer PdfViewer);

/// <summary>Identifica a un usuario que validó un documento y la fecha de validación.</summary>
public sealed record BlogApprovalDto(int UsuarioId, DateTimeOffset ValidadoEn);
public sealed record BlogVersionReviewerDto(int UsuarioId, DateTimeOffset? ValidadoEn);
/// <summary><c>Etiqueta</c>: número de versión visible y editable (p. ej. "2.1.2"); <c>Numero</c> es el consecutivo interno.</summary>
public sealed record BlogVersionDto(
    long Id,
    long BlogId,
    int Numero,
    string? Etiqueta,
    string Estado,
    string Titulo,
    string? Descripcion,
    string ContenidoMd,
    string? PortadaUrl,
    long? ContenidoPdfMediaId,
    string? ContenidoPdfUrl,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<long> MediaIds,
    int ModificadoPorId,
    DateTimeOffset ModificadoEn,
    int? GrupoId,
    string GrupoNombre,
    IReadOnlyList<string> ApartadosAfectados,
    IReadOnlyList<BlogVersionReviewerDto> Revisores,
    string? DescripcionCambio = null);
public sealed record UpdateVersionLabelRequest(string Etiqueta);
/// <summary><c>Descripcion</c> vacía o null vuelve a usar los apartados afectados en el control de cambios.</summary>
public sealed record UpdateVersionChangeDescriptionRequest(string? Descripcion);
/// <summary><c>Etiqueta</c> opcional para la copia; si se omite, se asigna "{Numero}.0.0".</summary>
public sealed record DuplicateVersionRequest(string? Etiqueta = null);
public sealed record BlogVersionListDto(
    IReadOnlyList<BlogVersionDto> Items,
    int Page,
    int PageSize,
    int Total);
public sealed record ReviewGroupDto(int Id, string Nombre, bool Activo, IReadOnlyList<int> UsuarioIds);
public sealed record CreateReviewGroupRequest(string Nombre);
public sealed record UpdateReviewGroupRequest(string Nombre, bool Activo);
public sealed record CreateBlogVersionRequest(
    string Titulo,
    string? Descripcion,
    string ContenidoMd,
    string? PortadaUrl,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<long>? MediaIds,
    int GrupoRevisionId,
    IReadOnlyList<string> ApartadosAfectados,
    long? ContenidoPdfMediaId = null);
public sealed record BlogAccessInfo(
    long Id,
    int CreadoPorId,
    string Categoria,
    string EstadoAprobacion,
    string Estado,
    string Visibilidad,
    IReadOnlyList<int> AreaDestinoIds,
    IReadOnlyList<int> CargoDestinoIds);

public sealed record CreateBlogRequest(
    string Titulo,
    string? Descripcion,
    string ContenidoMd,
    string? PortadaUrl,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<long>? MediaIds = null,
    string Categoria = BlogCategories.Blog,
    string? Codigo = null,
    string? TipoProceso = null,
    string? Macroproceso = null,
    string? Subproceso = null,
    string? PlantillaId = null,
    long? ContenidoPdfMediaId = null,
    int? AreaDestinoId = null,
    int? CargoDestinoId = null,
    IReadOnlyList<int>? AreaDestinoIds = null,
    IReadOnlyList<int>? CargoDestinoIds = null,
    int? GrupoRevisionId = null,
    IReadOnlyList<string>? ApartadosAfectados = null,
    string? Proceso = null,
    // Documentos: true guarda una versión BORRADOR sin enviarla a validación ni publicarla.
    bool Borrador = false);

public sealed record UpdateBlogRequest(
    string Titulo,
    string? Descripcion,
    string ContenidoMd,
    string? PortadaUrl,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<long>? MediaIds = null,
    string? Codigo = null,
    string? TipoProceso = null,
    string? Macroproceso = null,
    string? Subproceso = null,
    string? PlantillaId = null,
    long? ContenidoPdfMediaId = null,
    int? GrupoRevisionId = null,
    IReadOnlyList<string>? ApartadosAfectados = null,
    string? Proceso = null,
    // Documentos: true guarda una versión BORRADOR sin enviarla a validación ni publicarla.
    bool Borrador = false);

public sealed record UpdateBlogStateRequest(string Estado);
public sealed record UpdateBlogVisibilityRequest(string Visibilidad);
/// <summary><c>PlantillaId</c> null quita la plantilla (estilo por defecto).</summary>
public sealed record UpdateBlogTemplateRequest(string? PlantillaId);
public sealed record UpdateBlogAudienceRequest(
    IReadOnlyList<int>? AreaDestinoIds,
    IReadOnlyList<int>? CargoDestinoIds,
    /// <summary>Opcional: PRIVADO, INVITADOS o PUBLICO. Si se omite, se conserva la actual.</summary>
    string? Visibilidad = null);
public sealed record CreateEtiquetaRequest(string Nombre);
public sealed record CreateBlogLinkRequest(DateTimeOffset? ExpiraEn, int? MaxUsos, string? Codigo);
/// <summary>
/// <c>Codigo</c>: obligatorio si la invitación es por <c>Email</c>; se envía en el correo y se pide al abrirla.
/// <c>MaxUsos</c>: máximo de lecturas con el token (null = ilimitadas).
/// </summary>
public sealed record CreateBlogInvitationRequest(
    int? UsuarioId, string? Email, DateTimeOffset? ExpiraEn, string? Codigo = null, int? MaxUsos = null);
public sealed record AcceptBlogInvitationRequest(string Token);
public sealed record BlogQuery(
    int Page = 1,
    int PageSize = 20,
    string? Etiqueta = null,
    string? Estado = null,
    string? Search = null,
    string? Categoria = null,
    // Filtra por varias categorías a la vez (una sola consulta); usado por la búsqueda global.
    // Si se indica junto con Categoria, prevalece esta lista.
    IReadOnlyCollection<string>? Categorias = null);

public sealed class BlogMapping
{
    public static BlogAccessInfo ToAccessInfo(Blog blog) =>
        new(blog.Id, blog.CreadoPorId, blog.Categoria, blog.EstadoAprobacion,
            blog.Estado, blog.Visibilidad,
            blog.AreasDestino.Select(x => x.AreaId).ToArray(),
            blog.CargosDestino.Select(x => x.CargoId).ToArray());

    public static BlogAccessInfo ToAccessInfo(BlogDto blog) =>
        new(blog.Id, blog.CreadoPorId, blog.Categoria, blog.EstadoAprobacion,
            blog.Estado, blog.Visibilidad,
            blog.AreasDestino.Select(x => x.Id).ToArray(),
            blog.CargosDestino.Select(x => x.Id).ToArray());

    public static string? ResolvePdfUrl(long? pdfMediaId, IEnumerable<BlogMedia> media) =>
        pdfMediaId is null
            ? null
            : media.Where(x => x.Id == pdfMediaId)
                .Select(x => $"/uploads/blog-media/{Path.GetFileName(x.RutaStorage)}")
                .FirstOrDefault();

    public static BlogDto ToDto(Blog blog, Func<string, string>? renderMarkdown = null) =>
        new(
            blog.Id,
            blog.Slug,
            blog.Titulo,
            blog.Descripcion,
            blog.ContenidoMd,
            renderMarkdown?.Invoke(blog.ContenidoMd),
            blog.ContenidoPdfMediaId,
            ResolvePdfUrl(blog.ContenidoPdfMediaId, blog.Media),
            blog.PortadaUrl,
            blog.Categoria,
            blog.Codigo,
            blog.TipoProceso,
            blog.Macroproceso,
            blog.Proceso,
            blog.Subproceso,
            blog.PlantillaId,
            blog.EstadoAprobacion,
            blog.AprobadoPorId,
            blog.AprobadoEn,
            blog.AreaDestinoId,
            blog.AreaDestino?.Nombre ?? blog.AreaDestinoTexto,
            blog.CargoDestinoId,
            blog.CargoDestino?.Nombre ?? blog.CargoDestinoTexto,
            blog.Estado,
            blog.Visibilidad,
            blog.CreadoPorId,
            blog.CreadoEn,
            blog.ActualizadoEn,
            blog.PublicadoEn,
            blog.BlogEtiquetas.Select(x => new EtiquetaDto(x.Etiqueta.Id, x.Etiqueta.Nombre, x.Etiqueta.Slug)).ToArray(),
            blog.Media.Select(x => new BlogMediaDto(x.Id, x.NombreOriginal, $"/uploads/blog-media/{Path.GetFileName(x.RutaStorage)}", x.MimeType, x.TamanoBytes)).ToArray(),
            blog.Aprobaciones.OrderBy(x => x.ValidadoEn)
                .Select(x => new BlogApprovalDto(
                    x.UsuarioId, new DateTimeOffset(x.ValidadoEn, TimeSpan.Zero))).ToArray(),
            blog.AreasDestino.OrderBy(x => x.Area.Nombre)
                .Select(x => new AreaDestinoDto(x.AreaId, x.Area.Nombre)).ToArray(),
            blog.CargosDestino.OrderBy(x => x.Cargo.Nombre)
                .Select(x => new CargoDestinoDto(x.CargoId, x.Cargo.AreaId, x.Cargo.Nombre)).ToArray());

    public static BlogSummaryDto ToSummary(Blog blog) =>
        new(
            blog.Id,
            blog.Slug,
            blog.Titulo,
            blog.Descripcion,
            blog.PortadaUrl,
            blog.Categoria,
            blog.Codigo,
            blog.TipoProceso,
            blog.Macroproceso,
            blog.Proceso,
            blog.Subproceso,
            blog.PlantillaId,
            blog.EstadoAprobacion,
            blog.AreaDestinoId,
            blog.AreaDestino?.Nombre ?? blog.AreaDestinoTexto,
            blog.CargoDestinoId,
            blog.CargoDestino?.Nombre ?? blog.CargoDestinoTexto,
            blog.Estado,
            blog.Visibilidad,
            blog.CreadoPorId,
            blog.CreadoEn,
            blog.BlogEtiquetas.Select(x => new EtiquetaDto(x.Etiqueta.Id, x.Etiqueta.Nombre, x.Etiqueta.Slug)).ToArray(),
            blog.AreasDestino.OrderBy(x => x.Area.Nombre)
                .Select(x => new AreaDestinoDto(x.AreaId, x.Area.Nombre)).ToArray(),
            blog.CargosDestino.OrderBy(x => x.Cargo.Nombre)
                .Select(x => new CargoDestinoDto(x.CargoId, x.Cargo.AreaId, x.Cargo.Nombre)).ToArray());
}

public interface IBlogService
{
    Task<BlogDto> CreateAsync(int userId, CreateBlogRequest request, CancellationToken cancellationToken);
    Task<BlogDto?> GetByIdAsync(long id, CancellationToken cancellationToken);
    /// <summary>Archivo en disco del PDF adjunto (<c>ContenidoPdfMediaId</c>), para descargarlo. Null si no tiene.</summary>
    Task<BlogPdfFileDto?> GetContenidoPdfFileAsync(long id, CancellationToken cancellationToken);
    Task<BlogListDto> ListAsync(BlogQuery query, int? creatorId, CancellationToken cancellationToken, int? viewerId = null);
    /// <summary>
    /// Conteo por categoría con los mismos filtros que <see cref="ListAsync"/>: solo las categorías indicadas y,
    /// con <paramref name="viewerId"/>, sin lo PRIVADO ajeno (salvo a quien deba validarlo).
    /// </summary>
    Task<IReadOnlyList<BlogCategoryCountDto>> CountByCategoryAsync(
        IReadOnlyCollection<string> categories, int? viewerId, CancellationToken cancellationToken);
    Task<BlogListDto> ListPendingApprovalsAsync(BlogQuery query, int userId, CancellationToken cancellationToken);
    Task<BlogVersionListDto> ListPendingVersionsAsync(BlogQuery query, int userId, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(long id, int userId, UpdateBlogRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken);
    Task<bool> SetStateAsync(long id, string state, CancellationToken cancellationToken);
    Task<bool> ApproveAsync(long id, int userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BlogVersionDto>?> GetVersionsAsync(long id, int userId, CancellationToken cancellationToken);
    Task<bool> IsVersionReviewerAsync(long id, int userId, CancellationToken cancellationToken);
    Task<BlogVersionDto?> CreateVersionAsync(long id, int userId, CreateBlogVersionRequest request, CancellationToken cancellationToken);
    Task<BlogVersionDto?> ApproveVersionAsync(long id, long versionId, int userId, CancellationToken cancellationToken);
    Task<BlogVersionDto?> PublishVersionAsync(long id, long versionId, int userId, CancellationToken cancellationToken);
    Task<BlogVersionDto?> ReactivateVersionAsync(long id, long versionId, int userId, CancellationToken cancellationToken);
    /// <summary>Cambia el número visible de una versión (p. ej. de 2.0.1 a 2.1.2). No toca su contenido ni su estado.</summary>
    Task<BlogVersionDto?> SetVersionLabelAsync(long id, long versionId, string etiqueta, CancellationToken cancellationToken);
    /// <summary>Crea un BORRADOR copiando el contenido, grupo y apartados de una versión existente.</summary>
    Task<BlogVersionDto?> DuplicateVersionAsync(long id, long versionId, int userId, string? etiqueta, CancellationToken cancellationToken);
    /// <summary>Envía un BORRADOR a validación (o publica la circular sin grupo) sin pasar por el editor.</summary>
    Task<BlogVersionDto?> SubmitDraftVersionAsync(long id, long versionId, CancellationToken cancellationToken);
    /// <summary>Borrado lógico de una versión; la versión PUBLICADA vigente no puede eliminarse (409).</summary>
    Task<bool> DeleteVersionAsync(long id, long versionId, int userId, CancellationToken cancellationToken);
    /// <summary>Edita la descripción de la modificación (control de cambios). No crea versión ni pasa por revisión.</summary>
    Task<BlogVersionDto?> SetVersionChangeDescriptionAsync(
        long id, long versionId, string? descripcion, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReviewGroupDto>> GetReviewGroupsAsync(int actorId, CancellationToken cancellationToken);
    Task<ReviewGroupDto?> GetReviewGroupAsync(int actorId, int groupId, CancellationToken cancellationToken);
    Task<ReviewGroupDto> CreateReviewGroupAsync(int actorId, CreateReviewGroupRequest request, CancellationToken cancellationToken);
    Task<ReviewGroupDto?> UpdateReviewGroupAsync(int actorId, int groupId, UpdateReviewGroupRequest request, CancellationToken cancellationToken);
    Task<bool> AddReviewGroupMemberAsync(int actorId, int groupId, int userId, CancellationToken cancellationToken);
    Task<bool> RemoveReviewGroupMemberAsync(int actorId, int groupId, int userId, CancellationToken cancellationToken);
    Task<BlogListDto> ListAvailableDocumentsAsync(BlogQuery query, int userId, CancellationToken cancellationToken);
    Task<bool> SetVisibilityAsync(long id, string visibility, CancellationToken cancellationToken);
    /// <summary>Cambia solo la plantilla visual: no crea versión ni pasa por revisión.</summary>
    Task<bool> SetTemplateAsync(long id, string? plantillaId, CancellationToken cancellationToken);
    Task<bool> SetAudienceAsync(long id, UpdateBlogAudienceRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<EtiquetaDto>> GetTagsAsync(CancellationToken cancellationToken);
    Task<EtiquetaDto> CreateTagAsync(string name, CancellationToken cancellationToken);
    Task<BlogMediaDto> UploadMediaAsync(int userId, IFormFile file, CancellationToken cancellationToken);
    Task<IReadOnlyList<BlogLinkDto>> GetLinksAsync(long blogId, CancellationToken cancellationToken);
    Task<BlogLinkCreatedDto> CreateLinkAsync(long blogId, int userId, CreateBlogLinkRequest request, CancellationToken cancellationToken);
    Task<bool> RevokeLinkAsync(long blogId, long linkId, CancellationToken cancellationToken);
    /// <summary>Borra el enlace definitivamente: deja de funcionar y desaparece del listado.</summary>
    Task<bool> DeleteLinkAsync(long blogId, long linkId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BlogInvitationDto>> GetInvitationsAsync(long blogId, CancellationToken cancellationToken);
    Task<BlogInvitationCreatedDto> CreateInvitationAsync(long blogId, int inviterId, CreateBlogInvitationRequest request, CancellationToken cancellationToken);
    Task<bool> RevokeInvitationAsync(long blogId, long invitationId, CancellationToken cancellationToken);
    /// <summary>Borra la invitación definitivamente: su enlace deja de funcionar y desaparece del listado.</summary>
    Task<bool> DeleteInvitationAsync(long blogId, long invitationId, CancellationToken cancellationToken);
    Task<bool> AcceptInvitationAsync(int userId, string? email, string token, CancellationToken cancellationToken);
    /// <summary>Lectura con el token de una invitación: 200, 404 (no válida) o 409 (aún no publicado).</summary>
    /// <remarks>Además: 403 (falta el código o es incorrecto) y 410 (se agotaron las lecturas).</remarks>
    Task<(int StatusCode, BlogReadDto? Blog)> ReadByInvitationAsync(string token, string? code, int? userId, string? ip, CancellationToken cancellationToken);
    Task<BlogReadDto?> ReadBySlugAsync(string slug, int? userId, string? ip, CancellationToken cancellationToken);
    Task<(int StatusCode, BlogReadDto? Blog)> ReadByTokenAsync(string token, string? code, int? userId, string? ip, CancellationToken cancellationToken);
    Task<BlogViewStatsDto?> GetViewStatsAsync(long blogId, CancellationToken cancellationToken);
    Task<BlogAcuseDto?> RegistrarAcuseAsync(long blogId, int userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BlogAcuseDto>?> GetAcusesAsync(long blogId, CancellationToken cancellationToken);
}

public interface IBlogTemplateService
{
    Task<IReadOnlyList<BlogTemplateDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<BlogTemplateDto?> GetByIdAsync(string id, CancellationToken cancellationToken);
    Task<BlogTemplateDto> CreateAsync(BlogTemplateRequest request, CancellationToken cancellationToken);
    Task<BlogTemplateDto?> UpdateAsync(string id, BlogTemplateRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken);
}

public interface IBlogPermissionService
{
    Task<bool> HasAsync(int userId, string permission, CancellationToken cancellationToken);
    Task<bool> IsAuthorOrHasAsync(long blogId, int userId, string permission, CancellationToken cancellationToken);
}

public interface IBlogAccessService
{
    Task<(bool Allowed, string Method, long? LinkId)> PuedeVerAsync(BlogAccessInfo blog, int? userId, string? token, string? code, CancellationToken cancellationToken);
    Task<UsuarioOrganizacion?> GetUserOrganizationAsync(int userId, CancellationToken cancellationToken);
}

public sealed record UsuarioOrganizacion(int? AreaId, int? CargoId);

public interface IMarkdownRenderer
{
    string Render(string markdown);
}

public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken);
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken);
}

