CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- Edita usuario, correo y contraseña antes de ejecutar por primera vez.
DO $seed_admin$
DECLARE
    admin_username text := 'admin';
    admin_email text := 'admin@example.invalid';
    admin_password text := 'CAMBIAR_ANTES_DE_EJECUTAR';
    admin_user_id integer;
    admin_role_id integer;
BEGIN
    INSERT INTO autentificacion."Roles" ("Nombre", "Descripcion", "Activo")
    VALUES ('ADMIN', 'Administrador del sistema', TRUE)
    ON CONFLICT ("Nombre") DO UPDATE SET "Activo" = TRUE
    RETURNING "Id" INTO admin_role_id;

    SELECT "Id"
    INTO admin_user_id
    FROM autentificacion."Usuarios"
    WHERE "NombreUsuario" = admin_username;

    IF admin_user_id IS NULL THEN
        IF admin_password = 'CAMBIAR_ANTES_DE_EJECUTAR' THEN
            RAISE EXCEPTION 'Edita admin_password al inicio de 004_admin_seed.sql antes de ejecutarlo';
        END IF;

        INSERT INTO autentificacion."Usuarios"
            ("NombreUsuario", "Correo", "PasswordHash", "Activo")
        VALUES (
            admin_username,
            admin_email,
            crypt(admin_password, gen_salt('bf', 12)),
            TRUE
        )
        RETURNING "Id" INTO admin_user_id;
    END IF;

    INSERT INTO autentificacion."Usuarios_Roles" ("UsuarioId", "RolId")
    VALUES (admin_user_id, admin_role_id)
    ON CONFLICT ("UsuarioId", "RolId") DO NOTHING;

    INSERT INTO autentificacion."Roles_Permisos" ("RolId", "PermisoId")
    SELECT admin_role_id, permiso."Id"
    FROM autentificacion."Permisos" permiso
    WHERE TRUE
    ON CONFLICT ("RolId", "PermisoId") DO NOTHING;
END;
$seed_admin$;
