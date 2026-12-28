-- Código de acceso visible de los enlaces compartidos.
-- Guarda el código cifrado (ASP.NET Data Protection) junto al hash BCrypt, para que el autor
-- pueda volver a consultarlo en el panel. La validación sigue usando CodigoHash.
-- Idempotente.

IF COL_LENGTH('documentos.BlogEnlaces', 'CodigoCifrado') IS NULL
BEGIN
    ALTER TABLE documentos.BlogEnlaces ADD CodigoCifrado VARCHAR(1000) NULL;
END
GO
