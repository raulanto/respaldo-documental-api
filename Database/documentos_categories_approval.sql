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
