-- Idempotent seed for the existing autentificacion.Permisos table.
MERGE autentificacion.Permisos WITH (HOLDLOCK) AS target
USING (VALUES
    (N'blogs.crear'),
    (N'blogs.editar'),
    (N'blogs.eliminar'),
    (N'blogs.publicar'),
    (N'blogs.compartir'),
    (N'blogs.ver-todos'),
    (N'documentos.aprobar'),
    (N'documentos.grupos.editar'),
    (N'documentos.versiones.editar'),
    (N'documentos.versiones.eliminar'),
    (N'areas.editar'),
    (N'usuarios.editar'),
    (N'roles.editar'),
    (N'usuarios.roles.editar'),
    (N'usuario.ver-detalle-visita'),
    (N'blog-ver-circulares'),
    (N'blog-ver-procedimientos'),
    (N'blog-ver-manuales'),
    (N'blog-ver-politicas'),
    (N'blog-ver-codigos'),
    (N'blog-ver-reglamentos'),
    (N'blog-ver-lineamientos'),
    (N'blog-ver-guias'),
    (N'blog-ver-planes'),
    (N'blog-ver-programas')
) AS source (Nombre)
ON target.Nombre = source.Nombre
WHEN NOT MATCHED BY TARGET THEN
    INSERT (Nombre) VALUES (source.Nombre);
