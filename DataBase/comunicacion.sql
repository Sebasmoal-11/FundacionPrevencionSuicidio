USE [fundacion_prevencion];
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'dbo.mensajeusuarioprofesional')
             AND name = N'fecha_envio' AND scale < 7)
    ALTER TABLE dbo.mensajeusuarioprofesional ALTER COLUMN fecha_envio DATETIME2(7) NOT NULL;

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'dbo.mensajeempleadoprofesional')
             AND name = N'fecha_envio' AND scale < 7)
    ALTER TABLE dbo.mensajeempleadoprofesional ALTER COLUMN fecha_envio DATETIME2(7) NOT NULL;

COMMIT;
GO
