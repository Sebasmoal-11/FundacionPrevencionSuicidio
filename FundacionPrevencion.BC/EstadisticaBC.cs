using FundacionPrevencion.DA;

namespace FundacionPrevencion.BC
{
    public sealed record EstadisticaElemento(string Nombre, int Total);

    public sealed class EstadisticaResumen
    {
        public int TotalUsuarios { get; init; }
        public int TotalCasos { get; init; }
        public int TotalAlertas { get; init; }
        public int TotalSolicitudes { get; init; }
        public IReadOnlyList<EstadisticaElemento> CasosPorEstado { get; init; } = [];
        public IReadOnlyList<EstadisticaElemento> SolicitudesPorEstado { get; init; } = [];
        public IReadOnlyList<EstadisticaElemento> AlertasPorRiesgo { get; init; } = [];
    }

    public class EstadisticaBC
    {
        private readonly EstadisticaDA _estadisticaDA;

        public EstadisticaBC(EstadisticaDA estadisticaDA)
        {
            _estadisticaDA = estadisticaDA;
        }

        public async Task<EstadisticaResumen> ObtenerResumen()
        {
            var usuarios = await _estadisticaDA.ContarUsuarios();
            var casos = await _estadisticaDA.ContarCasos();
            var alertas = await _estadisticaDA.ContarAlertas();
            var solicitudes = await _estadisticaDA.ContarSolicitudes();
            var casosEstado = await _estadisticaDA.ContarCasosPorEstado();
            var solicitudesEstado = await _estadisticaDA.ContarSolicitudesPorEstado();
            var alertasRiesgo = await _estadisticaDA.ContarAlertasPorNivelRiesgo();

            return new EstadisticaResumen
            {
                TotalUsuarios = usuarios,
                TotalCasos = casos,
                TotalAlertas = alertas,
                TotalSolicitudes = solicitudes,
                CasosPorEstado = Mapear(casosEstado),
                SolicitudesPorEstado = Mapear(solicitudesEstado),
                AlertasPorRiesgo = Mapear(alertasRiesgo)
            };
        }

        private static IReadOnlyList<EstadisticaElemento> Mapear(
            IReadOnlyDictionary<string, int> valores)
        {
            return valores
                .Select(x => new EstadisticaElemento(x.Key, x.Value))
                .OrderByDescending(x => x.Total)
                .ThenBy(x => x.Nombre)
                .ToList();
        }
    }
}
