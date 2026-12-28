using System.Text.RegularExpressions;
using ApiRespaldoDocumental.Application.Blogs;
using Ganss.Xss;
using Markdig;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

public sealed class MarkdownRenderer : IMarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();
    private static readonly Regex UnsafeIframe = new(
        """<iframe\b(?:(?!src=["']https?://(?:www\.)?(?:youtube(?:-nocookie)?\.com|youtu\.be|player\.vimeo\.com)/)[^>])*?>.*?</iframe\s*>""",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    public string Render(string markdown)
    {
        var html = Markdown.ToHtml(markdown, Pipeline);
        html = Sanitizer.Sanitize(html);
        return UnsafeIframe.Replace(html, string.Empty);
    }

    public static string SanitizeSvg(string svg)
    {
        var sanitizer = CreateSanitizer();
        return sanitizer.Sanitize(svg);
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedSchemes.Add("http");
        foreach (var tag in new[]
                 {
                     "a", "p", "br", "hr", "h1", "h2", "h3", "h4", "h5", "h6", "strong", "b", "em",
                     "i", "del", "s", "blockquote", "ul", "ol", "li", "div", "span",
                     "video", "source", "iframe", "img", "table", "thead", "tbody", "tr", "th", "td",
                     "caption",
                     "svg", "g", "path", "circle", "ellipse", "line", "polygon", "polyline", "rect",
                     "text", "title", "desc", "defs", "lineargradient", "radialgradient", "stop", "clippath",
                     "pre", "code"
                 })
        {
            sanitizer.AllowedTags.Add(tag);
        }

        sanitizer.AllowedAttributes.Clear();
        foreach (var attribute in new[]
                 {
                     "href", "src", "alt", "width", "height", "controls", "title", "allow", "allowfullscreen",
                     "frameborder", "viewbox", "xmlns", "fill", "stroke", "stroke-width", "d", "cx", "cy",
                     "r", "rx", "ry", "x", "y", "x1", "x2", "y1", "y2", "points", "transform",
                     "offset", "stop-color", "stop-opacity", "class", "colspan", "rowspan", "scope"
                 })
        {
            sanitizer.AllowedAttributes.Add(attribute);
        }

        return sanitizer;
    }
}

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configuredPath = configuration["FileStorage:BlogMediaPath"] ??
                             Path.Combine(configuration["FileStorage:RutaBase"] ?? "uploads", "blog-media");
        _root = Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_root, fileName);
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(target, cancellationToken);
        return path;
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(storagePath);
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("La ruta del archivo está fuera del almacenamiento de blogs.");
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }
}
