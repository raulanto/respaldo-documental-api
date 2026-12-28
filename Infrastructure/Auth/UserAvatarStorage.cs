namespace ApiRespaldoDocumental.Infrastructure.Auth;

/// <summary>Almacenamiento de fotos de perfil, separado de <c>IFileStorage</c> (medios de blogs):
/// vive en su propia carpeta y no pasa por el mantenimiento de huérfanos de blogs.</summary>
public interface IUserAvatarStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken);
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken);
}

public sealed class LocalUserAvatarStorage : IUserAvatarStorage
{
    private readonly string _root;

    public LocalUserAvatarStorage(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configuredPath = configuration["FileStorage:AvatarsPath"] ??
                             Path.Combine(configuration["FileStorage:RutaBase"] ?? "uploads", "avatars");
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
            throw new InvalidOperationException("La ruta del archivo está fuera del almacenamiento de avatares.");
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }
}
