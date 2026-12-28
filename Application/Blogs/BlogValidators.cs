using FluentValidation;
using ApiRespaldoDocumental.Domain.Blogs;

namespace ApiRespaldoDocumental.Application.Blogs;

public sealed class CreateBlogValidator : AbstractValidator<CreateBlogRequest>
{
    public CreateBlogValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(250);
        RuleFor(x => x.Descripcion).MaximumLength(500);
        RuleFor(x => x.ContenidoMd).Cascade(CascadeMode.Stop).NotNull().Must(x => x.Length <= 1_048_576)
            .WithMessage("El contenido Markdown no puede superar 1 MB.");
        RuleFor(x => x.PortadaUrl).MaximumLength(500);
        RuleFor(x => x.Etiquetas).NotNull();
        RuleForEach(x => x.Etiquetas).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Categoria).Must(BlogRequestRules.IsValidCategory).WithMessage("La categoría no es válida.");
        RuleFor(x => x.Codigo).MaximumLength(50);
        RuleFor(x => x.TipoProceso).MaximumLength(100);
        RuleFor(x => x.Macroproceso).MaximumLength(150);
        RuleFor(x => x.Proceso).MaximumLength(150);
        RuleFor(x => x.Subproceso).MaximumLength(150);
        RuleFor(x => x.PlantillaId).MaximumLength(32);
        RuleFor(x => x.ContenidoPdfMediaId).GreaterThan(0).When(x => x.ContenidoPdfMediaId.HasValue);
        RuleFor(x => x.AreaDestinoIds).Must(BlogRequestRules.HasValidIds)
            .WithMessage("Los IDs de áreas deben ser positivos y no repetirse.");
        RuleFor(x => x.CargoDestinoIds).Must(BlogRequestRules.HasValidIds)
            .WithMessage("Los IDs de cargos deben ser positivos y no repetirse.");
        // Las circulares solo requieren grupo revisor (y por tanto apartados) si se envía uno; el resto de documentos siempre lo requiere.
        // Un borrador puede guardarse sin grupo ni apartados: se exigen al enviarlo a validación.
        RuleFor(x => x.GrupoRevisionId).GreaterThan(0)
            .When(x => !x.Borrador && !string.IsNullOrWhiteSpace(x.Categoria) &&
                       BlogCategories.NeedsReviewGroup(x.Categoria.Trim().ToUpperInvariant(), x.GrupoRevisionId.HasValue))
            .WithMessage("Selecciona un grupo de revisión para el documento.");
        RuleFor(x => x.GrupoRevisionId).GreaterThan(0).When(x => x.Borrador && x.GrupoRevisionId.HasValue);
        RuleFor(x => x.ApartadosAfectados).Must(BlogRequestRules.HasRequiredSections)
            .When(x => !x.Borrador && !string.IsNullOrWhiteSpace(x.Categoria) &&
                       BlogCategories.NeedsReviewGroup(x.Categoria.Trim().ToUpperInvariant(), x.GrupoRevisionId.HasValue))
            .WithMessage("Indica al menos un apartado afectado, sin duplicados y de hasta 150 caracteres.");
        RuleFor(x => x.ApartadosAfectados).Must(BlogRequestRules.HasValidSections)
            .When(x => x.Borrador)
            .WithMessage("Los apartados afectados no pueden repetirse ni superar 150 caracteres.");
        RuleFor(x => x).Must(BlogRequestRules.HasValidAudience)
            .WithMessage("Solo los documentos pueden tener áreas o cargos destino.");
    }
}

public sealed class UpdateBlogValidator : AbstractValidator<UpdateBlogRequest>
{
    public UpdateBlogValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(250);
        RuleFor(x => x.Descripcion).MaximumLength(500);
        RuleFor(x => x.ContenidoMd).Cascade(CascadeMode.Stop).NotNull().Must(x => x.Length <= 1_048_576)
            .WithMessage("El contenido Markdown no puede superar 1 MB.");
        RuleFor(x => x.PortadaUrl).MaximumLength(500);
        RuleFor(x => x.Etiquetas).NotNull();
        RuleForEach(x => x.Etiquetas).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Codigo).MaximumLength(50);
        RuleFor(x => x.TipoProceso).MaximumLength(100);
        RuleFor(x => x.Macroproceso).MaximumLength(150);
        RuleFor(x => x.Proceso).MaximumLength(150);
        RuleFor(x => x.Subproceso).MaximumLength(150);
        RuleFor(x => x.PlantillaId).MaximumLength(32);
        RuleFor(x => x.GrupoRevisionId).GreaterThan(0).When(x => x.GrupoRevisionId.HasValue);
        RuleFor(x => x.ContenidoPdfMediaId).GreaterThan(0).When(x => x.ContenidoPdfMediaId.HasValue);
        RuleFor(x => x.ApartadosAfectados).Must(BlogRequestRules.HasValidSections)
            .When(x => x.ApartadosAfectados is not null);
    }

}

public sealed class UpdateBlogAudienceValidator : AbstractValidator<UpdateBlogAudienceRequest>
{
    public UpdateBlogAudienceValidator()
    {
        RuleFor(x => x.AreaDestinoIds).Must(BlogRequestRules.HasValidIds)
            .WithMessage("Los IDs de áreas deben ser positivos y no repetirse.");
        RuleFor(x => x.CargoDestinoIds).Must(BlogRequestRules.HasValidIds)
            .WithMessage("Los IDs de cargos deben ser positivos y no repetirse.");
        RuleFor(x => x.Visibilidad)
            .Must(v => v!.Trim().ToUpperInvariant() is BlogVisibilities.Private or BlogVisibilities.Invited or BlogVisibilities.Public)
            .When(x => x.Visibilidad is not null)
            .WithMessage("visibilidad no es válida (PRIVADO, INVITADOS o PUBLICO).");
    }
}

internal static class BlogRequestRules
{
    public static bool IsValidCategory(string category) =>
        !string.IsNullOrWhiteSpace(category) &&
        category.Trim().ToUpperInvariant() is BlogCategories.Blog or BlogCategories.Circulars or
            BlogCategories.Manuals or BlogCategories.Procedures or BlogCategories.Policies or
            BlogCategories.Codes or BlogCategories.Regulations or BlogCategories.Guidelines or
            BlogCategories.Guides or BlogCategories.Plans or BlogCategories.Programs;

    public static bool HasValidAudience(CreateBlogRequest request) =>
        !IsValidCategory(request.Categoria) ||
        BlogCategories.SupportsAudienceTargeting(request.Categoria.Trim().ToUpperInvariant()) ||
        (!request.AreaDestinoId.HasValue && !request.CargoDestinoId.HasValue &&
         (request.AreaDestinoIds is null || request.AreaDestinoIds.Count == 0) &&
         (request.CargoDestinoIds is null || request.CargoDestinoIds.Count == 0));

    public static bool HasValidIds(IReadOnlyList<int>? ids) =>
        ids is null || (ids.All(id => id > 0) && ids.Distinct().Count() == ids.Count);

    public static bool HasRequiredSections(IReadOnlyList<string>? sections) =>
        sections is { Count: > 0 } && HasValidSections(sections);

    public static bool HasValidSections(IReadOnlyList<string>? sections) =>
        sections is null ||
        (sections.All(x => !string.IsNullOrWhiteSpace(x) && x.Trim().Length <= 150) &&
         sections.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == sections.Count);
}

public sealed class CreateBlogVersionValidator : AbstractValidator<CreateBlogVersionRequest>
{
    public CreateBlogVersionValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(250);
        RuleFor(x => x.Descripcion).MaximumLength(500);
        RuleFor(x => x.ContenidoMd).Cascade(CascadeMode.Stop).NotNull().Must(x => x.Length <= 1_048_576)
            .WithMessage("El contenido Markdown no puede superar 1 MB.");
        RuleFor(x => x.PortadaUrl).MaximumLength(500);
        RuleFor(x => x.Etiquetas).NotNull();
        RuleForEach(x => x.Etiquetas).NotEmpty().MaximumLength(60);
        RuleFor(x => x.GrupoRevisionId).GreaterThan(0);
        RuleFor(x => x.ApartadosAfectados).Must(BlogRequestRules.HasRequiredSections)
            .WithMessage("Indica al menos un apartado afectado, sin duplicados y de hasta 150 caracteres.");
        RuleFor(x => x.ContenidoPdfMediaId).GreaterThan(0).When(x => x.ContenidoPdfMediaId.HasValue);
    }
}

public sealed class CreateEtiquetaValidator : AbstractValidator<CreateEtiquetaRequest>
{
    public CreateEtiquetaValidator() =>
        RuleFor(x => x.Nombre).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(60);
}

public sealed class CreateBlogLinkValidator : AbstractValidator<CreateBlogLinkRequest>
{
    public CreateBlogLinkValidator()
    {
        RuleFor(x => x.MaxUsos).GreaterThan(0).When(x => x.MaxUsos.HasValue);
        RuleFor(x => x.ExpiraEn).GreaterThan(DateTimeOffset.UtcNow).When(x => x.ExpiraEn.HasValue);
        RuleFor(x => x.Codigo).MaximumLength(128);
        RuleFor(x => x.Codigo).NotEmpty().When(x => x.Codigo is not null);
        RuleFor(x => x.Codigo)
            .Must(x => x is null || System.Text.Encoding.UTF8.GetByteCount(x) <= 72)
            .WithMessage("El código no puede superar 72 bytes UTF-8.");
    }
}

public sealed class CreateBlogInvitationValidator : AbstractValidator<CreateBlogInvitationRequest>
{
    public CreateBlogInvitationValidator()
    {
        RuleFor(x => x).Must(x => x.UsuarioId.HasValue ^ !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Indica exactamente un UsuarioId o un Email.");
        RuleFor(x => x.UsuarioId).GreaterThan(0).When(x => x.UsuarioId.HasValue);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.ExpiraEn).GreaterThan(DateTimeOffset.UtcNow).When(x => x.ExpiraEn.HasValue);
        RuleFor(x => x.Codigo)
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Las invitaciones por correo requieren un código de acceso.");
        RuleFor(x => x.Codigo).NotEmpty().When(x => x.Codigo is not null);
        RuleFor(x => x.Codigo).MaximumLength(128);
        RuleFor(x => x.Codigo)
            .Must(x => x is null || System.Text.Encoding.UTF8.GetByteCount(x) <= 72)
            .WithMessage("El código no puede superar 72 bytes UTF-8.");
        RuleFor(x => x.MaxUsos).GreaterThan(0).When(x => x.MaxUsos.HasValue)
            .WithMessage("El máximo de lecturas debe ser mayor que cero.");
    }
}

public sealed class BlogTemplateRequestValidator : AbstractValidator<BlogTemplateRequest>
{
    private static readonly string[] TocPositions = ["lateral", "superior", "dividido"];
    private static readonly string[] HeaderStyles = ["tarjeta", "minimo", "insignias", "banner", "centrado"];
    private static readonly string[] EstadoStyles = ["tarjeta", "compacta", "apilada", "minimo", "banner"];
    private static readonly string[] Densities = ["compacta", "normal", "amplia"];
    private static readonly string[] TableStyles = ["cuadricula", "rayada", "horizontal", "minima", "tarjeta"];
    private static readonly string[] TextAligns = ["izquierda", "centro", "derecha"];
    private static readonly string[] ContentAligns = ["izquierda", "centro", "derecha", "justificado"];
    private static readonly string[] TextTransforms = ["ninguna", "mayusculas", "capitalizar"];
    private static readonly string[] HeadingDecorations = ["ninguna", "subrayado", "barra", "fondo"];
    private static readonly string[] HeadingAligns = ["heredar", "izquierda", "centro", "derecha"];

    private static bool HasValidHeadingLevels(BlogTemplateHeadingLevels? levels) =>
        levels is not null &&
        new[] { levels.H1, levels.H2, levels.H3, levels.H4, levels.H5, levels.H6 }.All(level =>
            level is not null &&
            level.PesoFuente is >= 100 and <= 900 &&
            TextTransforms.Contains(level.Transformacion) &&
            HeadingDecorations.Contains(level.Decoracion) &&
            HeadingAligns.Contains(level.Alineacion));
    private static readonly string[] QuoteStyles = ["barra", "tarjeta", "minima", "destacada"];
    private static readonly string[] PdfZooms = ["auto", "page-fit", "page-width", "75", "100", "125", "150", "200"];
    private static readonly string[] PdfContentPriorities = ["pdf", "markdown"];

    public BlogTemplateRequestValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(150);
        RuleFor(x => x.TocPosition).Must(x => TocPositions.Contains(x)).WithMessage("tocPosition no es válido.");
        RuleFor(x => x.HeaderStyle).Must(x => HeaderStyles.Contains(x)).WithMessage("headerStyle no es válido.");
        RuleFor(x => x.EstadoStyle).Must(x => EstadoStyles.Contains(x)).WithMessage("estadoStyle no es válido.");
        RuleFor(x => x.Densidad).Must(x => Densities.Contains(x)).WithMessage("densidad no es válida.");
        RuleFor(x => x.AlineacionContenido).Must(x => ContentAligns.Contains(x))
            .WithMessage("alineacionContenido no es válida (izquierda, centro, derecha o justificado).");
        RuleFor(x => x.ParagraphFontSize).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Fuentes).NotNull();
        RuleFor(x => x.ColoresClaro).NotNull().SetValidator(new ColorsValidator("coloresClaro"));
        RuleFor(x => x.ColoresOscuro).NotNull().SetValidator(new ColorsValidator("coloresOscuro"));
        RuleFor(x => x.ColoresEncabezadosClaro).NotNull();
        RuleFor(x => x.ColoresEncabezadosOscuro).NotNull();
        RuleFor(x => x.Encabezado).NotNull();
        RuleFor(x => x.Espaciado).NotNull()
            .DependentRules(() =>
            {
                RuleFor(x => x.Espaciado.Interlineado).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Espaciado.EspacioParrafo).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Espaciado.EspacioBloques).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Espaciado.EspacioListas).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Espaciado.SangriaListas).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Espaciado.AnchoContenido).GreaterThanOrEqualTo(0);
            });
        RuleFor(x => x.Tabla).NotNull().WithMessage("tabla es obligatoria.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Tabla.Estilo).Must(x => TableStyles.Contains(x)).WithMessage("tabla.estilo no es válido.");
                RuleFor(x => x.Tabla.Densidad).Must(x => Densities.Contains(x)).WithMessage("tabla.densidad no es válida.");
                RuleFor(x => x.Tabla.TamanoFuente).GreaterThan(0);
                RuleFor(x => x.Tabla.GrosorBorde).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Tabla.RadioBorde).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Tabla.EncabezadoTransformacion).Must(x => TextTransforms.Contains(x))
                    .WithMessage("tabla.encabezadoTransformacion no es válida.");
                RuleFor(x => x.Tabla.EncabezadoAlineacion).Must(x => TextAligns.Contains(x))
                    .WithMessage("tabla.encabezadoAlineacion no es válida.");
            });
        RuleFor(x => x.EstiloTitulos).NotNull().WithMessage("estiloTitulos es obligatorio.")
            .DependentRules(() =>
            {
                RuleFor(x => x.EstiloTitulos.PesoFuente).InclusiveBetween(100, 900)
                    .WithMessage("estiloTitulos.pesoFuente debe estar entre 100 y 900.");
                RuleFor(x => x.EstiloTitulos.AlturaLinea).GreaterThan(0);
                RuleFor(x => x.EstiloTitulos.Transformacion).Must(x => TextTransforms.Contains(x))
                    .WithMessage("estiloTitulos.transformacion no es válida.");
                RuleFor(x => x.EstiloTitulos.MargenSuperior).GreaterThanOrEqualTo(0);
                RuleFor(x => x.EstiloTitulos.MargenInferior).GreaterThanOrEqualTo(0);
                RuleFor(x => x.EstiloTitulos.Decoracion).Must(x => HeadingDecorations.Contains(x))
                    .WithMessage("estiloTitulos.decoracion no es válida.");
                RuleFor(x => x.EstiloTitulos.Niveles)
                    .Must(HasValidHeadingLevels)
                    .When(x => x.EstiloTitulos.Niveles is not null)
                    .WithMessage("estiloTitulos.niveles no es válido: cada nivel (h1–h6) necesita pesoFuente entre 100 y 900 " +
                                 "y transformacion, decoracion y alineacion válidas.");
            });
        RuleFor(x => x.Citas).NotNull().WithMessage("citas es obligatorio.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Citas.Estilo).Must(x => QuoteStyles.Contains(x)).WithMessage("citas.estilo no es válido.");
            });
        RuleFor(x => x.PdfViewer).NotNull().WithMessage("pdfViewer es obligatorio.")
            .DependentRules(() =>
            {
                RuleFor(x => x.PdfViewer.ZoomInicial).Must(x => PdfZooms.Contains(x))
                    .WithMessage("pdfViewer.zoomInicial no es válido.");
                RuleFor(x => x.PdfViewer.ContenidoInicial).Must(x => PdfContentPriorities.Contains(x))
                    .WithMessage("pdfViewer.contenidoInicial no es válido (pdf o markdown).");
            });
        RuleFor(x => x.Headings).NotNull()
            .DependentRules(() =>
            {
                RuleFor(x => x.Headings.H1).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Headings.H2).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Headings.H3).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Headings.H4).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Headings.H5).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Headings.H6).GreaterThanOrEqualTo(0);
            });
    }
}

/// <summary>Exige todos los colores de un modo (claro/oscuro), incluidos los de tablas y citas.</summary>
internal sealed class ColorsValidator : AbstractValidator<BlogTemplateColors>
{
    public ColorsValidator(string prefix)
    {
        foreach (var (name, getter) in new (string, System.Linq.Expressions.Expression<Func<BlogTemplateColors, string>>)[]
                 {
                     ("texto", x => x.Texto),
                     ("enlaces", x => x.Enlaces),
                     ("acento", x => x.Acento),
                     ("primario", x => x.Primario),
                     ("tablaEncabezadoFondo", x => x.TablaEncabezadoFondo),
                     ("tablaEncabezadoTexto", x => x.TablaEncabezadoTexto),
                     ("tablaBorde", x => x.TablaBorde),
                     ("tablaFilaAlterna", x => x.TablaFilaAlterna),
                     ("citaFondo", x => x.CitaFondo)
                 })
        {
            RuleFor(getter).NotEmpty().MaximumLength(50)
                .WithMessage($"{prefix}.{name} es obligatorio (máximo 50 caracteres).");
        }
    }
}
