using FundacionPrevencion.DA;

namespace FundacionPrevencion.BC
{
    public sealed class SeguimientoCasoInfo
    {
        public int IdCaso { get; init; }
        public string Codigo { get; init; } = "";
        public string Usuario { get; init; } = "";
        public string Estado { get; init; } = "";
        public IReadOnlyList<SeguimientoInfo> Historial { get; init; } = [];
    }

    public sealed record SeguimientoInfo(int Id, DateTime Fecha, string Observaciones);

    public class SeguimientoBC
    {
        private readonly SeguimientoDA _seguimientoDA;

        public SeguimientoBC(SeguimientoDA seguimientoDA)
        {
            _seguimientoDA = seguimientoDA;
        }

        public async Task<IReadOnlyList<SeguimientoCasoInfo>> ObtenerCasos(int cedulaEmpleado)
        {
            var casos = await _seguimientoDA.ListarCasosAsignados(cedulaEmpleado);
            return casos.Select(c => new SeguimientoCasoInfo
            {
                IdCaso = c.IdCaso,
                Codigo = $"CAS-{c.IdCaso}",
                Usuario = $"{c.CedulaUsuarioNavigation.CedulaNavigation.Nombre} "
                    + $"{c.CedulaUsuarioNavigation.CedulaNavigation.PrimerApellido} "
                    + $"{c.CedulaUsuarioNavigation.CedulaNavigation.SegundoApellido}".Trim(),
                Estado = c.IdEstadoCasoNavigation.Nombre,
                Historial = c.Seguimientos
                    .OrderByDescending(s => s.FechaSeguimiento)
                    .ThenByDescending(s => s.IdSeguimiento)
                    .Select(s => new SeguimientoInfo(s.IdSeguimiento, s.FechaSeguimiento, s.Observaciones))
                    .ToList()
            }).ToList();
        }

        public async Task<string?> Registrar(int idCaso, int cedulaEmpleado, string observaciones)
        {
            observaciones = (observaciones ?? "").Trim();
            if (observaciones.Length < 5)
                return "Escriba una observación de al menos 5 caracteres.";
            if (observaciones.Length > 8000)
                return "La observación no puede superar los 8000 caracteres.";
            if (!await _seguimientoDA.TieneAccesoCaso(idCaso, cedulaEmpleado))
                return "El caso no existe o no tiene acceso.";

            await _seguimientoDA.Crear(idCaso, cedulaEmpleado, observaciones);
            return null;
        }
    }
}
