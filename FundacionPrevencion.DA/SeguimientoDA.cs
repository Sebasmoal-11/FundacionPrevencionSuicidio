using Microsoft.EntityFrameworkCore;
using Proyecto.Models;

namespace FundacionPrevencion.DA
{
    public class SeguimientoDA
    {
        private readonly ApplicationDbContext _context;

        public SeguimientoDA(ApplicationDbContext context)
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
                .Include(c => c.Seguimientos)
                .Where(c => ids.Contains(c.IdCaso))
                .OrderByDescending(c => c.FechaApertura)
                .ToListAsync();
        }

        public async Task<bool> TieneAccesoCaso(int idCaso, int cedulaEmpleado)
        {
            var ultima = await _context.Asignacioncasos
                .AsNoTracking()
                .Where(a => a.IdCaso == idCaso)
                .OrderByDescending(a => a.IdAsignacion)
                .Select(a => (int?)a.CedulaEmpleado)
                .FirstOrDefaultAsync();

            return ultima == cedulaEmpleado;
        }

        public async Task<int> Crear(int idCaso, int cedulaEmpleado, string observaciones)
        {
            int id = (await _context.Seguimientos.MaxAsync(s => (int?)s.IdSeguimiento) ?? 0) + 1;
            _context.Seguimientos.Add(new Seguimiento
            {
                IdSeguimiento = id,
                IdCaso = idCaso,
                CedulaEmpleado = cedulaEmpleado,
                FechaSeguimiento = DateTime.Now,
                Observaciones = observaciones
            });
            await _context.SaveChangesAsync();
            return id;
        }
    }
}
