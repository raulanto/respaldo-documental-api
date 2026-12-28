-- Permiso para imprimir el PDF adjunto de un blog o documento (controla el botón de
-- impresión del visor). El autor siempre puede imprimir su propio contenido sin este
-- permiso. Idempotente.

MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blogs.pdf.imprimir')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
GO

-- Quien ya ve todo el contenido también puede imprimir sus PDFs.
INSERT INTO autentificacion.Roles_Permisos (RolId, PermisoId)
SELECT rp.RolId, nuevo.Id
FROM autentificacion.Roles_Permisos rp
INNER JOIN autentificacion.Permisos base ON base.Id = rp.PermisoId AND base.Nombre = N'blogs.ver-todos'
INNER JOIN autentificacion.Permisos nuevo ON nuevo.Nombre = N'blogs.pdf.imprimir'
WHERE NOT EXISTS (
    SELECT 1 FROM autentificacion.Roles_Permisos existente
    WHERE existente.RolId = rp.RolId AND existente.PermisoId = nuevo.Id);
GO
