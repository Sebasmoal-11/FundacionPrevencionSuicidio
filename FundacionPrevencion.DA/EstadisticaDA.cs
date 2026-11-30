using Microsoft.EntityFrameworkCore;
using Proyecto.Models;

namespace FundacionPrevencion.DA
{
    public class EstadisticaDA
    {
        private readonly ApplicationDbContext _context;

        public EstadisticaDA(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<int> ContarUsuarios()
        {
            return await _context.Usuarios.AsNoTracking().CountAsync();
        }

        public async Task<int> ContarCasos()
        {
            return await _context.Casos.AsNoTracking().CountAsync();
        }

        public async Task<int> ContarAlertas()
        {
            return await _context.Alerta.AsNoTracking().CountAsync();
        }

        public async Task<int> ContarSolicitudes()
        {
            return await _context.Solicitudacompanamientos.AsNoTracking().CountAsync();
        }

        public async Task<Dictionary<string, int>> ContarCasosPorEstado()
        {
            return await _context.Casos
                .AsNoTracking()
                .GroupBy(c => c.IdEstadoCasoNavigation.Nombre)
                .Select(g => new { Nombre = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.Nombre, x => x.Total);
        }

        public async Task<Dictionary<string, int>> ContarSolicitudesPorEstado()
        {
            return await _context.Solicitudacompanamientos
                .AsNoTracking()
                .GroupBy(s => s.IdEstadoSolicitudNavigation.Nombre)
                .Select(g => new { Nombre = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.Nombre, x => x.Total);
        }

        public async Task<Dictionary<string, int>> ContarAlertasPorNivelRiesgo()
        {
            return await _context.Alerta
                .AsNoTracking()
                .GroupBy(a => a.IdAnalisisNavigation.IdNivelRiesgoNavigation.Nombre)
                .Select(g => new { Nombre = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.Nombre, x => x.Total);
        }
    }
}
