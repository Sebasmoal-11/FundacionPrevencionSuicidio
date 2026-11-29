USE [fundacion_prevencion];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.estadosolicitud)
BEGIN
    INSERT dbo.estadosolicitud (id_estado_solicitud, nombre, descripcion)
    VALUES
        (1, N'Pendiente',   N'Solicitud recibida y pendiente de revisión.'),
        (2, N'En atención', N'Solicitud en proceso de acompañamiento.'),
        (3, N'Atendida',    N'Solicitud atendida y finalizada.');
END;

COMMIT;
GO