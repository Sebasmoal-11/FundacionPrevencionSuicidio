using Microsoft.EntityFrameworkCore;
using Proyecto.Models;

namespace FundacionPrevencion.DA
{
    public class FactorRiesgoDA
    {
        private readonly ApplicationDbContext _context;

        public FactorRiesgoDA(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Caso>> ListarCasosAsignados(int cedulaEmpleado)
        {
            var ultimas = _context.Asignacioncasos
                .GroupBy(a => a.IdCaso)
                .Select(g => g.Max(a => a.IdAsignacion));

            var ids = _context.Asignacioncasos
                .Where(a => ultimas.Contains(a.IdAsignacion)
                    && a.CedulaEmpleado == cedulaEmpleado)
                .Select(a => a.IdCaso);

            return await _context.Casos
                .AsNoTracking()
                .Include(c => c.IdEstadoCasoNavigation)
                .Include(c => c.CedulaUsuarioNavigation)
                    .ThenInclude(u => u.CedulaNavigation)
                .Include(c => c.IdFactorRiesgos)
                .Where(c => ids.Contains(c.IdCaso))
                .OrderByDescending(c => c.FechaApertura)
                .ToListAsync();
        }

    }
}
