namespace ApiRespaldoDocumental.Domain.Entities;

public class Permiso
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public ICollection<RolPermiso> RolesPermisos { get; set; } = new List<RolPermiso>();
}
