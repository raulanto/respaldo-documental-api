using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Blogs;

/// <summary>Etiquetas del contenido.</summary>
public sealed partial class BlogService
{
    public async Task<IReadOnlyList<EtiquetaDto>> GetTagsAsync(CancellationToken cancellationToken) =>
        await db.Etiquetas.AsNoTracking().OrderBy(x => x.Nombre)
            .Select(x => new EtiquetaDto(x.Id, x.Nombre, x.Slug))
            .ToListAsync(cancellationToken);

    public async Task<EtiquetaDto> CreateTagAsync(string name, CancellationToken cancellationToken)
    {
        var normalizedName = name.Trim();
        var slug = NormalizeSlug(normalizedName, 80);
        var existing = db.Etiquetas.Local.SingleOrDefault(x => x.Slug == slug) ??
                       await db.Etiquetas.SingleOrDefaultAsync(x => x.Slug == slug, cancellationToken);
        if (existing is not null)
        {
            return new EtiquetaDto(existing.Id, existing.Nombre, existing.Slug);
        }

        var tag = new Etiqueta { Nombre = normalizedName, Slug = await UniqueTagSlugAsync(slug, cancellationToken) };
        db.Etiquetas.Add(tag);
        await db.SaveChangesAsync(cancellationToken);
        return new EtiquetaDto(tag.Id, tag.Nombre, tag.Slug);
    }

    private async Task SetTagsAsync(Blog blog, IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var normalized = names.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var name in normalized)
        {
            var slug = NormalizeSlug(name, 80);
            var tag = db.Etiquetas.Local.SingleOrDefault(x => x.Slug == slug) ??
                      await db.Etiquetas.SingleOrDefaultAsync(x => x.Slug == slug, cancellationToken);
            if (tag is null)
            {
                tag = new Etiqueta { Nombre = name[..Math.Min(name.Length, 60)], Slug = await UniqueTagSlugAsync(slug, cancellationToken) };
                db.Etiquetas.Add(tag);
            }

            blog.BlogEtiquetas.Add(new BlogEtiqueta { Blog = blog, Etiqueta = tag });
        }
    }

    private async Task<string> UniqueTagSlugAsync(string baseSlug, CancellationToken cancellationToken)
    {
        var slug = baseSlug;
        var suffix = 2;
        while (db.Etiquetas.Local.Any(x => x.Slug == slug) ||
               await db.Etiquetas.AnyAsync(x => x.Slug == slug, cancellationToken))
        {
            var suffixText = $"-{suffix++}";
            slug = $"{baseSlug[..Math.Min(baseSlug.Length, 80 - suffixText.Length)]}{suffixText}";
        }

        return slug;
    }
}
