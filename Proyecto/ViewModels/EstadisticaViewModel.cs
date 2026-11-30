namespace Proyecto.ViewModels
{
    public sealed record EstadisticaElementoViewModel(string Nombre, int Total);

    public sealed class EstadisticaViewModel
    {
        public int TotalUsuarios { get; init; }
        public int TotalCasos { get; init; }
        public int TotalAlertas { get; init; }
        public int TotalSolicitudes { get; init; }
        public IReadOnlyList<EstadisticaElementoViewModel> CasosPorEstado { get; init; } = [];
        public IReadOnlyList<EstadisticaElementoViewModel> SolicitudesPorEstado { get; init; } = [];
        public IReadOnlyList<EstadisticaElementoViewModel> AlertasPorRiesgo { get; init; } = [];
    }
}
