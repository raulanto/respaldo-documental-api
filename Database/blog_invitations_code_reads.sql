-- Código de acceso y máximo de lecturas en las invitaciones.
-- CodigoHash (BCrypt) valida el código; CodigoCifrado (Data Protection) permite mostrarlo en el panel.
-- MaxUsos NULL = lecturas ilimitadas; Usos cuenta las lecturas hechas con el token.
-- Idempotente.

IF COL_LENGTH('documentos.BlogInvitaciones', 'CodigoHash') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD CodigoHash VARCHAR(200) NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'CodigoCifrado') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD CodigoCifrado VARCHAR(1000) NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'MaxUsos') IS NULL
    ALTER TABLE documentos.BlogInvitaciones ADD MaxUsos INT NULL;
GO

IF COL_LENGTH('documentos.BlogInvitaciones', 'Usos') IS NULL
    ALTER TABLE documentos.BlogInvitaciones
        ADD Usos INT NOT NULL CONSTRAINT DF_Inv_Usos DEFAULT 0;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Inv_MaxUsos' AND parent_object_id = OBJECT_ID('documentos.BlogInvitaciones'))
    ALTER TABLE documentos.BlogInvitaciones
        ADD CONSTRAINT CK_Inv_MaxUsos CHECK (MaxUsos IS NULL OR MaxUsos > 0);
GO
