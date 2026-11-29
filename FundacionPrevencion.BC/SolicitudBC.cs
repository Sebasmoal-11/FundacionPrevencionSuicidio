using FundacionPrevencion.DA;
using Proyecto.Models;

namespace FundacionPrevencion.BC
{
    public class SolicitudBC
    {
        public const string EstadoPendiente = "Pendiente";
        public const string EstadoEnAtencion = "En atención";
        public const string EstadoAtendida = "Atendida";

        private const string EstadoCasoInicial = "Abierto";
        private const string EstadoAsignacionActiva = "Activa";
        private const int MaximoSolicitudesSinCaso = 200;

        // Cambios de estado permitidos (permiten corregir un error volviendo atrás).
        private static readonly Dictionary<string, string[]> Transiciones = new()
        {
            [EstadoPendiente] = [EstadoEnAtencion],
            [EstadoEnAtencion] = [EstadoPendiente, EstadoAtendida],
            [EstadoAtendida] = [EstadoEnAtencion]
        };

        private readonly SolicitudDA _solicitudDA;
        private readonly CasoBC _casoBC;

        public SolicitudBC(SolicitudDA solicitudDA, CasoBC casoBC)
        {
            _solicitudDA = solicitudDA;
            _casoBC = casoBC;
        }

        public static bool TransicionPermitida(string origen, string destino)
        {
            return Transiciones.TryGetValue(origen, out var destinos)
                && destinos.Contains(destino);
        }

        public static bool PuedeCrearCaso(string estado, bool tieneCaso)
        {
            return !tieneCaso && estado != EstadoAtendida;
        }

        public async Task<List<Solicitudacompanamiento>> Listar(
            int? idEstado,
            string? busqueda,
            DateTime? desde,
            DateTime? hasta,
            int pagina,
            int tamano)
        {
            if (pagina < 1) pagina = 1;
            if (tamano < 1 || tamano > 100) tamano = 10;

            return await _solicitudDA.Listar(
                idEstado, busqueda, desde, hasta, pagina, tamano);
        }

        public async Task<int> Contar(
            int? idEstado,
            string? busqueda,
            DateTime? desde,
            DateTime? hasta)
        {
            return await _solicitudDA.Contar(idEstado, busqueda, desde, hasta);
        }

        public async Task<Dictionary<int, int>> ContarPorEstado()
        {
            return await _solicitudDA.ContarPorEstado();
        }

        public async Task<List<Estadosolicitud>> ObtenerEstados()
        {
            return await _solicitudDA.ListarEstados();
        }

        public async Task<Solicitudacompanamiento?> ObtenerDetalle(int idSolicitud)
        {
            if (idSolicitud <= 0)
                return null;

            return await _solicitudDA.Obtener(idSolicitud);
        }

        // Solicitudes que aún pueden convertirse en caso.
        public async Task<List<Solicitudacompanamiento>> ListarSinCaso()
        {
            var estados = await _solicitudDA.ListarEstados();
            int[] ids = estados
                .Where(e => e.Nombre != EstadoAtendida)
                .Select(e => e.IdEstadoSolicitud)
                .ToArray();

            return await _solicitudDA.ListarSinCaso(ids, MaximoSolicitudesSinCaso);
        }

        public async Task<(string? Error, string? Aviso)> CambiarEstado(
            int idSolicitud,
            int idEstadoSolicitud,
            int cedulaEmpleado)
        {
            if (idSolicitud <= 0 || idEstadoSolicitud <= 0 || cedulaEmpleado <= 0)
                return ("Los datos de la solicitud no son válidos.", null);

            var estados = await _solicitudDA.ListarEstados();
            var nuevo = estados.FirstOrDefault(
                e => e.IdEstadoSolicitud == idEstadoSolicitud);
            if (nuevo is null)
                return ("El estado seleccionado no es válido.", null);

            int? idActual = await _solicitudDA.ObtenerIdEstado(idSolicitud);
            if (idActual is null)
                return ("La solicitud no existe.", null);
            if (idActual.Value == nuevo.IdEstadoSolicitud)
                return ("La solicitud ya se encuentra en ese estado.", null);

            var actual = estados.First(e => e.IdEstadoSolicitud == idActual.Value);
            if (!TransicionPermitida(actual.Nombre, nuevo.Nombre))
                return ("El cambio de estado seleccionado no está permitido.", null);

            bool aplicado = await _solicitudDA.CambiarEstado(
                idSolicitud, actual.IdEstadoSolicitud, nuevo.IdEstadoSolicitud);
            if (!aplicado)
                return ("La solicitud fue modificada por otra persona. Actualice la página e intente de nuevo.", null);

            string? aviso = nuevo.Nombre == EstadoEnAtencion
                && !await _solicitudDA.TieneCaso(idSolicitud)
                ? "Recuerde crear el caso asociado para registrar el acompañamiento."
                : null;

            return (null, aviso);
        }

        // Crea un caso «Abierto» asignado al empleado actual, lo vincula con la
        // solicitud y la pasa a «En atención» en una sola transacción.
        public async Task<(int IdCaso, string? Error)> CrearCaso(
            int cedulaEmpleado,
            int idSolicitud)
        {
            if (cedulaEmpleado <= 0 || idSolicitud <= 0)
                return (0, "Los datos de la solicitud no son válidos.");

            var solicitud = await _solicitudDA.Obtener(idSolicitud);
            if (solicitud is null)
                return (0, "La solicitud no existe.");

            bool tieneCaso = solicitud.IdCasos.Count > 0;
            if (tieneCaso)
                return (0, "La solicitud ya tiene un caso asociado.");
            if (!PuedeCrearCaso(solicitud.IdEstadoSolicitudNavigation.Nombre, tieneCaso))
                return (0, "No se puede crear un caso desde una solicitud atendida.");

            var estadoEnAtencion = (await _solicitudDA.ListarEstados())
                .FirstOrDefault(e => e.Nombre == EstadoEnAtencion);
            var estadoCaso = (await _casoBC.ObtenerEstadosCaso())
                .FirstOrDefault(e => string.Equals(
                    e.Nombre, EstadoCasoInicial, StringComparison.OrdinalIgnoreCase));
            var estadoAsignacion = (await _casoBC.ObtenerEstadosAsignacion())
                .FirstOrDefault(e => string.Equals(
                    e.Nombre, EstadoAsignacionActiva, StringComparison.OrdinalIgnoreCase));

            if (estadoEnAtencion is null || estadoCaso is null || estadoAsignacion is null)
                return (0, "Faltan estados en el catálogo para crear el caso.");

            return await _casoBC.Crear(
                cedulaEmpleado,
                new CrearCasoDatos
                {
                    CedulaUsuario = solicitud.CedulaUsuario,
                    Descripcion = solicitud.Descripcion,
                    IdEstadoCaso = estadoCaso.IdEstadoCaso,
                    CedulaEmpleadoAsignado = cedulaEmpleado,
                    IdEstadoAsignacion = estadoAsignacion.IdEstadoAsignacion,
                    IdSolicitud = idSolicitud,
                    IdEstadoSolicitud = estadoEnAtencion.IdEstadoSolicitud
                });
        }
        private const int LongitudMinimaDescripcion = 10;
        private const int LongitudMaximaDescripcion = 1000;

        public async Task<List<Solicitudacompanamiento>> ListarDeUsuario(int cedulaUsuario)
        {
            if (cedulaUsuario <= 0) return new();
            return await _solicitudDA.ListarPorUsuario(cedulaUsuario);
        }

        public async Task<Solicitudacompanamiento?> ObtenerDeUsuario(int idSolicitud, int cedulaUsuario)
        {
            if (idSolicitud <= 0 || cedulaUsuario <= 0) return null;
            return await _solicitudDA.ObtenerDeUsuario(idSolicitud, cedulaUsuario);
        }

        public async Task<(int IdSolicitud, string? Error)> Registrar(int cedulaUsuario, string? descripcion)
        {
            if (cedulaUsuario <= 0)
                return (0, "No se pudo identificar al usuario.");

            string texto = (descripcion ?? "").Trim();
            if (texto.Length < LongitudMinimaDescripcion)
                return (0, "Cuéntanos brevemente en qué necesitas apoyo (mínimo 10 caracteres).");
            if (texto.Length > LongitudMaximaDescripcion)
                return (0, "El mensaje no puede superar los 1000 caracteres.");

            var pendiente = (await _solicitudDA.ListarEstados()).FirstOrDefault(e =>
                string.Equals(e.Nombre, EstadoPendiente, StringComparison.OrdinalIgnoreCase));
            if (pendiente is null)
                return (0, "No se encontró el estado inicial de la solicitud.");

            int id = await _solicitudDA.Crear(
                cedulaUsuario, texto, DateTime.Now, pendiente.IdEstadoSolicitud);
            return (id, null);
        }
    }
}