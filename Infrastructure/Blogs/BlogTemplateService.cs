using System.Text.Json;
using System.Text.Json.Nodes;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class BlogTemplateService(IBlogDbContext db) : IBlogTemplateService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<BlogTemplateDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var templates = await db.BlogPlantillas.OrderBy(x => x.Nombre).ToListAsync(cancellationToken);
        return templates.Select(ToDto).ToArray();
    }

    public async Task<BlogTemplateDto?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        var template = await db.BlogPlantillas.FindAsync([id], cancellationToken);
        return template is null ? null : ToDto(template);
    }

    public async Task<BlogTemplateDto> CreateAsync(BlogTemplateRequest request, CancellationToken cancellationToken)
    {
        var template = new BlogTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Nombre = request.Nombre.Trim(),
            ConfiguracionJson = JsonSerializer.Serialize(ToConfig(request), JsonOptions),
            CreadoEn = DateTime.UtcNow,
            ActualizadoEn = DateTime.UtcNow
        };
        db.BlogPlantillas.Add(template);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(template);
    }

    public async Task<BlogTemplateDto?> UpdateAsync(string id, BlogTemplateRequest request, CancellationToken cancellationToken)
    {
        var template = await db.BlogPlantillas.FindAsync([id], cancellationToken);
        if (template is null)
        {
            return null;
        }

        template.Nombre = request.Nombre.Trim();
        template.ConfiguracionJson = JsonSerializer.Serialize(ToConfig(request), JsonOptions);
        template.ActualizadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(template);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var template = await db.BlogPlantillas.FindAsync([id], cancellationToken);
        if (template is null)
        {
            return false;
        }

        db.BlogPlantillas.Remove(template);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Valores por omisión (los mismos que <c>createDefaultBlogTemplate</c> del frontend).
    /// Completan las plantillas guardadas antes de agregar tablas, citas, estilo de títulos,
    /// densidad y los nuevos colores/espaciados.
    /// </summary>
    private static readonly BlogTemplateConfig Defaults = new(
        MostrarIndice: true,
        TocPosition: "lateral",
        Fuentes: new("\"Stack Sans Headline\", sans-serif", "\"Stack Sans Headline\", sans-serif", "Roboto, sans-serif"),
        ParagraphFontSize: 1,
        Headings: new(2.25, 1.875, 1.5, 1.25, 1.125, 1),
        ColoresClaro: new("#1b1b1f", "#4f46e5", "#4f46e5", "#4f46e5",
            "#eef0f6", "#1b1b1f", "#d5d7de", "#f6f7fb", "#f4f4f8"),
        ColoresOscuro: new("#e4e2e6", "#b4c5ff", "#b4c5ff", "#b4c5ff",
            "#2a2b33", "#ffffff", "#44464f", "#23242b", "#24252c"),
        ColoresEncabezadosClaro: new("#1b1b1f", "#1b1b1f", "#1b1b1f", "#1b1b1f", "#1b1b1f", "#1b1b1f"),
        ColoresEncabezadosOscuro: new("#ffffff", "#ffffff", "#ffffff", "#ffffff", "#ffffff", "#ffffff"),
        Espaciado: new(1.7, 1, 1, 0.25, 1.5, 48),
        Encabezado: new(true, true, true, true, true, true, true),
        HeaderStyle: "tarjeta",
        EstadoStyle: "tarjeta",
        Densidad: "normal",
        Tabla: new("cuadricula", "normal", 0.95, 1, 0, true, true, true, "ninguna", "izquierda"),
        EstiloTitulos: new(700, 1.25, 0, "ninguna", 1.6, 0.55, "ninguna", false),
        Citas: new("barra", false),
        AlineacionContenido: "izquierda",
        PdfViewer: new("pdf", true, true, true, true, true, true, true, true, true, true, "auto"));

    private static readonly JsonObject DefaultsNode =
        JsonSerializer.SerializeToNode(Defaults, JsonOptions)!.AsObject();

    private static BlogTemplateConfig ToConfig(BlogTemplateRequest r) =>
        new(r.MostrarIndice, r.TocPosition, r.Fuentes, r.ParagraphFontSize, r.Headings,
            r.ColoresClaro, r.ColoresOscuro, r.ColoresEncabezadosClaro, r.ColoresEncabezadosOscuro,
            r.Espaciado, r.Encabezado, r.HeaderStyle, r.EstadoStyle,
            r.Densidad, r.Tabla, r.EstiloTitulos, r.Citas, r.AlineacionContenido, r.PdfViewer);

    private static BlogTemplateDto ToDto(BlogTemplate template)
    {
        var config = ReadConfig(template.ConfiguracionJson);
        return new BlogTemplateDto(
            template.Id, template.Nombre, config.MostrarIndice, config.TocPosition,
            config.Fuentes, config.ParagraphFontSize, config.Headings, config.ColoresClaro, config.ColoresOscuro,
            config.ColoresEncabezadosClaro, config.ColoresEncabezadosOscuro,
            config.Espaciado, config.Encabezado, config.HeaderStyle, config.EstadoStyle,
            config.Densidad, config.Tabla, config.EstiloTitulos, config.Citas, config.AlineacionContenido,
            config.PdfViewer, template.CreadoEn, template.ActualizadoEn);
    }

    /// <summary>Superpone la configuración guardada sobre los valores por omisión, campo a campo.</summary>
    private static BlogTemplateConfig ReadConfig(string json)
    {
        var merged = DefaultsNode.DeepClone().AsObject();
        if (JsonNode.Parse(json) is JsonObject stored)
            Merge(merged, stored);
        return merged.Deserialize<BlogTemplateConfig>(JsonOptions)!;
    }

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source)
        {
            if (value is null)
                continue;
            var targetKey = target.Select(x => x.Key)
                .FirstOrDefault(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase)) ?? key;
            if (value is JsonObject sourceObject && target[targetKey] is JsonObject targetObject)
                Merge(targetObject, sourceObject);
            else
                target[targetKey] = value.DeepClone();
        }
    }

    private sealed record BlogTemplateConfig(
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
}
