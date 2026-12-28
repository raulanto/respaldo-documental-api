namespace ApiRespaldoDocumental.Domain.Entities;

public class AuditEntry
{
    public int Id { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public string EntidadId { get; set; } = string.Empty;
    public string Operacion { get; set; } = string.Empty;
    public string Data { get; set; } = string.Empty;
    public string UsuarioResponsable { get; set; } = string.Empty;
    public DateTime FechaEvento { get; set; }
}