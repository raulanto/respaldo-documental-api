-- Foto de perfil del usuario: ruta en disco del archivo subido (null si no tiene).
-- La URL pública se arma como /uploads/avatars/<archivo>. Idempotente.

IF COL_LENGTH('autentificacion.Usuarios', 'FotoPerfilRuta') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD FotoPerfilRuta NVARCHAR(500) NULL;
GO
