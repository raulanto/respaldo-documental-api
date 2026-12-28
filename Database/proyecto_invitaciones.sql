-- Invitaciones por correo (o a un usuario del sistema) a un proyecto. Mismo diseño que
-- documentos.BlogInvitaciones (con CodigoHash/CodigoCifrado/MaxUsos/Usos ya incluidos, sin ALTER posterior).
-- Idempotente.

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProyectoInvitaciones' AND schema_id = SCHEMA_ID('documentos'))
    CREATE TABLE documentos.ProyectoInvitaciones
    (
        Id            BIGINT IDENTITY
            CONSTRAINT PK_ProyectoInvitaciones PRIMARY KEY,
        ProyectoId    BIGINT NOT NULL
            CONSTRAINT FK_ProyectoInvitaciones_Proyecto REFERENCES documentos.Proyectos (Id) ON DELETE CASCADE,
        UsuarioId     INT NULL
            CONSTRAINT FK_ProyectoInvitaciones_Usuario REFERENCES autentificacion.Usuarios (Id),
        Email         NVARCHAR(256) NULL,
        Token         VARCHAR(64) NOT NULL
            CONSTRAINT UQ_ProyectoInvitaciones_Token UNIQUE,
        Estado        VARCHAR(20) NOT NULL CONSTRAINT DF_ProyectoInvitaciones_Estado DEFAULT 'PENDIENTE'
            CONSTRAINT CK_ProyectoInvitaciones_Estado CHECK (Estado IN ('PENDIENTE', 'ACEPTADA', 'REVOCADA', 'EXPIRADA')),
        ExpiraEn      DATETIME2(0) NULL,
        CodigoHash    VARCHAR(200) NULL,
        CodigoCifrado VARCHAR(1000) NULL,
        MaxUsos       INT NULL
            CONSTRAINT CK_ProyectoInvitaciones_MaxUsos CHECK (MaxUsos IS NULL OR MaxUsos > 0),
        Usos          INT NOT NULL CONSTRAINT DF_ProyectoInvitaciones_Usos DEFAULT 0,
        InvitadoPorId INT NOT NULL
            CONSTRAINT FK_ProyectoInvitaciones_InvitadoPor REFERENCES autentificacion.Usuarios (Id),
        CreadoEn      DATETIME2(0) NOT NULL CONSTRAINT DF_ProyectoInvitaciones_CreadoEn DEFAULT SYSUTCDATETIME(),
        AceptadaEn    DATETIME2(0) NULL,
        CONSTRAINT CK_ProyectoInvitaciones_Destino CHECK (UsuarioId IS NOT NULL OR Email IS NOT NULL)
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProyectoInvitaciones_Usuario' AND object_id = OBJECT_ID('documentos.ProyectoInvitaciones'))
    CREATE INDEX IX_ProyectoInvitaciones_Usuario ON documentos.ProyectoInvitaciones (UsuarioId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_ProyectoInvitaciones_Proyecto_Usuario' AND object_id = OBJECT_ID('documentos.ProyectoInvitaciones'))
    CREATE UNIQUE INDEX UX_ProyectoInvitaciones_Proyecto_Usuario ON documentos.ProyectoInvitaciones (ProyectoId, UsuarioId)
        WHERE UsuarioId IS NOT NULL AND Estado IN ('PENDIENTE', 'ACEPTADA');
GO
