namespace ApiRespaldoDocumental.Domain.Entities;

public class Area
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
    public ICollection<Cargo> Cargos { get; set; } = new List<Cargo>();
}

public class Cargo
{
    public int Id { get; set; }
    public int AreaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
    public Area Area { get; set; } = null!;
}
