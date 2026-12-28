using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Domain.Blogs;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Domain.Notifications;
using ApiRespaldoDocumental.Domain.Proyectos;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Database;

public sealed class BlogDbContext(DbContextOptions<BlogDbContext> options)
    : DbContext(options), IBlogDbContext
{
    public DbSet<Blog> Blogs => Set<Blog>();
    public DbSet<Etiqueta> Etiquetas => Set<Etiqueta>();
    public DbSet<BlogEtiqueta> BlogEtiquetas => Set<BlogEtiqueta>();
    public DbSet<BlogMedia> BlogMedia => Set<BlogMedia>();
    public DbSet<BlogEnlace> BlogEnlaces => Set<BlogEnlace>();
    public DbSet<BlogInvitacion> BlogInvitaciones => Set<BlogInvitacion>();
    public DbSet<BlogAccesoLog> BlogAccesosLog => Set<BlogAccesoLog>();
    public DbSet<BlogTemplate> BlogPlantillas => Set<BlogTemplate>();
    public DbSet<BlogAcuseEnterado> BlogAcusesEnterado => Set<BlogAcuseEnterado>();
    public DbSet<BlogAprobacion> BlogAprobaciones => Set<BlogAprobacion>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Cargo> Cargos => Set<Cargo>();
    public DbSet<DocumentoGrupoRevision> GruposRevision => Set<DocumentoGrupoRevision>();
    public DbSet<DocumentoGrupoUsuario> UsuariosGruposRevision => Set<DocumentoGrupoUsuario>();
    public DbSet<BlogVersion> BlogVersiones => Set<BlogVersion>();
    public DbSet<BlogVersionApartado> BlogVersionApartados => Set<BlogVersionApartado>();
    public DbSet<BlogVersionRevisor> BlogVersionRevisores => Set<BlogVersionRevisor>();
    public DbSet<NotificacionCorreo> NotificacionesCorreo => Set<NotificacionCorreo>();
    public DbSet<CorreoSalida> CorreosSalida => Set<CorreoSalida>();
    public DbSet<Proyecto> Proyectos => Set<Proyecto>();
    public DbSet<ProyectoDocumento> ProyectoDocumentos => Set<ProyectoDocumento>();
    public DbSet<ProyectoEnlace> ProyectoEnlaces => Set<ProyectoEnlace>();
    public DbSet<ProyectoInvitacion> ProyectoInvitaciones => Set<ProyectoInvitacion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Permiso> Permisos => Set<Permiso>();
    public DbSet<UsuarioRol> UsuariosRoles => Set<UsuarioRol>();
    public DbSet<RolPermiso> RolesPermisos => Set<RolPermiso>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditEntry> AuditoriaRegistros => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Blog>(entity =>
        {
            entity.ToTable("Blogs", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Slug).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("UQ_Blogs_Slug");
            entity.Property(x => x.Titulo).HasMaxLength(250).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(500);
            entity.Property(x => x.ContenidoMd).HasColumnType("nvarchar(max)").HasDefaultValue("");
            entity.Property(x => x.PortadaUrl).HasMaxLength(500);
            entity.Property(x => x.Categoria).HasColumnType("varchar(20)").HasDefaultValue(BlogCategories.Blog);
            entity.Property(x => x.Codigo).HasMaxLength(50);
            entity.Property(x => x.TipoProceso).HasMaxLength(100);
            entity.Property(x => x.Macroproceso).HasMaxLength(150);
            entity.Property(x => x.Proceso).HasMaxLength(150);
            entity.Property(x => x.Subproceso).HasMaxLength(150);
            entity.Property(x => x.PlantillaId).HasColumnType("varchar(32)");
            entity.HasOne(x => x.Plantilla).WithMany().HasForeignKey(x => x.PlantillaId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Blogs_Plantilla");
            entity.HasOne<BlogMedia>().WithMany().HasForeignKey(x => x.ContenidoPdfMediaId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Blogs_ContenidoPdfMedia");
            entity.Property(x => x.EstadoAprobacion).HasColumnType("varchar(20)").HasDefaultValue(BlogApprovalStates.NotRequired);
            entity.Property(x => x.AprobadoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.AreaDestinoTexto).HasColumnName("AreaDestino").HasMaxLength(100);
            entity.Property(x => x.CargoDestinoTexto).HasColumnName("CargoDestino").HasMaxLength(100);
            entity.HasOne(x => x.AreaDestino).WithMany().HasForeignKey(x => x.AreaDestinoId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Blogs_AreaDestino");
            entity.HasOne(x => x.CargoDestino).WithMany().HasForeignKey(x => x.CargoDestinoId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Blogs_CargoDestino");
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").HasDefaultValue("BORRADOR");
            entity.Property(x => x.Visibilidad).HasColumnType("varchar(20)").HasDefaultValue("PRIVADO");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.ActualizadoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.PublicadoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.EliminadoEn).HasColumnType("datetime2(0)");
            entity.HasIndex(x => x.CreadoPorId).HasDatabaseName("IX_Blogs_Creador")
                .HasFilter("[EliminadoEn] IS NULL");
            entity.HasIndex(x => new { x.Estado, x.Visibilidad }).HasDatabaseName("IX_Blogs_Estado_Vis")
                .HasFilter("[EliminadoEn] IS NULL");
        });

        modelBuilder.Entity<Etiqueta>(entity =>
        {
            entity.ToTable("Etiquetas", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("UQ_Etiquetas_Slug");
        });

        modelBuilder.Entity<BlogEtiqueta>(entity =>
        {
            entity.ToTable("BlogEtiquetas", "documentos");
            entity.HasKey(x => new { x.BlogId, x.EtiquetaId });
            entity.HasOne(x => x.Blog).WithMany(x => x.BlogEtiquetas).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BE_Blog");
            entity.HasOne(x => x.Etiqueta).WithMany(x => x.BlogEtiquetas).HasForeignKey(x => x.EtiquetaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_BE_Etiqueta");
            entity.HasIndex(x => x.EtiquetaId).HasDatabaseName("IX_BE_Etiqueta");
        });

        modelBuilder.Entity<BlogMedia>(entity =>
        {
            entity.ToTable("BlogMedia", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.NombreOriginal).HasMaxLength(260).IsRequired();
            entity.Property(x => x.RutaStorage).HasMaxLength(500).IsRequired();
            entity.Property(x => x.MimeType).HasColumnType("varchar(100)").IsRequired();
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Blog).WithMany(x => x.Media).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Media_Blog");
            entity.HasIndex(x => x.BlogId).HasDatabaseName("IX_Media_Blog");
        });

        modelBuilder.Entity<BlogEnlace>(entity =>
        {
            entity.ToTable("BlogEnlaces", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Token).HasColumnType("varchar(64)").IsRequired();
            entity.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UQ_Enlaces_Token");
            entity.Property(x => x.CodigoHash).HasColumnType("varchar(200)");
            entity.Property(x => x.CodigoCifrado).HasColumnType("varchar(1000)");
            entity.Property(x => x.ExpiraEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.RevocadoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Blog).WithMany(x => x.Enlaces).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Enlaces_Blog");
            entity.HasIndex(x => x.BlogId).HasDatabaseName("IX_Enlaces_Blog");
        });

        modelBuilder.Entity<BlogInvitacion>(entity =>
        {
            entity.ToTable("BlogInvitaciones", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Email).HasMaxLength(256);
            entity.Property(x => x.Token).HasColumnType("varchar(64)").IsRequired();
            entity.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UQ_Inv_Token");
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").HasDefaultValue("PENDIENTE");
            entity.Property(x => x.ExpiraEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.CodigoHash).HasColumnType("varchar(200)");
            entity.Property(x => x.CodigoCifrado).HasColumnType("varchar(1000)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.AceptadaEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Blog).WithMany(x => x.Invitaciones).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Inv_Blog");
            entity.HasIndex(x => x.UsuarioId).HasDatabaseName("IX_Inv_Usuario");
            entity.HasIndex(x => new { x.BlogId, x.UsuarioId })
                .IsUnique()
                .HasFilter("[UsuarioId] IS NOT NULL AND [Estado] IN ('PENDIENTE','ACEPTADA')")
                .HasDatabaseName("UX_Inv_Blog_Usuario");
        });

        modelBuilder.Entity<BlogAccesoLog>(entity =>
        {
            entity.ToTable("BlogAccesosLog", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Metodo).HasColumnType("varchar(20)").IsRequired();
            entity.Property(x => x.Ip).HasColumnType("varchar(45)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne<Blog>().WithMany().HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Log_Blog");
            entity.HasIndex(x => new { x.BlogId, x.CreadoEn })
                .IsDescending(false, true).HasDatabaseName("IX_Log_Blog_Fecha");
        });

        modelBuilder.Entity<BlogAprobacion>(entity =>
        {
            entity.ToTable("BlogAprobaciones", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.ValidadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Blog).WithMany(x => x.Aprobaciones).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Aprobaciones_Blog");
            entity.HasIndex(x => new { x.BlogId, x.ValidadoEn }).HasDatabaseName("IX_Aprobaciones_Blog_Fecha");
        });

        modelBuilder.Entity<BlogAreaDestino>(entity =>
        {
            entity.ToTable("BlogAreasDestino", "documentos");
            entity.HasKey(x => new { x.BlogId, x.AreaId });
            entity.HasOne(x => x.Blog).WithMany(x => x.AreasDestino).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BlogAreasDestino_Blog");
            entity.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_BlogAreasDestino_Area");
            entity.HasIndex(x => x.AreaId).HasDatabaseName("IX_BlogAreasDestino_Area");
        });

        modelBuilder.Entity<BlogCargoDestino>(entity =>
        {
            entity.ToTable("BlogCargosDestino", "documentos");
            entity.HasKey(x => new { x.BlogId, x.CargoId });
            entity.HasOne(x => x.Blog).WithMany(x => x.CargosDestino).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BlogCargosDestino_Blog");
            entity.HasOne(x => x.Cargo).WithMany().HasForeignKey(x => x.CargoId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_BlogCargosDestino_Cargo");
            entity.HasIndex(x => x.CargoId).HasDatabaseName("IX_BlogCargosDestino_Cargo");
        });

        modelBuilder.Entity<DocumentoGrupoRevision>(entity =>
        {
            entity.ToTable("GruposRevision", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Activo).HasDefaultValue(true);
            entity.HasIndex(x => x.Nombre).IsUnique().HasDatabaseName("UQ_GruposRevision_Nombre");
        });

        modelBuilder.Entity<DocumentoGrupoUsuario>(entity =>
        {
            entity.ToTable("GruposRevisionUsuarios", "documentos");
            entity.HasKey(x => new { x.GrupoId, x.UsuarioId });
            entity.HasOne(x => x.Grupo).WithMany(x => x.Usuarios).HasForeignKey(x => x.GrupoId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_GruposRevisionUsuarios_Grupo");
        });

        modelBuilder.Entity<BlogVersion>(entity =>
        {
            entity.ToTable("BlogVersiones", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.GrupoNombre).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").IsRequired();
            entity.Property(x => x.Titulo).HasMaxLength(250).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(500);
            entity.Property(x => x.ContenidoMd).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(x => x.PortadaUrl).HasMaxLength(500);
            entity.Property(x => x.EtiquetasJson).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(x => x.MediaIdsJson).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(x => x.ModificadoEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Blog).WithMany(x => x.Versiones).HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BlogVersiones_Blog");
            entity.HasOne(x => x.ContenidoPdfMedia).WithMany().HasForeignKey(x => x.ContenidoPdfMediaId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_BlogVersiones_ContenidoPdfMedia");
            entity.HasIndex(x => new { x.BlogId, x.Numero }).IsUnique()
                .HasDatabaseName("UQ_BlogVersiones_Blog_Numero");
            entity.Property(x => x.Etiqueta).HasColumnType("varchar(20)");
            entity.Property(x => x.DescripcionCambio).HasMaxLength(1000);
            entity.Property(x => x.EliminadoEn).HasColumnType("datetime2(0)");
            entity.HasIndex(x => new { x.BlogId, x.Etiqueta }).IsUnique()
                .HasFilter("[Etiqueta] IS NOT NULL AND [EliminadoEn] IS NULL")
                .HasDatabaseName("UX_BlogVersiones_Blog_Etiqueta");
            // Versiones eliminadas: ocultas en todas las consultas (incluidas navegaciones como Blog.Versiones).
            entity.HasQueryFilter(x => x.EliminadoEn == null);
            entity.HasIndex(x => new { x.Estado, x.ModificadoEn })
                .HasDatabaseName("IX_BlogVersiones_Estado_Fecha");
        });

        modelBuilder.Entity<BlogVersionApartado>(entity =>
        {
            entity.ToTable("BlogVersionApartados", "documentos");
            entity.HasKey(x => new { x.VersionId, x.Nombre });
            entity.Property(x => x.Nombre).HasMaxLength(150);
            entity.HasOne(x => x.Version).WithMany(x => x.Apartados).HasForeignKey(x => x.VersionId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BlogVersionApartados_Version");
        });

        modelBuilder.Entity<BlogVersionRevisor>(entity =>
        {
            entity.ToTable("BlogVersionRevisores", "documentos");
            entity.HasKey(x => new { x.VersionId, x.UsuarioId });
            entity.Property(x => x.ValidadoEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Version).WithMany(x => x.Revisores).HasForeignKey(x => x.VersionId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_BlogVersionRevisores_Version");
        });

        modelBuilder.Entity<BlogAcuseEnterado>(entity =>
        {
            entity.ToTable("BlogAcusesEnterado", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.EnteradoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Blog).WithMany().HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Acuses_Blog");
            entity.HasIndex(x => new { x.BlogId, x.UsuarioId }).IsUnique().HasDatabaseName("UQ_Acuses_Blog_Usuario");
        });

        modelBuilder.Entity<NotificacionCorreo>(entity =>
        {
            entity.ToTable("NotificacionesCorreo", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Tipo).HasColumnType("varchar(20)").IsRequired();
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").IsRequired();
            entity.Property(x => x.UltimoError).HasMaxLength(1000);
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.ProcesadoEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Blog).WithMany().HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_NotificacionesCorreo_Blog");
            entity.HasOne(x => x.Version).WithMany().HasForeignKey(x => x.VersionId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_NotificacionesCorreo_Version");
            entity.HasIndex(x => new { x.Estado, x.Id }).HasDatabaseName("IX_NotificacionesCorreo_Estado");
        });

        modelBuilder.Entity<CorreoSalida>(entity =>
        {
            entity.ToTable("CorreosSalida", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Destinatario).HasMaxLength(256).IsRequired();
            entity.Property(x => x.NombreDestinatario).HasMaxLength(150);
            entity.Property(x => x.Asunto).HasMaxLength(300).IsRequired();
            entity.Property(x => x.CuerpoHtml).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").IsRequired();
            entity.Property(x => x.UltimoError).HasMaxLength(1000);
            entity.Property(x => x.ProximoIntentoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.EnviadoEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Notificacion).WithMany().HasForeignKey(x => x.NotificacionId)
                .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_CorreosSalida_Notificacion");
            entity.HasIndex(x => new { x.Estado, x.ProximoIntentoEn, x.Id }).HasDatabaseName("IX_CorreosSalida_Pendientes");
            entity.HasIndex(x => new { x.NotificacionId, x.Destinatario }).IsUnique()
                .HasFilter("[NotificacionId] IS NOT NULL")
                .HasDatabaseName("UX_CorreosSalida_Notificacion_Destinatario");
        });

        modelBuilder.Entity<BlogTemplate>(entity =>
        {
            entity.ToTable("BlogPlantillas", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnType("varchar(32)");
            entity.Property(x => x.Nombre).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ConfiguracionJson).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.ActualizadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<Proyecto>(entity =>
        {
            entity.ToTable("Proyectos", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(1000);
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.ActualizadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.EliminadoEn).HasColumnType("datetime2(0)");
            entity.HasIndex(x => x.CreadoPorId).HasDatabaseName("IX_Proyectos_CreadoPor")
                .HasFilter("[EliminadoEn] IS NULL");
            entity.HasQueryFilter(x => x.EliminadoEn == null);
        });

        modelBuilder.Entity<ProyectoDocumento>(entity =>
        {
            entity.ToTable("ProyectoDocumentos", "documentos");
            entity.HasKey(x => new { x.ProyectoId, x.BlogId });
            entity.Property(x => x.AgregadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Proyecto).WithMany(x => x.Documentos).HasForeignKey(x => x.ProyectoId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ProyectoDocumentos_Proyecto");
            entity.HasOne(x => x.Blog).WithMany().HasForeignKey(x => x.BlogId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_ProyectoDocumentos_Blog");
            entity.HasIndex(x => x.BlogId).HasDatabaseName("IX_ProyectoDocumentos_Blog");
        });

        modelBuilder.Entity<ProyectoEnlace>(entity =>
        {
            entity.ToTable("ProyectoEnlaces", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Token).HasColumnType("varchar(64)").IsRequired();
            entity.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UQ_ProyectoEnlaces_Token");
            entity.Property(x => x.CodigoHash).HasColumnType("varchar(200)");
            entity.Property(x => x.CodigoCifrado).HasColumnType("varchar(1000)");
            entity.Property(x => x.ExpiraEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.RevocadoEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(x => x.Proyecto).WithMany(x => x.Enlaces).HasForeignKey(x => x.ProyectoId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ProyectoEnlaces_Proyecto");
            entity.HasIndex(x => x.ProyectoId).HasDatabaseName("IX_ProyectoEnlaces_Proyecto");
        });

        modelBuilder.Entity<ProyectoInvitacion>(entity =>
        {
            entity.ToTable("ProyectoInvitaciones", "documentos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Email).HasMaxLength(256);
            entity.Property(x => x.Token).HasColumnType("varchar(64)").IsRequired();
            entity.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UQ_ProyectoInvitaciones_Token");
            entity.Property(x => x.Estado).HasColumnType("varchar(20)").HasDefaultValue("PENDIENTE");
            entity.Property(x => x.ExpiraEn).HasColumnType("datetime2(0)");
            entity.Property(x => x.CodigoHash).HasColumnType("varchar(200)");
            entity.Property(x => x.CodigoCifrado).HasColumnType("varchar(1000)");
            entity.Property(x => x.CreadoEn).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.AceptadaEn).HasColumnType("datetime2(0)");
            entity.HasOne(x => x.Proyecto).WithMany(x => x.Invitaciones).HasForeignKey(x => x.ProyectoId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ProyectoInvitaciones_Proyecto");
            entity.HasIndex(x => x.UsuarioId).HasDatabaseName("IX_ProyectoInvitaciones_Usuario");
            entity.HasIndex(x => new { x.ProyectoId, x.UsuarioId })
                .IsUnique()
                .HasFilter("[UsuarioId] IS NOT NULL AND [Estado] IN ('PENDIENTE','ACEPTADA')")
                .HasDatabaseName("UX_ProyectoInvitaciones_Proyecto_Usuario");
        });

        modelBuilder.Entity<Area>(entity =>
        {
            entity.ToTable("Areas", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(250);
            entity.Property(x => x.Activo).HasDefaultValue(true);
            entity.HasIndex(x => x.Nombre).IsUnique().HasDatabaseName("UQ_Areas_Nombre");
        });

        modelBuilder.Entity<Cargo>(entity =>
        {
            entity.ToTable("Cargos", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(250);
            entity.Property(x => x.Activo).HasDefaultValue(true);
            entity.HasOne(x => x.Area).WithMany(x => x.Cargos).HasForeignKey(x => x.AreaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Cargos_Area");
            entity.HasIndex(x => new { x.AreaId, x.Nombre }).IsUnique().HasDatabaseName("UQ_Cargos_Area_Nombre");
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.ToTable("Usuarios", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.NombreUsuario).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Correo).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Area).HasMaxLength(100);
            entity.Property(x => x.Cargo).HasMaxLength(100);
            entity.Property(x => x.Activo).HasDefaultValue(true);
            entity.Property(x => x.FechaCreacion).HasColumnType("datetime2").HasDefaultValueSql("GETDATE()");
            entity.Property(x => x.FotoPerfilRuta).HasMaxLength(500);
            entity.Ignore(x => x.AreaNombre);
            entity.Ignore(x => x.CargoNombre);
            entity.HasIndex(x => x.NombreUsuario).IsUnique().HasDatabaseName("UQ_NombreUsuario");
            entity.HasIndex(x => x.Correo).IsUnique().HasDatabaseName("UQ_Correo");
            entity.HasOne(x => x.AreaCatalogo).WithMany().HasForeignKey(x => x.AreaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Usuarios_Area");
            entity.HasOne(x => x.CargoCatalogo).WithMany().HasForeignKey(x => x.CargoId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Usuarios_Cargo");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.ToTable("Roles", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(250);
            entity.Property(x => x.Activo).HasDefaultValue(true);
            entity.Property(x => x.FechaCreacion).HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(x => x.Nombre).IsUnique().HasDatabaseName("UQ_Roles_Nombre");
        });

        modelBuilder.Entity<Permiso>(entity =>
        {
            entity.ToTable("Permisos", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(250);
            entity.HasIndex(x => x.Nombre).IsUnique().HasDatabaseName("UQ_Permisos_Nombre");
        });

        modelBuilder.Entity<UsuarioRol>(entity =>
        {
            entity.ToTable("Usuarios_Roles", "autentificacion");
            entity.HasKey(x => new { x.UsuarioId, x.RolId });
            entity.HasOne(x => x.Usuario).WithMany(x => x.UsuariosRoles).HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Usuarios_Roles_Usuarios");
            entity.HasOne(x => x.Rol).WithMany(x => x.UsuariosRoles).HasForeignKey(x => x.RolId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Usuarios_Roles_Roles");
        });

        modelBuilder.Entity<RolPermiso>(entity =>
        {
            entity.ToTable("Roles_Permisos", "autentificacion");
            entity.HasKey(x => new { x.RolId, x.PermisoId });
            entity.HasOne(x => x.Rol).WithMany(x => x.RolesPermisos).HasForeignKey(x => x.RolId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Roles_Permisos_Roles");
            entity.HasOne(x => x.Permiso).WithMany(x => x.RolesPermisos).HasForeignKey(x => x.PermisoId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Roles_Permisos_Permisos");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Token).HasMaxLength(512).IsRequired();
            entity.Property(x => x.Expiracion).HasColumnType("datetime2").IsRequired();
            entity.Property(x => x.Revocado).HasDefaultValue(false);
            entity.Property(x => x.FechaCreacion).HasColumnType("datetime2").HasDefaultValueSql("GETDATE()");
            entity.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UQ_RefreshTokens_Token");
            entity.HasIndex(x => x.UsuarioId).HasDatabaseName("IX_RefreshTokens_UsuarioId");
            entity.HasOne(x => x.Usuario).WithMany(x => x.RefreshTokens).HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RefreshTokens_Usuarios");
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("AuditoriaRegistros", "autentificacion");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityColumn();
            entity.Property(x => x.Entidad).HasMaxLength(100);
            entity.Property(x => x.EntidadId).HasMaxLength(50);
            entity.Property(x => x.Operacion).HasMaxLength(20);
            entity.Property(x => x.Data).HasColumnType("nvarchar(max)");
            entity.Property(x => x.UsuarioResponsable).HasMaxLength(100);
            entity.Property(x => x.FechaEvento).HasColumnType("datetime2").HasDefaultValueSql("GETDATE()");
        });
    }
}
