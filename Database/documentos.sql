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