IF OBJECT_ID('autentificacion.Areas', 'U') IS NULL
BEGIN
    CREATE TABLE autentificacion.Areas (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Areas PRIMARY KEY,
        Nombre NVARCHAR(100) NOT NULL,
        Descripcion NVARCHAR(250) NULL,
        Activo BIT NOT NULL CONSTRAINT DF_Areas_Activo DEFAULT (1)
    );
END;
GO

IF OBJECT_ID('autentificacion.Cargos', 'U') IS NULL
BEGIN
    CREATE TABLE autentificacion.Cargos (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Cargos PRIMARY KEY,
        AreaId INT NOT NULL,
        Nombre NVARCHAR(100) NOT NULL,
        Descripcion NVARCHAR(250) NULL,
        Activo BIT NOT NULL CONSTRAINT DF_Cargos_Activo DEFAULT (1),
        CONSTRAINT FK_Cargos_Area FOREIGN KEY (AreaId)
            REFERENCES autentificacion.Areas(Id)
    );
END;
GO

IF COL_LENGTH('autentificacion.Usuarios', 'AreaId') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD AreaId INT NULL;
GO

IF COL_LENGTH('autentificacion.Usuarios', 'CargoId') IS NULL
    ALTER TABLE autentificacion.Usuarios ADD CargoId INT NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'AreaDestinoId') IS NULL
    ALTER TABLE documentos.Blogs ADD AreaDestinoId INT NULL;
GO

IF COL_LENGTH('documentos.Blogs', 'CargoDestinoId') IS NULL
    ALTER TABLE documentos.Blogs ADD CargoDestinoId INT NULL;
GO

;WITH NombresArea AS (
    SELECT NULLIF(LTRIM(RTRIM(Area)), '') AS Nombre
    FROM autentificacion.Usuarios
    UNION
    SELECT NULLIF(LTRIM(RTRIM(AreaDestino)), '')
    FROM documentos.Blogs
)
INSERT INTO autentificacion.Areas (Nombre)
SELECT CONVERT(NVARCHAR(100), n.Nombre)
FROM NombresArea n
WHERE n.Nombre IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM autentificacion.Areas a WHERE a.Nombre = n.Nombre
  );
GO

IF (
    EXISTS (
        SELECT 1 FROM autentificacion.Usuarios
        WHERE NULLIF(LTRIM(RTRIM(Cargo)), '') IS NOT NULL
          AND NULLIF(LTRIM(RTRIM(Area)), '') IS NULL
    ) OR EXISTS (
        SELECT 1 FROM documentos.Blogs
        WHERE NULLIF(LTRIM(RTRIM(CargoDestino)), '') IS NOT NULL
          AND NULLIF(LTRIM(RTRIM(AreaDestino)), '') IS NULL
    )
)
AND NOT EXISTS (
    SELECT 1 FROM autentificacion.Areas WHERE Nombre = N'SIN AREA'
)
    INSERT INTO autentificacion.Areas (Nombre) VALUES (N'SIN AREA');
GO

;WITH Destinos AS (
    SELECT
        COALESCE(NULLIF(LTRIM(RTRIM(Area)), ''), N'SIN AREA') AS AreaNombre,
        NULLIF(LTRIM(RTRIM(Cargo)), '') AS CargoNombre
    FROM autentificacion.Usuarios
    UNION
    SELECT
        COALESCE(NULLIF(LTRIM(RTRIM(AreaDestino)), ''), N'SIN AREA'),
        NULLIF(LTRIM(RTRIM(CargoDestino)), '')
    FROM documentos.Blogs
)
INSERT INTO autentificacion.Cargos (AreaId, Nombre)
SELECT a.Id, CONVERT(NVARCHAR(100), d.CargoNombre)
FROM Destinos d
INNER JOIN autentificacion.Areas a ON a.Nombre = d.AreaNombre
WHERE d.CargoNombre IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM autentificacion.Cargos c
      WHERE c.AreaId = a.Id AND c.Nombre = d.CargoNombre
  );
GO

UPDATE u
SET AreaId = COALESCE(u.AreaId, a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(u.Area)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(u.Cargo)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END),
    CargoId = COALESCE(u.CargoId, c.Id)
FROM autentificacion.Usuarios u
LEFT JOIN autentificacion.Areas a ON a.Nombre = NULLIF(LTRIM(RTRIM(u.Area)), '')
LEFT JOIN autentificacion.Areas fallbackArea ON fallbackArea.Nombre = N'SIN AREA'
LEFT JOIN autentificacion.Cargos c
    ON c.AreaId = COALESCE(a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(u.Area)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(u.Cargo)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END)
   AND c.Nombre = NULLIF(LTRIM(RTRIM(u.Cargo)), '')
WHERE u.AreaId IS NULL OR u.CargoId IS NULL;
GO

UPDATE b
SET AreaDestinoId = COALESCE(b.AreaDestinoId, a.Id),
    CargoDestinoId = COALESCE(b.CargoDestinoId, c.Id)
FROM documentos.Blogs b
LEFT JOIN autentificacion.Areas a ON a.Nombre = NULLIF(LTRIM(RTRIM(b.AreaDestino)), '')
LEFT JOIN autentificacion.Areas fallbackArea ON fallbackArea.Nombre = N'SIN AREA'
LEFT JOIN autentificacion.Cargos c
    ON c.AreaId = COALESCE(a.Id, CASE
        WHEN NULLIF(LTRIM(RTRIM(b.AreaDestino)), '') IS NULL
         AND NULLIF(LTRIM(RTRIM(b.CargoDestino)), '') IS NOT NULL THEN fallbackArea.Id
        ELSE NULL
    END)
   AND c.Nombre = NULLIF(LTRIM(RTRIM(b.CargoDestino)), '')
WHERE b.AreaDestinoId IS NULL OR b.CargoDestinoId IS NULL;
GO

IF EXISTS (
    SELECT 1 FROM autentificacion.Usuarios
    WHERE (NULLIF(LTRIM(RTRIM(Area)), '') IS NOT NULL AND AreaId IS NULL)
       OR (NULLIF(LTRIM(RTRIM(Cargo)), '') IS NOT NULL AND CargoId IS NULL)
)
    THROW 51001, 'No se pudieron migrar todas las áreas/cargos de usuarios.', 1;
GO

IF EXISTS (
    SELECT 1 FROM documentos.Blogs
    WHERE (NULLIF(LTRIM(RTRIM(AreaDestino)), '') IS NOT NULL AND AreaDestinoId IS NULL)
       OR (NULLIF(LTRIM(RTRIM(CargoDestino)), '') IS NOT NULL AND CargoDestinoId IS NULL)
)
    THROW 51002, 'No se pudieron migrar todas las áreas/cargos destino de documentos.', 1;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Areas_Nombre' AND object_id = OBJECT_ID('autentificacion.Areas')
)
    CREATE UNIQUE INDEX UQ_Areas_Nombre ON autentificacion.Areas(Nombre);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Cargos_Area_Nombre' AND object_id = OBJECT_ID('autentificacion.Cargos')
)
    CREATE UNIQUE INDEX UQ_Cargos_Area_Nombre ON autentificacion.Cargos(AreaId, Nombre);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Cargos_Area')
    ALTER TABLE autentificacion.Cargos ADD CONSTRAINT FK_Cargos_Area
        FOREIGN KEY (AreaId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Area')
    ALTER TABLE autentificacion.Usuarios ADD CONSTRAINT FK_Usuarios_Area
        FOREIGN KEY (AreaId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Usuarios_Cargo')
    ALTER TABLE autentificacion.Usuarios ADD CONSTRAINT FK_Usuarios_Cargo
        FOREIGN KEY (CargoId) REFERENCES autentificacion.Cargos(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_AreaDestino')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_AreaDestino
        FOREIGN KEY (AreaDestinoId) REFERENCES autentificacion.Areas(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Blogs_CargoDestino')
    ALTER TABLE documentos.Blogs ADD CONSTRAINT FK_Blogs_CargoDestino
        FOREIGN KEY (CargoDestinoId) REFERENCES autentificacion.Cargos(Id);
GO
