namespace Proyecto.ViewModels
{
    public sealed record FactorRiesgoViewModel(string Nombre, string Descripcion);

    public sealed class FactorRiesgoCasoViewModel
    {
        public int IdCaso { get; init; }
        public string Codigo { get; init; } = "";
        public string Usuario { get; init; } = "";
        public string Estado { get; init; } = "";
        public IReadOnlyList<FactorRiesgoViewModel> Factores { get; init; } = [];
    }

    public sealed class FactoresRiesgoViewModel
    {
        public IReadOnlyList<FactorRiesgoCasoViewModel> Casos { get; init; } = [];
    }

    public sealed record SeguimientoViewModel(int Id, DateTime Fecha, string Observaciones);

    public sealed class SeguimientoCasoViewModel
    {
        public int IdCaso { get; init; }
        public string Codigo { get; init; } = "";
        public string Usuario { get; init; } = "";
        public string Estado { get; init; } = "";
        public IReadOnlyList<SeguimientoViewModel> Historial { get; init; } = [];
    }

    public sealed class SeguimientosViewModel
    {
        public IReadOnlyList<SeguimientoCasoViewModel> Casos { get; init; } = [];
    }
}
