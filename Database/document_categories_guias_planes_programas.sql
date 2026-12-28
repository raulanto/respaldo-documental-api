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
