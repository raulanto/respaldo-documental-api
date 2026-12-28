using ApiRespaldoDocumental.Domain.Entities;

namespace ApiRespaldoDocumental.Domain.Blogs;

public static class BlogStates
{
    public const string Draft = "BORRADOR";
    public const string Published = "PUBLICADO";
    public const string Archived = "ARCHIVADO";
}

public static class BlogCategories
{
    public const string Blog = "BLOG";
    public const string Circulars = "CIRCULARES";
    public const string Manuals = "MANUALES";
    public const string Procedures = "PROCEDIMIENTOS";
    public const string Policies = "POLITICAS";
    public const string Codes = "CODIGOS";
    public const string Regulations = "REGLAMENTOS";
    public const string Guidelines = "LINEAMIENTOS";
    public const string Guides = "GUIAS";
    public const string Plans = "PLANES";
    public const string Programs = "PROGRAMAS";

    public static bool RequiresApproval(string category) => category != Blog;
    public static bool SupportsAudienceTargeting(string category) => category != Blog;
    public static bool IsAreaRestricted(string category) =>
        category is Manuals or Procedures or Codes or Regulations or Guidelines or
            Guides or Plans or Programs;

    /// <summary>Las circulares solo pasan por el flujo de grupo revisor si se indica uno; el resto de documentos siempre lo requieren.</summary>
    public static bool NeedsReviewGroup(string category, bool groupProvided) =>
        category == Circulars ? groupProvided : RequiresApproval(category);

    /// <summary>
    /// Permiso de listado por categoría (sin `blogs.ver-todos`). `BLOG` no tiene entrada: solo
    /// se lista con `blogs.ver-todos` (igual que una categoría no reconocida).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> ListPermissions = new Dictionary<string, string>
    {
        [Circulars] = "blog-ver-circulares",
        [Procedures] = "blog-ver-procedimientos",
        [Manuals] = "blog-ver-manuales",
        [Policies] = "blog-ver-politicas",
        [Codes] = "blog-ver-codigos",
        [Regulations] = "blog-ver-reglamentos",
        [Guidelines] = "blog-ver-lineamientos",
        [Guides] = "blog-ver-guias",
        [Plans] = "blog-ver-planes",
        [Programs] = "blog-ver-programas",
    };
}

public static class BlogApprovalStates
{
    public const string NotRequired = "NO_REQUERIDA";
    public const string Pending = "PENDIENTE";
    public const string Approved = "VALIDADO";
}

public static class BlogVisibilities
{
    public const string Private = "PRIVADO";
    public const string Invited = "INVITADOS";
    public const string Public = "PUBLICO";
}

public static class BlogInvitationStates
{
    public const string Pending = "PENDIENTE";
    public const string Accepted = "ACEPTADA";
    public const string Revoked = "REVOCADA";
    public const string Expired = "EXPIRADA";
}

public class Blog
{
    public long Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string ContenidoMd { get; set; } = string.Empty;
    public string? PortadaUrl { get; set; }
    public string Categoria { get; set; } = BlogCategories.Blog;
    public string? Codigo { get; set; }
    public string? TipoProceso { get; set; }
    public string? Macroproceso { get; set; }
    public string? Proceso { get; set; }
    public string? Subproceso { get; set; }
    public string? PlantillaId { get; set; }
    public BlogTemplate? Plantilla { get; set; }
    public long? ContenidoPdfMediaId { get; set; }
    public string EstadoAprobacion { get; set; } = BlogApprovalStates.NotRequired;
    public int? AprobadoPorId { get; set; }
    public DateTime? AprobadoEn { get; set; }
    public int? AreaDestinoId { get; set; }
    public Area? AreaDestino { get; set; }
    public int? CargoDestinoId { get; set; }
    public Cargo? CargoDestino { get; set; }
    public string? AreaDestinoTexto { get; set; }
    public string? CargoDestinoTexto { get; set; }
    public string Estado { get; set; } = BlogStates.Draft;
    public string Visibilidad { get; set; } = BlogVisibilities.Private;
    public int CreadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? ActualizadoEn { get; set; }
    public DateTime? PublicadoEn { get; set; }
    public DateTime? EliminadoEn { get; set; }
    public ICollection<BlogEtiqueta> BlogEtiquetas { get; set; } = new List<BlogEtiqueta>();
    public ICollection<BlogMedia> Media { get; set; } = new List<BlogMedia>();
    public ICollection<BlogEnlace> Enlaces { get; set; } = new List<BlogEnlace>();
    public ICollection<BlogInvitacion> Invitaciones { get; set; } = new List<BlogInvitacion>();
    public ICollection<BlogAprobacion> Aprobaciones { get; set; } = new List<BlogAprobacion>();
    public ICollection<BlogAreaDestino> AreasDestino { get; set; } = new List<BlogAreaDestino>();
    public ICollection<BlogCargoDestino> CargosDestino { get; set; } = new List<BlogCargoDestino>();
    public ICollection<BlogVersion> Versiones { get; set; } = new List<BlogVersion>();
}

public class BlogTemplate
{
    public string Id { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string ConfiguracionJson { get; set; } = "{}";
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
}

public class BlogAreaDestino
{
    public long BlogId { get; set; }
    public int AreaId { get; set; }
    public Blog Blog { get; set; } = null!;
    public Area Area { get; set; } = null!;
}

public class BlogCargoDestino
{
    public long BlogId { get; set; }
    public int CargoId { get; set; }
    public Blog Blog { get; set; } = null!;
    public Cargo Cargo { get; set; } = null!;
}

public static class BlogVersionStates
{
    /// <summary>
    /// Trabajo en curso del autor: no tiene revisores ni se notifica. Al enviarse pasa a PENDIENTE
    /// (o se publica, en una circular sin grupo). Hay como máximo uno por documento.
    /// </summary>
    public const string Draft = "BORRADOR";
    public const string Pending = "PENDIENTE";
    public const string Approved = "VALIDADO";
    public const string Published = "PUBLICADO";
    public const string Superseded = "REEMPLAZADO";
}

public class DocumentoGrupoRevision
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public ICollection<DocumentoGrupoUsuario> Usuarios { get; set; } = new List<DocumentoGrupoUsuario>();
}

public class DocumentoGrupoUsuario
{
    public int GrupoId { get; set; }
    public int UsuarioId { get; set; }
    public DocumentoGrupoRevision Grupo { get; set; } = null!;
}

public class BlogVersion
{
    public long Id { get; set; }
    public long BlogId { get; set; }
    public int Numero { get; set; }
    /// <summary>Número de versión visible y editable (p. ej. "2.1.2"); único por documento entre las no eliminadas.</summary>
    public string? Etiqueta { get; set; }
    /// <summary>Descripción de la modificación para el control de cambios; si es null se usan los apartados afectados.</summary>
    public string? DescripcionCambio { get; set; }
    public int? GrupoId { get; set; }
    public string GrupoNombre { get; set; } = string.Empty;
    public int ModificadoPorId { get; set; }
    public DateTime ModificadoEn { get; set; }
    public string Estado { get; set; } = BlogVersionStates.Pending;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string ContenidoMd { get; set; } = string.Empty;
    public string? PortadaUrl { get; set; }
    public string EtiquetasJson { get; set; } = "[]";
    public string MediaIdsJson { get; set; } = "[]";
    public long? ContenidoPdfMediaId { get; set; }
    public BlogMedia? ContenidoPdfMedia { get; set; }
    /// <summary>Borrado lógico: un filtro global de EF oculta la versión en todas las consultas.</summary>
    public DateTime? EliminadoEn { get; set; }
    public int? EliminadoPorId { get; set; }
    public Blog Blog { get; set; } = null!;
    public ICollection<BlogVersionApartado> Apartados { get; set; } = new List<BlogVersionApartado>();
    public ICollection<BlogVersionRevisor> Revisores { get; set; } = new List<BlogVersionRevisor>();
}

public class BlogVersionApartado
{
    public long VersionId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public BlogVersion Version { get; set; } = null!;
}

public class BlogVersionRevisor
{
    public long VersionId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime? ValidadoEn { get; set; }
    public BlogVersion Version { get; set; } = null!;
}

public class BlogAprobacion
{
    public long Id { get; set; }
    public long BlogId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime ValidadoEn { get; set; }
    public Blog Blog { get; set; } = null!;
}

public class Etiqueta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public ICollection<BlogEtiqueta> BlogEtiquetas { get; set; } = new List<BlogEtiqueta>();
}

public class BlogEtiqueta
{
    public long BlogId { get; set; }
    public int EtiquetaId { get; set; }
    public Blog Blog { get; set; } = null!;
    public Etiqueta Etiqueta { get; set; } = null!;
}

public class BlogMedia
{
    public long Id { get; set; }
    public long? BlogId { get; set; }
    public int SubidoPorId { get; set; }
    public string NombreOriginal { get; set; } = string.Empty;
    public string RutaStorage { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long TamanoBytes { get; set; }
    public DateTime CreadoEn { get; set; }
    public Blog? Blog { get; set; }
}

public class BlogEnlace
{
    public long Id { get; set; }
    public long BlogId { get; set; }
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
    public Blog Blog { get; set; } = null!;
}

public class BlogInvitacion
{
    public long Id { get; set; }
    public long BlogId { get; set; }
    public int? UsuarioId { get; set; }
    public string? Email { get; set; }
    public string Token { get; set; } = string.Empty;
    public string Estado { get; set; } = BlogInvitationStates.Pending;
    public DateTime? ExpiraEn { get; set; }
    /// <summary>Hash BCrypt del código de acceso; si no es null, leer la invitación exige el código.</summary>
    public string? CodigoHash { get; set; }
    /// <summary>Código cifrado con Data Protection para mostrarlo a quien administra la invitación.</summary>
    public string? CodigoCifrado { get; set; }
    /// <summary>Máximo de lecturas permitidas; null = ilimitadas.</summary>
    public int? MaxUsos { get; set; }
    public int Usos { get; set; }
    public int InvitadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? AceptadaEn { get; set; }
    public Blog Blog { get; set; } = null!;
}

public class BlogAccesoLog
{
    public long Id { get; set; }
    public long BlogId { get; set; }
    public int? UsuarioId { get; set; }
    public long? EnlaceId { get; set; }
    public string Metodo { get; set; } = string.Empty;
    public bool Exitoso { get; set; }
    public string? Ip { get; set; }
    public DateTime CreadoEn { get; set; }
}

/// <summary>Acuse de enterado: registra que un usuario leyó una circular publicada.</summary>
public class BlogAcuseEnterado
{
    public long Id { get; set; }
    public long BlogId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime EnteradoEn { get; set; }
    public Blog Blog { get; set; } = null!;
}
