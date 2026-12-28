-- Permiso para descargar (GET /api/blogs/{id}/pdf) el PDF adjunto de un blog o documento.
-- El autor siempre puede descargar su propio contenido sin este permiso. Idempotente.

MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blogs.pdf.descargar')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- Quien ya ve todo el contenido también puede descargar sus PDFs.
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos base ON base.Id = rp.PermisoId AND base.Nombre = N'blogs.ver-todos'
INNER JOIN autentificacion.Permisos nuevo ON nuevo.Nombre = N'blogs.pdf.descargar'
WHERE NOT EXISTS (
    SELECT 1 FROM autentificacion.Roles_Permisos existente
    WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO
