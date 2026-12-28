IF OBJECT_ID('documentos.BlogAreasDestino', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogAreasDestino (
        BlogId BIGINT NOT NULL,
        AreaId INT NOT NULL,
        CONSTRAINT PK_BlogAreasDestino PRIMARY KEY (BlogId, AreaId),
        CONSTRAINT FK_BlogAreasDestino_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogAreasDestino_Area FOREIGN KEY (AreaId)
            REFERENCES autentificacion.Areas(Id)
    );
    CREATE INDEX IX_BlogAreasDestino_Area
        ON documentos.BlogAreasDestino(AreaId);
END;
GO

IF OBJECT_ID('documentos.BlogCargosDestino', 'U') IS NULL
BEGIN
    CREATE TABLE documentos.BlogCargosDestino (
        BlogId BIGINT NOT NULL,
        CargoId INT NOT NULL,
        CONSTRAINT PK_BlogCargosDestino PRIMARY KEY (BlogId, CargoId),
        CONSTRAINT FK_BlogCargosDestino_Blog FOREIGN KEY (BlogId)
            REFERENCES documentos.Blogs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_BlogCargosDestino_Cargo FOREIGN KEY (CargoId)
            REFERENCES autentificacion.Cargos(Id)
    );
    CREATE INDEX IX_BlogCargosDestino_Cargo
        ON documentos.BlogCargosDestino(CargoId);
END;
GO

IF COL_LENGTH('documentos.Blogs', 'AreaDestinoId') IS NOT NULL
    INSERT INTO documentos.BlogAreasDestino (BlogId, AreaId)
    SELECT b.Id, b.AreaDestinoId
    FROM documentos.Blogs b
    WHERE b.AreaDestinoId IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogAreasDestino t
          WHERE t.BlogId = b.Id AND t.AreaId = b.AreaDestinoId
      );
GO

IF COL_LENGTH('documentos.Blogs', 'CargoDestinoId') IS NOT NULL
    INSERT INTO documentos.BlogCargosDestino (BlogId, CargoId)
    SELECT b.Id, b.CargoDestinoId
    FROM documentos.Blogs b
    WHERE b.CargoDestinoId IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM documentos.BlogCargosDestino t
          WHERE t.BlogId = b.Id AND t.CargoId = b.CargoDestinoId
      );
GO
