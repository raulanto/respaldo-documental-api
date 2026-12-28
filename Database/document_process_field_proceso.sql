-- Campo "Proceso" de la clasificación documental (entre Macroproceso y Subproceso).
-- Idempotente.

IF COL_LENGTH('documentos.Blogs', 'Proceso') IS NULL
    ALTER TABLE documentos.Blogs ADD Proceso NVARCHAR(150) NULL;
GO
