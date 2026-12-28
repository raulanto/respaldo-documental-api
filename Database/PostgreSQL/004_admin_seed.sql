CREATE EXTENSION IF NOT EXISTS pgcrypto;

DO $$
BEGIN
    IF NULLIF(current_setting('app.admin_username', true), '') IS NULL THEN
        RAISE EXCEPTION 'Falta configurar ADMIN_USERNAME para el seed del administrador';
    END IF;

    IF NULLIF(current_setting('app.admin_email', true), '') IS NULL THEN
        RAISE EXCEPTION 'Falta configurar ADMIN_EMAIL para el seed del administrador';
    END IF;

    IF NULLIF(current_setting('app.admin_password', true), '') IS NULL
       OR current_setting('app.admin_password', true) LIKE 'REPLACE_%' THEN
        RAISE EXCEPTION 'Configura ADMIN_PASSWORD en .env antes de inicializar PostgreSQL';
    END IF;
END;
$$;

BEGIN;

INSERT INTO autentificacion."Roles" ("Nombre", "Descripcion", "Activo")
VALUES ('ADMIN', 'Administrador del sistema', TRUE)
ON CONFLICT ("Nombre") DO UPDATE SET "Activo" = TRUE;

INSERT INTO autentificacion."Usuarios"
    ("NombreUsuario", "Correo", "PasswordHash", "Activo")
SELECT
    current_setting('app.admin_username'),
    current_setting('app.admin_email'),
    crypt(current_setting('app.admin_password'), gen_salt('bf', 12)),
    TRUE
ON CONFLICT ("NombreUsuario") DO NOTHING;

INSERT INTO autentificacion."Usuarios_Roles" ("UsuarioId", "RolId")
SELECT usuario."Id", rol."Id"
FROM autentificacion."Usuarios" usuario
JOIN autentificacion."Roles" rol ON rol."Nombre" = 'ADMIN'
WHERE usuario."NombreUsuario" = current_setting('app.admin_username')
ON CONFLICT ("UsuarioId", "RolId") DO NOTHING;

INSERT INTO autentificacion."Roles_Permisos" ("RolId", "PermisoId")
SELECT rol."Id", permiso."Id"
FROM autentificacion."Roles" rol
CROSS JOIN autentificacion."Permisos" permiso
WHERE rol."Nombre" = 'ADMIN'
ON CONFLICT ("RolId", "PermisoId") DO NOTHING;

COMMIT;
