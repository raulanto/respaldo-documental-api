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
