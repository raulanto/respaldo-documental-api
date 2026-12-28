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
