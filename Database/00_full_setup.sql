-- ==============================================================
-- 00_full_setup.sql
-- Script combinado: ejecuta todo el esquema de Database/ en orden (ver AGENTS.md §4.8).
-- Pensado para una base NUEVA: autentificacion.sql y documentos.sql crean tablas
-- con CREATE TABLE sin IF NOT EXISTS y fallan si ya existen. Los demas scripts
-- si son idempotentes (IF NOT EXISTS / MERGE) y se pueden re-ejecutar.
-- ==============================================================

-- ------------------------------------------------------------
-- Origen: autentificacion.sql
-- ------------------------------------------------------------
IF SCHEMA_ID(N'autentificacion') IS NULL
    EXEC(N'CREATE SCHEMA autentificacion');
GO

create table autentificacion.AuditoriaRegistros
(
    Id                 int identity
        primary key,
    Entidad            varchar(100),
    EntidadId          varchar(50),
    Operacion          varchar(20),
    Data               varchar(max),
    UsuarioResponsable varchar(100),
    FechaEvento        datetime2 default getdate()
)
go

create table autentificacion.Permisos
(
    Id          int identity
        constraint PK_Permisos
            primary key,
    Nombre      nvarchar(100) not null
        constraint UQ_Permisos_Nombre
            unique,
    Descripcion nvarchar(250)
)
go

create table autentificacion.Roles
(
    Id            int identity
        constraint PK_Roles
            primary key,
    Nombre        nvarchar(100)                                    not null
        constraint UQ_Roles_Nombre
            unique,
    Descripcion   nvarchar(250),
    Activo        bit
        constraint DF_Roles_Activo default 1                       not null,
    FechaCreacion datetime2(0)
        constraint DF_Roles_FechaCreacion default sysutcdatetime() not null
)
go

create table autentificacion.Roles_Permisos
(
    RolId     int not null
        constraint FK_Roles_Permisos_Roles
            references autentificacion.Roles,
    PermisoId int not null
        constraint FK_Roles_Permisos_Permisos
            references autentificacion.Permisos,
    constraint PK_Roles_Permisos
        primary key (RolId, PermisoId)
)
go

create table autentificacion.Usuarios
(
    Id            int identity
        primary key,
    NombreUsuario varchar(50)                 not null
        constraint UQ_NombreUsuario
            unique,
    Correo        varchar(100)                not null
        constraint UQ_Correo
            unique,
    PasswordHash  varchar(255)                not null,
    Activo        bit       default 1         not null,
    FechaCreacion datetime2 default getdate() not null
)
go

create table autentificacion.RefreshTokens
(
    Id            int identity
        primary key,
    Token         varchar(512)                not null
        constraint UQ_RefreshTokens_Token
            unique,
    UsuarioId     int                         not null
        constraint FK_RefreshTokens_Usuarios
            references autentificacion.Usuarios
            on delete cascade,
    Expiracion    datetime2                   not null,
    Revocado      bit       default 0         not null,
    FechaCreacion datetime2 default getdate() not null
)
go

create index IX_RefreshTokens_UsuarioId
    on autentificacion.RefreshTokens (UsuarioId)
go

create table autentificacion.Usuarios_Roles
(
    UsuarioId int not null
        constraint FK_Usuarios_Roles_Usuarios
            references autentificacion.Usuarios,
    RolId     int not null
        constraint FK_Usuarios_Roles_Roles
            references autentificacion.Roles,
    constraint PK_Usuarios_Roles
        primary key (UsuarioId, RolId)
)
go

-- ------------------------------------------------------------
-- Origen: documentos.sql
-- ------------------------------------------------------------
-- =========================================
-- BLOG: esquema
-- =========================================

IF SCHEMA_ID(N'documentos') IS NULL
    EXEC(N'CREATE SCHEMA documentos');
GO

CREATE TABLE documentos.Blogs (
    Id               BIGINT IDENTITY(1,1) PRIMARY KEY,
    Slug             NVARCHAR(200)  NOT NULL,
    Titulo           NVARCHAR(250)  NOT NULL,
    Descripcion      NVARCHAR(500)  NULL,
    ContenidoMd      NVARCHAR(MAX)  NOT NULL DEFAULT '',
    PortadaUrl       NVARCHAR(500)  NULL,
    Estado           VARCHAR(20)    NOT NULL DEFAULT 'BORRADOR',   -- BORRADOR | PUBLICADO | ARCHIVADO
    Visibilidad      VARCHAR(20)    NOT NULL DEFAULT 'PRIVADO',    -- PRIVADO | INVITADOS | PUBLICO
    CreadoPorId      INT            NOT NULL,
    CreadoEn         DATETIME2(0)   NOT NULL DEFAULT SYSUTCDATETIME(),
    ActualizadoEn    DATETIME2(0)   NULL,
    PublicadoEn      DATETIME2(0)   NULL,
    EliminadoEn      DATETIME2(0)   NULL,                          -- soft delete
    CONSTRAINT UQ_Blogs_Slug UNIQUE (Slug),
    CONSTRAINT FK_Blogs_Usuario FOREIGN KEY (CreadoPorId) REFERENCES autentificacion.Usuarios(Id),
    CONSTRAINT CK_Blogs_Estado CHECK (Estado IN ('BORRADOR','PUBLICADO','ARCHIVADO')),
    CONSTRAINT CK_Blogs_Visibilidad CHECK (Visibilidad IN ('PRIVADO','INVITADOS','PUBLICO'))
);
CREATE INDEX IX_Blogs_Creador ON documentos.Blogs(CreadoPorId) WHERE EliminadoEn IS NULL;
CREATE INDEX IX_Blogs_Estado_Vis ON documentos.Blogs(Estado, Visibilidad) WHERE EliminadoEn IS NULL;

-- Etiquetas (multiples por blog)
CREATE TABLE documentos.Etiquetas (
    Id      INT IDENTITY(1,1) PRIMARY KEY,
    Nombre  NVARCHAR(60) NOT NULL,
    Slug    NVARCHAR(80) NOT NULL,
    CONSTRAINT UQ_Etiquetas_Slug UNIQUE (Slug)
);

CREATE TABLE documentos.BlogEtiquetas (
    BlogId      BIGINT NOT NULL,
    EtiquetaId  INT    NOT NULL,
    PRIMARY KEY (BlogId, EtiquetaId),
    CONSTRAINT FK_BE_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_BE_Etiqueta FOREIGN KEY (EtiquetaId) REFERENCES documentos.Etiquetas(Id)
);
CREATE INDEX IX_BE_Etiqueta ON documentos.BlogEtiquetas(EtiquetaId);

-- Archivos subidos (imagenes, videos, svg, etc.)
CREATE TABLE documentos.BlogMedia (
    Id            BIGINT IDENTITY(1,1) PRIMARY KEY,
    BlogId        BIGINT        NULL,            -- null mientras se crea el post
    SubidoPorId   INT           NOT NULL,
    NombreOriginal NVARCHAR(260) NOT NULL,
    RutaStorage   NVARCHAR(500) NOT NULL,
    MimeType      VARCHAR(100)  NOT NULL,
    TamanoBytes   BIGINT        NOT NULL,
    CreadoEn      DATETIME2(0)  NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Media_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE SET NULL,
    CONSTRAINT FK_Media_Usuario FOREIGN KEY (SubidoPorId) REFERENCES autentificacion.Usuarios(Id)
);
CREATE INDEX IX_Media_Blog ON documentos.BlogMedia(BlogId);

-- Enlaces compartidos (URL con expiracion, opcionalmente protegidos con codigo)
CREATE TABLE documentos.BlogEnlaces (
    Id             BIGINT IDENTITY(1,1) PRIMARY KEY,
    BlogId         BIGINT        NOT NULL,
    Token          VARCHAR(64)   NOT NULL,        -- aleatorio criptografico, va en la URL
    CodigoHash     VARCHAR(200)  NULL,            -- si no es null, exige codigo (guardar hash, nunca el texto)
    ExpiraEn       DATETIME2(0)  NULL,            -- null = no expira
    MaxUsos        INT           NULL,            -- null = ilimitado
    Usos           INT           NOT NULL DEFAULT 0,
    RevocadoEn     DATETIME2(0)  NULL,
    CreadoPorId    INT           NOT NULL,
    CreadoEn       DATETIME2(0)  NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Enlaces_Token UNIQUE (Token),
    CONSTRAINT FK_Enlaces_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Enlaces_Usuario FOREIGN KEY (CreadoPorId) REFERENCES autentificacion.Usuarios(Id)
);
CREATE INDEX IX_Enlaces_Blog ON documentos.BlogEnlaces(BlogId);

-- Invitaciones (solo ciertos usuarios, por usuario registrado o por correo)
CREATE TABLE documentos.BlogInvitaciones (
    Id               BIGINT IDENTITY(1,1) PRIMARY KEY,
    BlogId           BIGINT        NOT NULL,
    UsuarioId        INT           NULL,          -- usuario del sistema
    Email            NVARCHAR(256) NULL,          -- o correo externo
    Token            VARCHAR(64)   NOT NULL,      -- token de aceptacion
    Estado           VARCHAR(20)   NOT NULL DEFAULT 'PENDIENTE', -- PENDIENTE | ACEPTADA | REVOCADA | EXPIRADA
    ExpiraEn         DATETIME2(0)  NULL,
    InvitadoPorId    INT           NOT NULL,
    CreadoEn         DATETIME2(0)  NOT NULL DEFAULT SYSUTCDATETIME(),
    AceptadaEn       DATETIME2(0)  NULL,
    CONSTRAINT UQ_Inv_Token UNIQUE (Token),
    CONSTRAINT FK_Inv_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Inv_Usuario FOREIGN KEY (UsuarioId) REFERENCES autentificacion.Usuarios(Id),
    CONSTRAINT FK_Inv_InvitadoPor FOREIGN KEY (InvitadoPorId) REFERENCES autentificacion.Usuarios(Id),
    CONSTRAINT CK_Inv_Destino CHECK (UsuarioId IS NOT NULL OR Email IS NOT NULL),
    CONSTRAINT CK_Inv_Estado CHECK (Estado IN ('PENDIENTE','ACEPTADA','REVOCADA','EXPIRADA'))
);
CREATE UNIQUE INDEX UX_Inv_Blog_Usuario ON documentos.BlogInvitaciones(BlogId, UsuarioId)
    WHERE UsuarioId IS NOT NULL AND Estado IN ('PENDIENTE','ACEPTADA');
CREATE INDEX IX_Inv_Usuario ON documentos.BlogInvitaciones(UsuarioId);

-- Bitacora de accesos (auditoria y control de abuso)
CREATE TABLE documentos.BlogAccesosLog (
    Id          BIGINT IDENTITY(1,1) PRIMARY KEY,
    BlogId      BIGINT       NOT NULL,
    UsuarioId   INT          NULL,
    EnlaceId    BIGINT       NULL,
    Metodo      VARCHAR(20)  NOT NULL,     -- AUTOR | INVITACION | ENLACE | CODIGO | PUBLICO
    Exitoso     BIT          NOT NULL,
    Ip          VARCHAR(45)  NULL,
    CreadoEn    DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Log_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE CASCADE
);
CREATE INDEX IX_Log_Blog_Fecha ON documentos.BlogAccesosLog(BlogId, CreadoEn DESC);
-- ------------------------------------------------------------
-- Origen: documentos_categories_approval.sql
-- ------------------------------------------------------------
IF COL_LENGTH('autentificacion.Usuarios', 'Area') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD Area NVARCHAR(100) NULL;
GO

IF COL_LENGTH('autentificacion.Usuarios', 'Cargo') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD Cargo NVARCHAR(100) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'Categoria') IS NULL
    ALTER TABLE documentos.Blogs
        ADD Categoria VARCHAR(20) NOT NULL
            CONSTRAINT DF_Blogs_Categoria DEFAULT ('BLOG') WITH VALUES;
GO

IF COL_LENGTH('documentos.Blogs', 'EstadoAprobacion') IS NULL
    ALTER TABLE documentos.Blogs
        ADD EstadoAprobacion VARCHAR(20) NOT NULL
            CONSTRAINT DF_Blogs_EstadoAprobacion DEFAULT ('NO_REQUERIDA') WITH VALUES;
GO

IF COL_LENGTH('documentos.Blogs', 'AprobadoPorId') IS NULL
    ALTER TABLE documentos.Blogs ADD AprobadoPorId INT NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'AprobadoEn') IS NULL
    ALTER TABLE documentos.Blogs ADD AprobadoEn DATETIME2(0) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'AreaDestino') IS NULL
    ALTER TABLE documentos.Blogs ADD AreaDestino NVARCHAR(100) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'CargoDestino') IS NULL
    ALTER TABLE documentos.Blogs ADD CargoDestino NVARCHAR(100) NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_Categoria' AND parent_object_id = OBJECT_ID('documentos.Blogs'))
    ALTER TABLE documentos.Blogs ADD CONSTRAINT CK_Blogs_Categoria
        CHECK (Categoria IN ('BLOG', 'CIRCULARES', 'MANUALES', 'PROCEDIMIENTOS', 'POLITICAS'));
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_EstadoAprobacion' AND parent_object_id = OBJECT_ID('documentos.Blogs'))
    ALTER TABLE documentos.Blogs ADD CONSTRAINT CK_Blogs_EstadoAprobacion
        CHECK (EstadoAprobacion IN ('NO_REQUERIDA', 'PENDIENTE', 'VALIDADO'));
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = 'FK_Blogs_AprobadoPor' AND parent_object_id = OBJECT_ID('documentos.Blogs'))
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_AprobadoPor
        FOREIGN KEY (AprobadoPorId) REFERENCES autentificacion.Usuarios(Id);
GO

IF OBJECT_ID('documentos.BlogAprobaciones', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogAprobaciones (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        BlogId BIGINT NOT NULL,
        UsuarioId INT NOT NULL,
        ValidadoEn DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Aprobaciones_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_Aprobaciones_Usuario FOREIGN KEY (UsuarioId)
            REFERENCES autentificacion.Usuarios(Id)
    );
    CREATE INDEX IX_Aprobaciones_Blog_Fecha
        ON documentos.BlogAprobaciones(BlogId, ValidadoEn);
END;
GO

-- ------------------------------------------------------------
-- Origen: organization_catalogs.sql
-- ------------------------------------------------------------
IF OBJECT_ID('autentificacion.Areas', 'U') IS NULL
BEGIN
    CREATE TABLE autentificacion.Areas (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Areas PRIMARY KEY,
        Nombre NVARCHAR(100) NOT NULL,
        Descripcion NVARCHAR(250) NULL,
        Activo BIT NOT NULL CONSTRAINT DF_Areas_Activo DEFAULT (1)
    );
END;
GO

IF OBJECT_ID('autentificacion.Cargos', 'U') IS NULL
BEGIN
    CREATE TABLE autentificacion.Cargos (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Cargos PRIMARY KEY,
        AreaId INT NOT NULL,
        Nombre NVARCHAR(100) NOT NULL,
        Descripcion NVARCHAR(250) NULL,
        Activo BIT NOT NULL CONSTRAINT DF_Cargos_Activo DEFAULT (1),
        CONSTRAINT FK_Cargos_Area FOREIGN KEY (AreaId)
            REFERENCES autentificacion.Areas(Id)
    );
END;
GO

IF COL_LENGTH('autentificacion.Usuarios', 'AreaId') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD AreaId INT NULL;
GO

IF COL_LENGTH('autentificacion.Usuarios', 'CargoId') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD CargoId INT NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'AreaDestinoId') IS NULL
    ALTER TABLE documentos.Blogs ADD AreaDestinoId INT NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'CargoDestinoId') IS NULL
    ALTER TABLE documentos.Blogs ADD CargoDestinoId INT NULL;
GO

;WITH NombresArea AS (
    SELECT NULLIF(LTRIM(RTRIM(Area)), '') AS Nombre
    FROM autentificacion.Usuarios
    UNION
    SELECT NULLIF(LTRIM(RTRIM(AreaDestino)), '')
    FROM documentos.Blogs
)
INSERT INTO autentificacion.Areas (Nombre)
SELECT CONVERT(NVARCHAR(100), n.Nombre)
FROM NombresArea n
WHERE n.Nombre IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM autentificacion.Areas a WHERE a.Nombre = n.Nombre
  );
GO

IF (
    EXISTS (
        SELECT 1 FROM autentificacion.Usuarios
        WHERE NULLIF(LTRIM(RTRIM(Cargo)), '') IS NOT NULL
          AND NULLIF(LTRIM(RTRIM(Area)), '') IS NULL
    ) OR EXISTS (
        SELECT 1 FROM documentos.Blogs
        WHERE NULLIF(LTRIM(RTRIM(CargoDestino)), '') IS NOT NULL
          AND NULLIF(LTRIM(RTRIM(AreaDestino)), '') IS NULL
    )
)
AND NOT EXISTS (
    SELECT 1 FROM autentificacion.Areas WHERE Nombre = N'SIN AREA'
)
    INSERT INTO autentificacion.Areas (Nombre) VALUES (N'SIN AREA');
GO

;WITH Destinos AS (
    SELECT
        COALESCE(NULLIF(LTRIM(RTRIM(Area)), ''), N'SIN AREA') AS AreaNombre,
        NULLIF(LTRIM(RTRIM(Cargo)), '') AS CargoNombre
    FROM autentificacion.Usuarios
    UNION
    SELECT
        COALESCE(NULLIF(LTRIM(RTRIM(AreaDestino)), ''), N'SIN AREA'),
        NULLIF(LTRIM(RTRIM(CargoDestino)), '')
    FROM documentos.Blogs
)
INSERT INTO autentificacion.Cargos (AreaId, Nombre)
SELECT a.Id, CONVERT(NVARCHAR(100), d.CargoNombre)
FROM Destinos d
INNER JOIN autentificacion.Areas a ON a.Nombre = d.AreaNombre
WHERE d.CargoNombre IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM autentificacion.Cargos c
      WHERE c.AreaId = a.Id AND c.Nombre = d.CargoNombre
  );
GO

UPDATE u
SET AreaId = COALESCE(u.AreaId, a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(u.Area)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(u.Cargo)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END),
    CargoId = COALESCE(u.CargoId, c.Id)
FROM autentificacion.Usuarios u
LEFT JOIN autentificacion.Areas a ON a.Nombre = NULLIF(LTRIM(RTRIM(u.Area)), '')
LEFT JOIN autentificacion.Areas fallbackArea ON fallbackArea.Nombre = N'SIN AREA'
LEFT JOIN autentificacion.Cargos c
    ON c.AreaId = COALESCE(a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(u.Area)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(u.Cargo)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END)
   AND c.Nombre = NULLIF(LTRIM(RTRIM(u.Cargo)), '')
WHERE u.AreaId IS NULL OR u.CargoId IS NULL;
GO

UPDATE b
SET AreaDestinoId = COALESCE(b.AreaDestinoId, a.Id),
    CargoDestinoId = COALESCE(b.CargoDestinoId, c.Id)
FROM documentos.Blogs b
LEFT JOIN autentificacion.Areas a ON a.Nombre = NULLIF(LTRIM(RTRIM(b.AreaDestino)), '')
LEFT JOIN autentificacion.Areas fallbackArea ON fallbackArea.Nombre = N'SIN AREA'
LEFT JOIN autentificacion.Cargos c
    ON c.AreaId = COALESCE(a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(b.AreaDestino)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(b.CargoDestino)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END)
   AND c.Nombre = NULLIF(LTRIM(RTRIM(b.CargoDestino)), '')
WHERE b.AreaDestinoId IS NULL OR b.CargoDestinoId IS NULL;
GO

IF EXISTS (
    SELECT 1 FROM autentificacion.Usuarios
    WHERE (NULLIF(LTRIM(RTRIM(Area)), '') IS NOT NULL AND AreaId IS NULL)
       OR (NULLIF(LTRIM(RTRIM(Cargo)), '') IS NOT NULL AND CargoId IS NULL)
)
    THROW 51001, 'No se pudieron migrar todas las áreas/cargos de usuarios.', 1;
GO

IF EXISTS (
    SELECT 1 FROM documentos.Blogs
    WHERE (NULLIF(LTRIM(RTRIM(AreaDestino)), '') IS NOT NULL AND AreaDestinoId IS NULL)
       OR (NULLIF(LTRIM(RTRIM(CargoDestino)), '') IS NOT NULL AND CargoDestinoId IS NULL)
)
    THROW 51002, 'No se pudieron migrar todas las áreas/cargos destino de documentos.', 1;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Areas_Nombre' AND object_id = OBJECT_ID('autentificacion.Areas')
)
    CREATE UNIQUE INDEX UQ_Areas_Nombre ON autentificacion.Areas(Nombre);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Cargos_Area_Nombre' AND object_id = OBJECT_ID('autentificacion.Cargos')
)
    CREATE UNIQUE INDEX UQ_Cargos_Area_Nombre ON autentificacion.Cargos(AreaId, Nombre);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Cargos_Area')
    ALTER TABLE autentificacion.Cargos ADD CONSTRAINT FK_Cargos_Area
        FOREIGN KEY (AreaId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Area')
    ALTER TABLE autentificacion.Usuarios ADD CONSTRAINT FK_Usuarios_Area
        FOREIGN KEY (AreaId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Cargo')
    ALTER TABLE autentificacion.Usuarios ADD CONSTRAINT FK_Usuarios_Cargo
        FOREIGN KEY (CargoId) REFERENCES autentificacion.Cargos(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_AreaDestino')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_AreaDestino
        FOREIGN KEY (AreaDestinoId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_CargoDestino')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_CargoDestino
        FOREIGN KEY (CargoDestinoId) REFERENCES autentificacion.Cargos(Id);
GO

-- ------------------------------------------------------------
-- Origen: documents_multiple_audiences.sql
-- ------------------------------------------------------------
IF OBJECT_ID('documentos.BlogAreasDestino', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogAreasDestino (
        BlogId BIGINT NOT NULL,
        AreaId INT NOT NULL,
        CONSTRAINT PK_BlogAreasDestino PRIMARY KEY (BlogId, AreaId),
        CONSTRAINT FK_BlogAreasDestino_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogAreasDestino_Area FOREIGN KEY (AreaId)
            REFERENCES autentificacion.Areas(Id)
    );
    CREATE INDEX IX_BlogAreasDestino_Area
        ON documentos.BlogAreasDestino(AreaId);
END;
GO

IF OBJECT_ID('documentos.BlogCargosDestino', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogCargosDestino (
        BlogId BIGINT NOT NULL,
        CargoId INT NOT NULL,
        CONSTRAINT PK_BlogCargosDestino PRIMARY KEY (BlogId, CargoId),
        CONSTRAINT FK_BlogCargosDestino_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogCargosDestino_Cargo FOREIGN KEY (CargoId)
            REFERENCES autentificacion.Cargos(Id)
    );
    CREATE INDEX IX_BlogCargosDestino_Cargo
        ON documentos.BlogCargosDestino(CargoId);
END;
GO

IF COL_LENGTH('documentos.Blogs', 'AreaDestinoId') IS NOT NULL
    INSERT INTO documentos.BlogAreasDestino (BlogId, AreaId)
    SELECT b.Id, b.AreaDestinoId
    FROM documentos.Blogs b
    WHERE b.AreaDestinoId IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogAreasDestino t
          WHERE t.BlogId = b.Id AND t.AreaId = b.AreaDestinoId
      );
GO

IF COL_LENGTH('documentos.Blogs', 'CargoDestinoId') IS NOT NULL
    INSERT INTO documentos.BlogCargosDestino (BlogId, CargoId)
    SELECT b.Id, b.CargoDestinoId
    FROM documentos.Blogs b
    WHERE b.CargoDestinoId IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogCargosDestino t
          WHERE t.BlogId = b.Id AND t.CargoId = b.CargoDestinoId
      );
GO

-- ------------------------------------------------------------
-- Origen: blogs_permissions_seed.sql
-- ------------------------------------------------------------
-- Idempotent seed for the existing autentificacion.Permisos table.
MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blogs.crear'),
    (N'blogs.editar'),
    (N'blogs.eliminar'),
    (N'blogs.publicar'),
    (N'blogs.compartir'),
    (N'blogs.ver-todos'),
    (N'documentos.aprobar'),
    (N'documentos.grupos.editar'),
    (N'areas.editar'),
    (N'usuarios.editar'),
    (N'roles.editar'),
    (N'usuarios.roles.editar'),
    (N'usuario.ver-detalle-visita'),
    (N'blog-ver-circulares'),
    (N'blog-ver-procedimientos'),
    (N'blog-ver-manuales'),
    (N'blog-ver-politicas'),
    (N'blog-ver-codigos'),
    (N'blog-ver-reglamentos'),
    (N'blog-ver-lineamientos'),
    (N'blog-ver-guias'),
    (N'blog-ver-planes'),
    (N'blog-ver-programas')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);

-- ------------------------------------------------------------
-- Origen: document_versions_approval_groups.sql
-- ------------------------------------------------------------
IF OBJECT_ID('documentos.GruposRevision', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.GruposRevision (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_GruposRevision PRIMARY KEY,
        Nombre NVARCHAR(120) NOT NULL,
        Activo BIT NOT NULL CONSTRAINT DF_GruposRevision_Activo DEFAULT (1)
    );
    CREATE UNIQUE INDEX UQ_GruposRevision_Nombre
        ON documentos.GruposRevision(Nombre);
END;
GO

IF OBJECT_ID('documentos.GruposRevisionUsuarios', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.GruposRevisionUsuarios (
        GrupoId INT NOT NULL,
        UsuarioId INT NOT NULL,
        CONSTRAINT PK_GruposRevisionUsuarios PRIMARY KEY (GrupoId, UsuarioId),
        CONSTRAINT FK_GruposRevisionUsuarios_Grupo FOREIGN KEY (GrupoId)
            REFERENCES documentos.GruposRevision(Id) ON DELETE CASCADE,
        CONSTRAINT FK_GruposRevisionUsuarios_Usuario FOREIGN KEY (UsuarioId)
            REFERENCES autentificacion.Usuarios(Id)
    );
    CREATE INDEX IX_GruposRevisionUsuarios_Usuario
        ON documentos.GruposRevisionUsuarios(UsuarioId);
END;
GO

IF OBJECT_ID('documentos.BlogVersiones', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogVersiones (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_BlogVersiones PRIMARY KEY,
        BlogId BIGINT NOT NULL,
        Numero INT NOT NULL,
        GrupoId INT NULL,
        GrupoNombre NVARCHAR(120) NOT NULL,
        ModificadoPorId INT NOT NULL,
        ModificadoEn DATETIME2(0) NOT NULL,
        Estado VARCHAR(20) NOT NULL,
        Titulo NVARCHAR(250) NOT NULL,
        Descripcion NVARCHAR(500) NULL,
        ContenidoMd NVARCHAR(MAX) NOT NULL,
        PortadaUrl NVARCHAR(500) NULL,
        EtiquetasJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BlogVersiones_Etiquetas DEFAULT ('[]'),
        MediaIdsJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BlogVersiones_Media DEFAULT ('[]'),
        CONSTRAINT FK_BlogVersiones_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogVersiones_Grupo FOREIGN KEY (GrupoId)
            REFERENCES documentos.GruposRevision(Id),
        CONSTRAINT FK_BlogVersiones_Modificador FOREIGN KEY (ModificadoPorId)
            REFERENCES autentificacion.Usuarios(Id),
        CONSTRAINT UQ_BlogVersiones_Blog_Numero UNIQUE (BlogId, Numero)
    );
    CREATE INDEX IX_BlogVersiones_Estado_Fecha
        ON documentos.BlogVersiones(Estado, ModificadoEn);
END;
GO

IF OBJECT_ID('documentos.BlogVersionApartados', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogVersionApartados (
        VersionId BIGINT NOT NULL,
        Nombre NVARCHAR(150) NOT NULL,
        CONSTRAINT PK_BlogVersionApartados PRIMARY KEY (VersionId, Nombre),
        CONSTRAINT FK_BlogVersionApartados_Version FOREIGN KEY (VersionId)
            REFERENCES documentos.BlogVersiones(Id) ON DELETE CASCADE
    );
END;
GO

IF OBJECT_ID('documentos.BlogVersionRevisores', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogVersionRevisores (
        VersionId BIGINT NOT NULL,
        UsuarioId INT NOT NULL,
        ValidadoEn DATETIME2(0) NULL,
        CONSTRAINT PK_BlogVersionRevisores PRIMARY KEY (VersionId, UsuarioId),
        CONSTRAINT FK_BlogVersionRevisores_Version FOREIGN KEY (VersionId)
            REFERENCES documentos.BlogVersiones(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogVersionRevisores_Usuario FOREIGN KEY (UsuarioId)
            REFERENCES autentificacion.Usuarios(Id)
    );
    CREATE INDEX IX_BlogVersionRevisores_Usuario
        ON documentos.BlogVersionRevisores(UsuarioId, VersionId);
END;
GO

IF EXISTS (
    SELECT 1
    FROM documentos.Blogs b
    WHERE b.Categoria <> 'BLOG'
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogVersiones v WHERE v.BlogId = b.Id
      )
)
BEGIN
    INSERT INTO documentos.BlogVersiones (
        BlogId, Numero, GrupoId, GrupoNombre, ModificadoPorId, ModificadoEn, Estado,
        Titulo, Descripcion, ContenidoMd, PortadaUrl, EtiquetasJson, MediaIdsJson
    )
    SELECT
        b.Id, 1, NULL, N'Historial anterior a control de versiones',
        b.CreadoPorId, b.CreadoEn,
        CASE WHEN b.Estado = 'PUBLICADO' AND b.EstadoAprobacion = 'VALIDADO'
             THEN 'PUBLICADO' ELSE 'LEGACY' END,
        b.Titulo, b.Descripcion, b.ContenidoMd, b.PortadaUrl, N'[]', N'[]'
    FROM documentos.Blogs b
    WHERE b.Categoria <> 'BLOG'
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogVersiones v WHERE v.BlogId = b.Id
      );

    INSERT INTO documentos.BlogVersionApartados (VersionId, Nombre)
    SELECT v.Id, N'Contenido inicial (sin historial previo)'
    FROM documentos.BlogVersiones v
    WHERE v.GrupoId IS NULL
      AND v.GrupoNombre = N'Historial anterior a control de versiones'
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogVersionApartados s WHERE s.VersionId = v.Id
      );
END;
GO

-- ------------------------------------------------------------
-- Origen: document_process_fields.sql
-- ------------------------------------------------------------
IF COL_LENGTH('documentos.Blogs', 'Codigo') IS NULL
    ALTER TABLE documentos.Blogs ADD Codigo VARCHAR(50) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'TipoProceso') IS NULL
    ALTER TABLE documentos.Blogs ADD TipoProceso NVARCHAR(100) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'Macroproceso') IS NULL
    ALTER TABLE documentos.Blogs ADD Macroproceso NVARCHAR(150) NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'Subproceso') IS NULL
    ALTER TABLE documentos.Blogs ADD Subproceso NVARCHAR(150) NULL;
GO

-- ------------------------------------------------------------
-- Origen: blog_templates.sql
-- ------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'BlogPlantillas')
BEGIN
    CREATE TABLE documentos.BlogPlantillas (
        Id NVARCHAR(32) NOT NULL PRIMARY KEY,
        Nombre NVARCHAR(150) NOT NULL,
        ConfiguracionJson NVARCHAR(MAX) NOT NULL,
        CreadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_BlogPlantillas_CreadoEn DEFAULT SYSUTCDATETIME(),
        ActualizadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_BlogPlantillas_ActualizadoEn DEFAULT SYSUTCDATETIME()
    );
END
GO

IF COL_LENGTH('documentos.Blogs', 'PlantillaId') IS NULL
    ALTER TABLE documentos.Blogs ADD PlantillaId NVARCHAR(32) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_Plantilla')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_Plantilla
        FOREIGN KEY (PlantillaId) REFERENCES documentos.BlogPlantillas(Id) ON DELETE SET NULL;
GO

-- ------------------------------------------------------------
-- Origen: circulares_acuse_pdf.sql
-- ------------------------------------------------------------
IF COL_LENGTH('documentos.Blogs', 'ContenidoPdfMediaId') IS NULL
    ALTER TABLE documentos.Blogs ADD ContenidoPdfMediaId BIGINT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_ContenidoPdfMedia')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_ContenidoPdfMedia
        FOREIGN KEY (ContenidoPdfMediaId) REFERENCES documentos.BlogMedia(Id) ON DELETE SET NULL;
GO

IF COL_LENGTH('documentos.BlogVersiones', 'ContenidoPdfMediaId') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD ContenidoPdfMediaId BIGINT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_BlogVersiones_ContenidoPdfMedia')
    ALTER TABLE documentos.BlogVersiones ADD CONSTRAINT FK_BlogVersiones_ContenidoPdfMedia
        FOREIGN KEY (ContenidoPdfMediaId) REFERENCES documentos.BlogMedia(Id) ON DELETE SET NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'BlogAcusesEnterado')
BEGIN
    CREATE TABLE documentos.BlogAcusesEnterado (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        BlogId BIGINT NOT NULL,
        UsuarioId INT NOT NULL,
        EnteradoEn DATETIME2(0) NOT NULL CONSTRAINT DF_BlogAcusesEnterado_EnteradoEn DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Acuses_Blog FOREIGN KEY (BlogId) REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_Acuses_Blog_Usuario UNIQUE (BlogId, UsuarioId)
    );
    CREATE INDEX IX_Acuses_Blog ON documentos.BlogAcusesEnterado(BlogId);
END
GO

-- ------------------------------------------------------------
-- Origen: email_notifications.sql
-- ------------------------------------------------------------
-- ==============================================================
-- email_notifications.sql
-- Bandeja de salida de correos (patrón outbox) para que ninguna notificación se pierda
-- aunque la API se reinicie o el servidor SMTP falle.
--
--  * NotificacionesCorreo: evento del flujo documental (publicado, en revisión, validado).
--    Se inserta en la MISMA transacción que el cambio del documento.
--  * CorreosSalida: un correo por destinatario, generado al procesar el evento o al crear
--    una invitación. Se reintenta con espera creciente hasta EmailSettings:MaxIntentos.
-- Idempotente.
-- ==============================================================

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'NotificacionesCorreo')
BEGIN
    CREATE TABLE documentos.NotificacionesCorreo (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Tipo VARCHAR(20) NOT NULL,
        BlogId BIGINT NOT NULL,
        VersionId BIGINT NULL,
        Estado VARCHAR(20) NOT NULL CONSTRAINT DF_NotificacionesCorreo_Estado DEFAULT 'PENDIENTE',
        Intentos INT NOT NULL CONSTRAINT DF_NotificacionesCorreo_Intentos DEFAULT 0,
        UltimoError NVARCHAR(1000) NULL,
        CreadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_NotificacionesCorreo_CreadoEn DEFAULT SYSUTCDATETIME(),
        ProcesadoEn DATETIME2(0) NULL,
        CONSTRAINT CK_NotificacionesCorreo_Tipo CHECK (Tipo IN ('PUBLICADO', 'EN_REVISION', 'VALIDADO')),
        CONSTRAINT CK_NotificacionesCorreo_Estado CHECK (Estado IN ('PENDIENTE', 'PROCESADA', 'ERROR')),
        CONSTRAINT FK_NotificacionesCorreo_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        -- Sin cascada: BlogVersiones ya cuelga de Blogs en cascada (evita rutas múltiples).
        CONSTRAINT FK_NotificacionesCorreo_Version FOREIGN KEY (VersionId)
            REFERENCES documentos.BlogVersiones(Id)
    );
    CREATE INDEX IX_NotificacionesCorreo_Estado ON documentos.NotificacionesCorreo(Estado, Id);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'CorreosSalida')
BEGIN
    CREATE TABLE documentos.CorreosSalida (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        NotificacionId BIGINT NULL,
        Destinatario NVARCHAR(256) NOT NULL,
        NombreDestinatario NVARCHAR(150) NULL,
        Asunto NVARCHAR(300) NOT NULL,
        CuerpoHtml NVARCHAR(MAX) NOT NULL,
        Estado VARCHAR(20) NOT NULL CONSTRAINT DF_CorreosSalida_Estado DEFAULT 'PENDIENTE',
        Intentos INT NOT NULL CONSTRAINT DF_CorreosSalida_Intentos DEFAULT 0,
        ProximoIntentoEn DATETIME2(0) NULL,
        UltimoError NVARCHAR(1000) NULL,
        CreadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_CorreosSalida_CreadoEn DEFAULT SYSUTCDATETIME(),
        EnviadoEn DATETIME2(0) NULL,
        CONSTRAINT CK_CorreosSalida_Estado CHECK (Estado IN ('PENDIENTE', 'ENVIADO', 'ERROR')),
        CONSTRAINT FK_CorreosSalida_Notificacion FOREIGN KEY (NotificacionId)
            REFERENCES documentos.NotificacionesCorreo(Id) ON DELETE SET NULL
    );
    CREATE INDEX IX_CorreosSalida_Pendientes ON documentos.CorreosSalida(Estado, ProximoIntentoEn, Id);
    -- Un mismo evento no genera dos correos para la misma dirección.
    CREATE UNIQUE INDEX UX_CorreosSalida_Notificacion_Destinatario
        ON documentos.CorreosSalida(NotificacionId, Destinatario)
        WHERE NotificacionId IS NOT NULL;
END
GO

-- ------------------------------------------------------------
-- Origen: document_categories_codigos_reglamentos_lineamientos.sql
-- ------------------------------------------------------------
-- Categorías CODIGOS, REGLAMENTOS y LINEAMIENTOS: se comportan igual que MANUALES.
-- Idempotente: se puede ejecutar más de una vez.

-- 1. Amplía los valores aceptados en documentos.Blogs.Categoria.
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_Categoria'
      AND parent_object_id = OBJECT_ID('documentos.Blogs')
      AND (definition NOT LIKE '%CODIGOS%'
           OR definition NOT LIKE '%REGLAMENTOS%'
           OR definition NOT LIKE '%LINEAMIENTOS%'))
    ALTER TABLE documentos.Blogs DROP CONSTRAINT CK_Blogs_Categoria;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_Categoria' AND parent_object_id = OBJECT_ID('documentos.Blogs'))
    ALTER TABLE documentos.Blogs ADD CONSTRAINT CK_Blogs_Categoria
        CHECK (Categoria IN ('BLOG', 'CIRCULARES', 'MANUALES', 'PROCEDIMIENTOS', 'POLITICAS',
                             'CODIGOS', 'REGLAMENTOS', 'LINEAMIENTOS'));
GO

-- 2. Permisos de listado por categoría.
MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blog-ver-codigos'),
    (N'blog-ver-reglamentos'),
    (N'blog-ver-lineamientos')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- 3. Los roles que ya pueden listar manuales reciben también las categorías nuevas.
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos manuales
    ON manuales.Id = rp.PermisoId AND manuales.Nombre = N'blog-ver-manuales'
INNER JOIN autentificacion.Permisos nuevo
    ON nuevo.Nombre IN (N'blog-ver-codigos', N'blog-ver-reglamentos', N'blog-ver-lineamientos')
WHERE NOT EXISTS (
    SELECT 1 FROM autentificacion.Roles_Permisos existente
    WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO

-- ------------------------------------------------------------
-- Origen: document_categories_guias_planes_programas.sql
-- ------------------------------------------------------------
-- Categorías GUIAS, PLANES y PROGRAMAS: se comportan igual que MANUALES.
-- Idempotente: se puede ejecutar más de una vez. La restricción incluye todas las categorías,
-- así que funciona aunque aún no se haya ejecutado document_categories_codigos_reglamentos_lineamientos.sql.

-- 1. Amplía los valores aceptados en documentos.Blogs.Categoria.
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_Categoria'
      AND parent_object_id = OBJECT_ID('documentos.Blogs')
      AND (definition NOT LIKE '%CODIGOS%'
           OR definition NOT LIKE '%REGLAMENTOS%'
           OR definition NOT LIKE '%LINEAMIENTOS%'
           OR definition NOT LIKE '%GUIAS%'
           OR definition NOT LIKE '%PLANES%'
           OR definition NOT LIKE '%PROGRAMAS%'))
    ALTER TABLE documentos.Blogs DROP CONSTRAINT CK_Blogs_Categoria;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Blogs_Categoria' AND parent_object_id = OBJECT_ID('documentos.Blogs'))
    ALTER TABLE documentos.Blogs ADD CONSTRAINT CK_Blogs_Categoria
        CHECK (Categoria IN ('BLOG', 'CIRCULARES', 'MANUALES', 'PROCEDIMIENTOS', 'POLITICAS',
                             'CODIGOS', 'REGLAMENTOS', 'LINEAMIENTOS',
                             'GUIAS', 'PLANES', 'PROGRAMAS'));
GO

-- 2. Permisos de listado por categoría.
MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blog-ver-guias'),
    (N'blog-ver-planes'),
    (N'blog-ver-programas')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- 3. Los roles que ya pueden listar manuales reciben también las categorías nuevas.
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos manuales
    ON manuales.Id = rp.PermisoId AND manuales.Nombre = N'blog-ver-manuales'
INNER JOIN autentificacion.Permisos nuevo
    ON nuevo.Nombre IN (N'blog-ver-guias', N'blog-ver-planes', N'blog-ver-programas')
WHERE NOT EXISTS (
    SELECT 1 FROM autentificacion.Roles_Permisos existente
    WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO

-- ============================================================
-- 14. blog_links_visible_code.sql
-- ============================================================
-- Código de acceso visible de los enlaces compartidos.
-- Guarda el código cifrado (ASP.NET Data Protection) junto al hash BCrypt, para que el autor
-- pueda volver a consultarlo en el panel. La validación sigue usando CodigoHash.
-- Idempotente.

IF COL_LENGTH('documentos.BlogEnlaces', 'CodigoCifrado') IS NULL
BEGIN
    ALTER TABLE documentos.BlogEnlaces ADD CodigoCifrado VARCHAR(1000) NULL;
END
GO

-- ============================================================
-- 15. blog_invitations_code_reads.sql
-- ============================================================
-- Código de acceso y máximo de lecturas en las invitaciones.
-- CodigoHash (BCrypt) valida el código; CodigoCifrado (Data Protection) permite mostrarlo en el panel.
-- MaxUsos NULL = lecturas ilimitadas; Usos cuenta las lecturas hechas con el token.
-- Idempotente.

IF COL_LENGTH('documentos.BlogInvitaciones', 'CodigoHash') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD CodigoHash VARCHAR(200) NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'CodigoCifrado') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD CodigoCifrado VARCHAR(1000) NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'MaxUsos') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD MaxUsos INT NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'Usos') IS NULL
    ALTER TABLE documentos.BlogInvitaciones
        ADD Usos INT NOT NULL CONSTRAINT DF_Inv_Usos DEFAULT 0;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Inv_MaxUsos' AND parent_object_id = OBJECT_ID('documentos.BlogInvitaciones'))
    ALTER TABLE documentos.BlogInvitaciones
        ADD CONSTRAINT CK_Inv_MaxUsos CHECK (MaxUsos IS NULL OR MaxUsos > 0);
GO

-- ============================================================
-- 16. document_process_field_proceso.sql
-- ============================================================
-- Campo "Proceso" de la clasificación documental (entre Macroproceso y Subproceso).
-- Idempotente.

IF COL_LENGTH('documentos.Blogs', 'Proceso') IS NULL
    ALTER TABLE documentos.Blogs ADD Proceso NVARCHAR(150) NULL;
GO

-- ============================================================
-- 17. document_versions_labels.sql
-- ============================================================
-- Versiones: número visible editable (Etiqueta, p. ej. "2.1.2"), borrado lógico y permisos.
-- Idempotente.

IF COL_LENGTH('documentos.BlogVersiones', 'Etiqueta') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD Etiqueta VARCHAR(20) NULL;
GO

IF COL_LENGTH('documentos.BlogVersiones', 'EliminadoEn') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD EliminadoEn DATETIME2(0) NULL;
GO

IF COL_LENGTH('documentos.BlogVersiones', 'EliminadoPorId') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD EliminadoPorId INT NULL
        CONSTRAINT FK_BlogVersiones_EliminadoPor REFERENCES autentificacion.Usuarios(Id);
GO

-- Las versiones existentes reciben "{Numero}.0.0" (único por documento, porque Numero lo es).
UPDATE documentos.BlogVersiones SET Etiqueta = CONCAT(Numero, '.0.0') WHERE Etiqueta IS NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UX_BlogVersiones_Blog_Etiqueta' AND object_id = OBJECT_ID('documentos.BlogVersiones'))
    CREATE UNIQUE INDEX UX_BlogVersiones_Blog_Etiqueta
        ON documentos.BlogVersiones(BlogId, Etiqueta)
        WHERE Etiqueta IS NOT NULL AND EliminadoEn IS NULL;
GO

MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'documentos.versiones.editar'),
    (N'documentos.versiones.eliminar')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- Quien ya edita contenido ajeno puede administrar versiones; quien ya elimina, eliminarlas.
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos base ON base.Id = rp.PermisoId
INNER JOIN autentificacion.Permisos nuevo
    ON (base.Nombre = N'blogs.editar' AND nuevo.Nombre = N'documentos.versiones.editar')
    OR (base.Nombre = N'blogs.eliminar' AND nuevo.Nombre = N'documentos.versiones.eliminar')
WHERE NOT EXISTS (
    SELECT 1 FROM autentificacion.Roles_Permisos existente
    WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO

-- ============================================================
-- 18. document_versions_change_description.sql
-- ============================================================
-- Control de cambios: descripción editable de la modificación de cada versión.
-- Si queda NULL, el control de cambios muestra los apartados afectados.
-- Idempotente.

IF COL_LENGTH('documentos.BlogVersiones', 'DescripcionCambio') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD DescripcionCambio NVARCHAR(1000) NULL;
GO
