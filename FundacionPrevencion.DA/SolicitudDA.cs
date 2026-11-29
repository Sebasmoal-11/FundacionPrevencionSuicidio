using Microsoft.EntityFrameworkCore;
using Proyecto.Models;

namespace FundacionPrevencion.DA
{
    public class SolicitudDA
    {
        private readonly ApplicationDbContext _context;

        public SolicitudDA(ApplicationDbContext context)
        {
            _context = context;
        }

        // Solicitud con usuario, estado y, si existe, su caso y asignación vigente.
        private static IQueryable<Solicitudacompanamiento> ConDatos(
            IQueryable<Solicitudacompanamiento> consulta)
        {
            return consulta
                .Include(s => s.IdEstadoSolicitudNavigation)
                .Include(s => s.CedulaUsuarioNavigation)
                    .ThenInclude(u => u.CedulaNavigation)
                .Include(s => s.IdCasos)
                    .ThenInclude(c => c.Asignacioncasos)
                    .ThenInclude(a => a.CedulaEmpleadoNavigation)
                    .ThenInclude(e => e.CedulaNavigation);
        }

        private IQueryable<Solicitudacompanamiento> Filtrar(
            int? idEstado,
            string? busqueda,
            DateTime? desde,
            DateTime? hasta)
        {
            var consulta = _context.Solicitudacompanamientos.AsNoTracking();

            if (idEstado.HasValue)
                consulta = consulta.Where(s => s.IdEstadoSolicitud == idEstado.Value);

            if (desde.HasValue)
            {
                DateTime inicio = desde.Value.Date;
                consulta = consulta.Where(s => s.FechaSolicitud >= inicio);
            }

            if (hasta.HasValue)
            {
                DateTime fin = hasta.Value.Date.AddDays(1);
                consulta = consulta.Where(s => s.FechaSolicitud < fin);
            }

            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                string texto = busqueda.Trim();
                string digitos = new(texto.Where(char.IsDigit).ToArray());

                // Coincide por nombre completo, por id de solicitud (SOL-1007) o por cédula.
                consulta = consulta.Where(s =>
                    (s.CedulaUsuarioNavigation.CedulaNavigation.Nombre + " "
                        + s.CedulaUsuarioNavigation.CedulaNavigation.PrimerApellido + " "
                        + s.CedulaUsuarioNavigation.CedulaNavigation.SegundoApellido)
                        .Contains(texto)
                    || (digitos != ""
                        && (s.IdSolicitud.ToString() == digitos
                            || s.CedulaUsuario.ToString().Contains(digitos))));
            }

            return consulta;
        }

        public async Task<List<Solicitudacompanamiento>> Listar(
            int? idEstado,
            string? busqueda,
            DateTime? desde,
            DateTime? hasta,
            int pagina,
            int tamano)
        {
            return await ConDatos(Filtrar(idEstado, busqueda, desde, hasta))
                .AsSplitQuery()
                .OrderByDescending(s => s.FechaSolicitud)
                .ThenByDescending(s => s.IdSolicitud)
                .Skip((pagina - 1) * tamano)
                .Take(tamano)
                .ToListAsync();
        }

        public async Task<int> Contar(
            int? idEstado,
            string? busqueda,
            DateTime? desde,
            DateTime? hasta)
        {
            return await Filtrar(idEstado, busqueda, desde, hasta).CountAsync();
        }

        // Total de solicitudes por estado, sin filtros.
        public async Task<Dictionary<int, int>> ContarPorEstado()
        {
            return await _context.Solicitudacompanamientos
                .AsNoTracking()
                .GroupBy(s => s.IdEstadoSolicitud)
                .Select(g => new { Estado = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.Estado, x => x.Total);
        }

        public async Task<Solicitudacompanamiento?> Obtener(int idSolicitud)
        {
            return await ConDatos(_context.Solicitudacompanamientos.AsNoTracking())
                .AsSplitQuery()
                .FirstOrDefaultAsync(s => s.IdSolicitud == idSolicitud);
        }

        public async Task<int?> ObtenerIdEstado(int idSolicitud)
        {
            return await _context.Solicitudacompanamientos
                .AsNoTracking()
                .Where(s => s.IdSolicitud == idSolicitud)
                .Select(s => (int?)s.IdEstadoSolicitud)
                .FirstOrDefaultAsync();
        }

        public async Task<bool> TieneCaso(int idSolicitud)
        {
            return await _context.Solicitudacompanamientos
                .AsNoTracking()
                .AnyAsync(s => s.IdSolicitud == idSolicitud && s.IdCasos.Any());
        }

        // Solicitudes sin caso asociado en los estados indicados.
        public async Task<List<Solicitudacompanamiento>> ListarSinCaso(
            int[] idsEstados,
            int maximo)
        {
            return await _context.Solicitudacompanamientos
                .AsNoTracking()
                .Include(s => s.CedulaUsuarioNavigation)
                    .ThenInclude(u => u.CedulaNavigation)
                .Where(s => idsEstados.Contains(s.IdEstadoSolicitud) && !s.IdCasos.Any())
                .OrderByDescending(s => s.FechaSolicitud)
                .ThenByDescending(s => s.IdSolicitud)
                .Take(maximo)
                .ToListAsync();
        }

        public async Task<List<Estadosolicitud>> ListarEstados()
        {
            return await _context.Estadosolicituds
                .AsNoTracking()
                .OrderBy(e => e.IdEstadoSolicitud)
                .ToListAsync();
        }

        // Solo actualiza si la solicitud sigue en el estado que se leyó
        // (evita pisar el cambio de otra persona).
        public async Task<bool> CambiarEstado(
            int idSolicitud,
            int idEstadoActual,
            int idEstadoNuevo)
        {
            int afectados = await _context.Database.ExecuteSqlAsync($"""
                UPDATE dbo.solicitudacompanamiento
                SET id_estado_solicitud = {idEstadoNuevo}
                WHERE id_solicitud = {idSolicitud}
                  AND id_estado_solicitud = {idEstadoActual}
                """);

            return afectados > 0;
        }

        // Historial del usuario, de la más reciente a la más antigua.
        public async Task<List<Solicitudacompanamiento>> ListarPorUsuario(int cedulaUsuario)
        {
            return await ConDatos(_context.Solicitudacompanamientos.AsNoTracking()
                    .Where(s => s.CedulaUsuario == cedulaUsuario))
                .AsSplitQuery()
                .OrderByDescending(s => s.FechaSolicitud)
                .ThenByDescending(s => s.IdSolicitud)
                .ToListAsync();
        }

        // Filtra por id de solicitud Y por dueño.
        public async Task<Solicitudacompanamiento?> ObtenerDeUsuario(int idSolicitud, int cedulaUsuario)
        {
            return await ConDatos(_context.Solicitudacompanamientos.AsNoTracking())
                .AsSplitQuery()
                .FirstOrDefaultAsync(s => s.IdSolicitud == idSolicitud
                                       && s.CedulaUsuario == cedulaUsuario);
        }

        // id_solicitud no es IDENTITY ni tiene secuencia: se calcula MAX+1 bajo bloqueo.
        // El único SQL crudo es fijo (sin datos del usuario); el INSERT lo hace EF Core.
        public async Task<int> Crear(int cedulaUsuario, string descripcion, DateTime fecha, int idEstadoSolicitud)
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            var ids = await _context.Database.SqlQuery<int>(
                $"SELECT COALESCE(MAX(id_solicitud), 0) + 1 AS [Value] FROM dbo.solicitudacompanamiento WITH (UPDLOCK, HOLDLOCK)")
                .ToListAsync();
            int idSolicitud = ids[0];

            _context.Solicitudacompanamientos.Add(new Solicitudacompanamiento
            {
                IdSolicitud = idSolicitud,
                CedulaUsuario = cedulaUsuario,
                FechaSolicitud = fecha,
                Descripcion = descripcion,
                IdEstadoSolicitud = idEstadoSolicitud
            });
            await _context.SaveChangesAsync();

            await transaccion.CommitAsync();
            return idSolicitud;
        }
    }
}