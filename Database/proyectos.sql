-- Proyectos: colecciones con nombre de blogs/documentos (de cualquier categoría) ya existentes,
-- con un enlace público (igual que BlogEnlaces) para ver el proyecto y sus documentos sin sesión.
-- Idempotente.

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Proyectos' AND schema_id = SCHEMA_ID('documentos'))
    CREATE TABLE documentos.Proyectos
    (
        Id            BIGINT IDENTITY
            CONSTRAINT PK_Proyectos PRIMARY KEY,
        Nombre        NVARCHAR(200) NOT NULL,
        Descripcion   NVARCHAR(1000) NULL,
        CreadoPorId   INT NOT NULL
            CONSTRAINT FK_Proyectos_CreadoPor REFERENCES autentificacion.Usuarios (Id),
        CreadoEn      DATETIME2(0) NOT NULL CONSTRAINT DF_Proyectos_CreadoEn DEFAULT SYSUTCDATETIME(),
        ActualizadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_Proyectos_ActualizadoEn DEFAULT SYSUTCDATETIME(),
        EliminadoEn   DATETIME2(0) NULL
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Proyectos_CreadoPor' AND object_id = OBJECT_ID('documentos.Proyectos'))
    CREATE INDEX IX_Proyectos_CreadoPor ON documentos.Proyectos (CreadoPorId) WHERE EliminadoEn IS NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProyectoDocumentos' AND schema_id = SCHEMA_ID('documentos'))
    CREATE TABLE documentos.ProyectoDocumentos
    (
        ProyectoId   BIGINT NOT NULL
            CONSTRAINT FK_ProyectoDocumentos_Proyecto REFERENCES documentos.Proyectos (Id) ON DELETE CASCADE,
        BlogId       BIGINT NOT NULL
            CONSTRAINT FK_ProyectoDocumentos_Blog REFERENCES documentos.Blogs (Id),
        AgregadoPorId INT NOT NULL
            CONSTRAINT FK_ProyectoDocumentos_AgregadoPor REFERENCES autentificacion.Usuarios (Id),
        AgregadoEn   DATETIME2(0) NOT NULL CONSTRAINT DF_ProyectoDocumentos_AgregadoEn DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_ProyectoDocumentos PRIMARY KEY (ProyectoId, BlogId)
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProyectoDocumentos_Blog' AND object_id = OBJECT_ID('documentos.ProyectoDocumentos'))
    CREATE INDEX IX_ProyectoDocumentos_Blog ON documentos.ProyectoDocumentos (BlogId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProyectoEnlaces' AND schema_id = SCHEMA_ID('documentos'))
    CREATE TABLE documentos.ProyectoEnlaces
    (
        Id            BIGINT IDENTITY
            CONSTRAINT PK_ProyectoEnlaces PRIMARY KEY,
        ProyectoId    BIGINT NOT NULL
            CONSTRAINT FK_ProyectoEnlaces_Proyecto REFERENCES documentos.Proyectos (Id) ON DELETE CASCADE,
        Token         VARCHAR(64) NOT NULL
            CONSTRAINT UQ_ProyectoEnlaces_Token UNIQUE,
        CodigoHash    VARCHAR(200) NULL,
        CodigoCifrado VARCHAR(1000) NULL,
        ExpiraEn      DATETIME2(0) NULL,
        MaxUsos       INT NULL,
        Usos          INT NOT NULL CONSTRAINT DF_ProyectoEnlaces_Usos DEFAULT 0,
        RevocadoEn    DATETIME2(0) NULL,
        CreadoPorId   INT NOT NULL
            CONSTRAINT FK_ProyectoEnlaces_CreadoPor REFERENCES autentificacion.Usuarios (Id),
        CreadoEn      DATETIME2(0) NOT NULL CONSTRAINT DF_ProyectoEnlaces_CreadoEn DEFAULT SYSUTCDATETIME()
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProyectoEnlaces_Proyecto' AND object_id = OBJECT_ID('documentos.ProyectoEnlaces'))
    CREATE INDEX IX_ProyectoEnlaces_Proyecto ON documentos.ProyectoEnlaces (ProyectoId);
GO

MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'proyectos.crear'),
    (N'proyectos.editar'),
    (N'proyectos.eliminar'),
    (N'proyectos.compartir'),
    (N'proyectos.ver-todos')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- Quien ya crea/administra blogs y documentos también crea/administra proyectos (mismo criterio
-- que blog_pdf_download_permission.sql: heredar de los roles que ya tienen el permiso equivalente).
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos base ON base.Id = rp.PermisoId
INNER JOIN autentificacion.Permisos nuevo ON nuevo.Nombre = N'proyectos.' + SUBSTRING(base.Nombre, LEN('blogs.') + 1, 50)
WHERE base.Nombre IN (N'blogs.crear', N'blogs.editar', N'blogs.eliminar', N'blogs.compartir', N'blogs.ver-todos')
  AND NOT EXISTS (
      SELECT 1 FROM autentificacion.Roles_Permisos existente
      WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO
