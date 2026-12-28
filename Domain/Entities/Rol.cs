namespace ApiRespaldoDocumental.Domain.Entities;

public class Rol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; }
    public ICollection<UsuarioRol> UsuariosRoles { get; set; } = new List<UsuarioRol>();
    public ICollection<RolPermiso> RolesPermisos { get; set; } = new List<RolPermiso>();
}
