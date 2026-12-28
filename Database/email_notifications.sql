-- ==============================================================
-- email_notifications.sql
-- Bandeja de salida de correos (patrón outbox) para que ninguna notificación se pierda
-- aunque la API se reinicie o el servidor SMTP falle.
--
--  * NotificacionesCorreo: evento del flujo documental (publicado, en revisión, validado).
--    Se inserta en la MISMA transacción que el cambio del documento.
--  * CorreosSalida: un correo por destinatario, generado al procesar el evento o al crear
--    una invitación. Se reintenta con espera creciente hasta EmailSettings:MaxIntentos.
-- Idempotente.
-- ==============================================================

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'NotificacionesCorreo')
BEGIN
    CREATE TABLE documentos.NotificacionesCorreo (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Tipo VARCHAR(20) NOT NULL,
        BlogId BIGINT NOT NULL,
        VersionId BIGINT NULL,
        Estado VARCHAR(20) NOT NULL CONSTRAINT DF_NotificacionesCorreo_Estado DEFAULT 'PENDIENTE',
        Intentos INT NOT NULL CONSTRAINT DF_NotificacionesCorreo_Intentos DEFAULT 0,
        UltimoError NVARCHAR(1000) NULL,
        CreadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_NotificacionesCorreo_CreadoEn DEFAULT SYSUTCDATETIME(),
        ProcesadoEn DATETIME2(0) NULL,
        CONSTRAINT CK_NotificacionesCorreo_Tipo CHECK (Tipo IN ('PUBLICADO', 'EN_REVISION', 'VALIDADO')),
        CONSTRAINT CK_NotificacionesCorreo_Estado CHECK (Estado IN ('PENDIENTE', 'PROCESADA', 'ERROR')),
        CONSTRAINT FK_NotificacionesCorreo_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        -- Sin cascada: BlogVersiones ya cuelga de Blogs en cascada (evita rutas múltiples).
        CONSTRAINT FK_NotificacionesCorreo_Version FOREIGN KEY (VersionId)
            REFERENCES documentos.BlogVersiones(Id)
    );
    CREATE INDEX IX_NotificacionesCorreo_Estado ON documentos.NotificacionesCorreo(Estado, Id);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE schema_id = SCHEMA_ID('documentos') AND name = 'CorreosSalida')
BEGIN
    CREATE TABLE documentos.CorreosSalida (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        NotificacionId BIGINT NULL,
        Destinatario NVARCHAR(256) NOT NULL,
        NombreDestinatario NVARCHAR(150) NULL,
        Asunto NVARCHAR(300) NOT NULL,
        CuerpoHtml NVARCHAR(MAX) NOT NULL,
        Estado VARCHAR(20) NOT NULL CONSTRAINT DF_CorreosSalida_Estado DEFAULT 'PENDIENTE',
        Intentos INT NOT NULL CONSTRAINT DF_CorreosSalida_Intentos DEFAULT 0,
        ProximoIntentoEn DATETIME2(0) NULL,
        UltimoError NVARCHAR(1000) NULL,
        CreadoEn DATETIME2(0) NOT NULL CONSTRAINT DF_CorreosSalida_CreadoEn DEFAULT SYSUTCDATETIME(),
        EnviadoEn DATETIME2(0) NULL,
        CONSTRAINT CK_CorreosSalida_Estado CHECK (Estado IN ('PENDIENTE', 'ENVIADO', 'ERROR')),
        CONSTRAINT FK_CorreosSalida_Notificacion FOREIGN KEY (NotificacionId)
            REFERENCES documentos.NotificacionesCorreo(Id) ON DELETE SET NULL
    );
    CREATE INDEX IX_CorreosSalida_Pendientes ON documentos.CorreosSalida(Estado, ProximoIntentoEn, Id);
    -- Un mismo evento no genera dos correos para la misma dirección.
    CREATE UNIQUE INDEX UX_CorreosSalida_Notificacion_Destinatario
        ON documentos.CorreosSalida(NotificacionId, Destinatario)
        WHERE NotificacionId IS NOT NULL;
END
GO
