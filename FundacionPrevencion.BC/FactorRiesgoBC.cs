using FundacionPrevencion.DA;
using Proyecto.Models;

namespace FundacionPrevencion.BC
{
    public sealed record FactorRiesgoInfo(string Nombre, string Descripcion);

    public sealed class FactorRiesgoCasoInfo
    {
        public int IdCaso { get; init; }
        public string Codigo { get; init; } = "";
        public string Usuario { get; init; } = "";
        public string Estado { get; init; } = "";
        public IReadOnlyList<FactorRiesgoInfo> Factores { get; init; } = [];
    }

    public class FactorRiesgoBC
    {
        private readonly FactorRiesgoDA _factorDA;

        public FactorRiesgoBC(FactorRiesgoDA factorDA)
        {
            _factorDA = factorDA;
        }

        public async Task<IReadOnlyList<FactorRiesgoCasoInfo>> ObtenerCasos(int cedulaEmpleado)
        {
            var casos = await _factorDA.ListarCasosAsignados(cedulaEmpleado);

            return casos.Select(c => new FactorRiesgoCasoInfo
            {
                IdCaso = c.IdCaso,
                Codigo = $"CAS-{c.IdCaso}",
                Usuario = Nombre(c.CedulaUsuarioNavigation.CedulaNavigation),
                Estado = c.IdEstadoCasoNavigation.Nombre,
                Factores = c.IdFactorRiesgos
                    .Select(f => new FactorRiesgoInfo(f.Nombre, f.Descripcion))
                    .OrderBy(f => f.Nombre)
                    .ToList()
            }).ToList();
        }

        private static string Nombre(Persona persona)
        {
            return $"{persona.Nombre} {persona.PrimerApellido} {persona.SegundoApellido}".Trim();
        }
    }
}
