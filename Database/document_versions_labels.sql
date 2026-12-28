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
