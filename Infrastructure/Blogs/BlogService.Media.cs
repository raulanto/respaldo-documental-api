using System.Text;
using System.Xml.Linq;
using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Medios: subida con lista blanca y firma de bytes, vinculación al contenido y validación del PDF de contenido.</summary>
public sealed partial class BlogService
{
    private const long MaxImageBytes = 10 * 1024 * 1024;

    private const long MaxVideoBytes = 200 * 1024 * 1024;

    private const long MaxPdfBytes = 20 * 1024 * 1024;

    public async Task<BlogMediaDto> UploadMediaAsync(int userId, IFormFile file, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var mediaType = GetMediaType(extension, file.ContentType);
        var maxBytes = mediaType == "application/pdf" ? MaxPdfBytes
            : mediaType.StartsWith("video/", StringComparison.Ordinal) ? MaxVideoBytes
            : MaxImageBytes;
        if (file.Length == 0 || file.Length > maxBytes)
        {
            throw new BadRequestException($"El archivo supera el límite permitido de {maxBytes / 1024 / 1024} MB o está vacío.");
        }

        string storagePath;
        await using var input = file.OpenReadStream();
        if (mediaType == "image/svg+xml")
        {
            using var reader = new StreamReader(input, Encoding.UTF8, true, leaveOpen: true);
            var svg = await reader.ReadToEndAsync(cancellationToken);
            try
            {
                if (XDocument.Parse(svg).Root?.Name.LocalName != "svg")
                {
                    throw new BadRequestException("El archivo SVG no tiene un formato válido.");
                }
            }
            catch (System.Xml.XmlException exception)
            {
                throw new BadRequestException($"El archivo SVG no tiene un formato válido: {exception.Message}");
            }

            var sanitizedSvg = MarkdownRenderer.SanitizeSvg(svg);
            await using var sanitizedStream = new MemoryStream(Encoding.UTF8.GetBytes(sanitizedSvg));
            storagePath = await fileStorage.SaveAsync(sanitizedStream, ".svg", cancellationToken);
        }
        else
        {
            await ValidateSignatureAsync(input, extension, cancellationToken);
            input.Position = 0;
            storagePath = await fileStorage.SaveAsync(input, extension, cancellationToken);
        }

        var originalFileName = Path.GetFileName(file.FileName);
        var media = new BlogMedia
        {
            SubidoPorId = userId,
            NombreOriginal = originalFileName[..Math.Min(originalFileName.Length, 260)],
            RutaStorage = storagePath,
            MimeType = mediaType,
            TamanoBytes = file.Length,
            CreadoEn = DateTime.UtcNow
        };
        db.BlogMedia.Add(media);
        await db.SaveChangesAsync(cancellationToken);
        return new BlogMediaDto(media.Id, media.NombreOriginal, $"/uploads/blog-media/{Path.GetFileName(storagePath)}", media.MimeType, media.TamanoBytes);
    }

    private static long[] MergeMediaIds(IReadOnlyList<long>? mediaIds, long? extra) =>
        extra.HasValue
            ? (mediaIds ?? Array.Empty<long>()).Append(extra.Value).Distinct().ToArray()
            : (mediaIds ?? Array.Empty<long>()).Distinct().ToArray();

    /// <summary>
    /// Vincula archivos al blog. Un archivo es válido si ya pertenece a este blog o si
    /// está libre (sin blog) y lo subió <paramref name="uploaderId"/>. Con
    /// <paramref name="uploaderId"/> nulo no se exige autoría (publicación de una versión
    /// ya validada, cuyos archivos se verificaron al crearla).
    /// </summary>
    private async Task AttachMediaAsync(
        Blog blog, int? uploaderId, IReadOnlyList<long>? mediaIds, CancellationToken cancellationToken)
    {
        if (mediaIds is null || mediaIds.Count == 0)
        {
            return;
        }

        var uniqueIds = mediaIds.Distinct().ToArray();
        var media = await db.BlogMedia.Where(x => uniqueIds.Contains(x.Id) &&
                                                 (x.BlogId == blog.Id ||
                                                  (x.BlogId == null &&
                                                   (uploaderId == null || x.SubidoPorId == uploaderId))))
            .ToListAsync(cancellationToken);
        if (media.Count != uniqueIds.Length)
        {
            var invalidIds = uniqueIds.Except(media.Select(x => x.Id));
            throw new BadRequestException(
                $"Los archivos {string.Join(", ", invalidIds)} no existen, pertenecen a otro documento " +
                "o no fueron subidos por el usuario. Si la versión lleva más de 24 h pendiente y sus " +
                "archivos fueron depurados, vuelve a subirlos y crea una nueva versión.");
        }

        foreach (var item in media)
        {
            item.Blog = blog;
        }
    }

    private async Task EnsureContenidoPdfValidoAsync(string categoria, long? mediaId, CancellationToken cancellationToken)
    {
        if (!mediaId.HasValue)
        {
            return;
        }

        var media = await db.BlogMedia.SingleOrDefaultAsync(x => x.Id == mediaId, cancellationToken)
            ?? throw new BadRequestException("El medio PDF indicado no existe.");
        if (!string.Equals(media.MimeType, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("El contenido de una circular en PDF debe ser un archivo application/pdf.");
        }
    }

    private static string GetMediaType(string extension, string contentType)
    {
        var allowed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
            [".svg"] = "image/svg+xml",
            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm",
            [".pdf"] = "application/pdf"
        };
        if (!allowed.TryGetValue(extension, out var expected) ||
            !string.Equals(expected, contentType, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("El tipo de archivo o la extensión no está permitida.");
        }

        return expected;
    }

    private static async Task ValidateSignatureAsync(Stream stream, string extension, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        var read = await stream.ReadAsync(header, cancellationToken);
        var valid = extension switch
        {
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".gif" => read >= 6 && (Encoding.ASCII.GetString(header, 0, 6) is "GIF87a" or "GIF89a"),
            ".webp" => read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" &&
                       Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            ".mp4" => read >= 8 && Encoding.ASCII.GetString(header, 4, 4) == "ftyp",
            ".webm" => read >= 4 && header[0] == 0x1A && header[1] == 0x45 &&
                       header[2] == 0xDF && header[3] == 0xA3,
            ".pdf" => read >= 4 && header[0] == 0x25 && header[1] == 0x50 &&
                      header[2] == 0x44 && header[3] == 0x46,
            _ => false
        };
        if (!valid)
        {
            throw new BadRequestException("El contenido del archivo no coincide con su tipo MIME.");
        }
    }
}
