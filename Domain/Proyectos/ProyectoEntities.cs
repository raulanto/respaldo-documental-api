using ApiRespaldoDocumental.Domain.Blogs;

namespace ApiRespaldoDocumental.Domain.Proyectos;

/// <summary>Colección con nombre de blogs/documentos (de cualquier categoría) ya existentes.</summary>
public class Proyecto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public DateTime? EliminadoEn { get; set; }
    public List<ProyectoDocumento> Documentos { get; set; } = [];
    public List<ProyectoEnlace> Enlaces { get; set; } = [];
    public List<ProyectoInvitacion> Invitaciones { get; set; } = [];
}

/// <summary>Un blog/documento adjunto a un proyecto (referencia, no copia).</summary>
public class ProyectoDocumento
{
    public long ProyectoId { get; set; }
    public long BlogId { get; set; }
    public int AgregadoPorId { get; set; }
    public DateTime AgregadoEn { get; set; }
    public Proyecto Proyecto { get; set; } = null!;
    public Blog Blog { get; set; } = null!;
}

/// <summary>Enlace público para ver un proyecto y sus documentos sin sesión. Mismo diseño que <c>BlogEnlace</c>.</summary>
public class ProyectoEnlace
{
    public long Id { get; set; }
    public long ProyectoId { get; set; }
    public string Token { get; set; } = string.Empty;
    public string? CodigoHash { get; set; }
    /// <summary>Código cifrado con Data Protection para mostrarlo a quien administra el enlace.</summary>
    public string? CodigoCifrado { get; set; }
    public DateTime? ExpiraEn { get; set; }
    public int? MaxUsos { get; set; }
    public int Usos { get; set; }
    public DateTime? RevocadoEn { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
    public Proyecto Proyecto { get; set; } = null!;
}

/// <summary>Invitación por correo (o a un usuario del sistema) a un proyecto. Mismo diseño que <c>BlogInvitacion</c>.</summary>
public class ProyectoInvitacion
{
    public long Id { get; set; }
    public long ProyectoId { get; set; }
    public int? UsuarioId { get; set; }
    public string? Email { get; set; }
    public string Token { get; set; } = string.Empty;
    public string Estado { get; set; } = BlogInvitationStates.Pending;
    public DateTime? ExpiraEn { get; set; }
    public string? CodigoHash { get; set; }
    /// <summary>Código cifrado con Data Protection para mostrarlo a quien administra la invitación.</summary>
    public string? CodigoCifrado { get; set; }
    public int? MaxUsos { get; set; }
    public int Usos { get; set; }
    public int InvitadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? AceptadaEn { get; set; }
    public Proyecto Proyecto { get; set; } = null!;
}
