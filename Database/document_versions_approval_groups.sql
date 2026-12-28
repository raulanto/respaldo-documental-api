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
