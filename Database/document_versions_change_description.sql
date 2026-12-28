-- Control de cambios: descripción editable de la modificación de cada versión.
-- Si queda NULL, el control de cambios muestra los apartados afectados.
-- Idempotente.

IF COL_LENGTH('documentos.BlogVersiones', 'DescripcionCambio') IS NULL
    ALTER TABLE documentos.BlogVersiones ADD DescripcionCambio NVARCHAR(1000) NULL;
GO
