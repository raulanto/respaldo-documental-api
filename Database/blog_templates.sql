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
