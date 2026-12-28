// Domain/Entities/Usuario.cs
namespace ApiRespaldoDocumental.Domain.Entities;

public class Usuario
{
    public int Id { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public int? AreaId { get; set; }
    public int? CargoId { get; set; }
    public string? AreaNombre { get; set; }
    public string? CargoNombre { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    /// <summary>Ruta en disco de la foto de perfil subida por el usuario; null si no tiene.</summary>
    public string? FotoPerfilRuta { get; set; }
}

/// <summary>Resuelve la URL pública de la foto de perfil a partir de su ruta en disco.</summary>
public static class UsuarioMapping
{
    public static string? ResolveFotoPerfilUrl(string? fotoPerfilRuta) =>
        fotoPerfilRuta is null ? null : $"/uploads/avatars/{Path.GetFileName(fotoPerfilRuta)}";
}
        