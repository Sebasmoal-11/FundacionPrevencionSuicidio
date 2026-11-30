using System.Globalization;
using System.Security.Claims;
using FundacionPrevencion.BC;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Models;
using Proyecto.ViewModels;

namespace Proyecto.Controllers;

[Authorize(Policy = "CuentaPersonal")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PersonalController(
    CasoBC casoBC, AlertaBC alertaBC, SolicitudBC solicitudBC,
    EstadisticaBC estadisticaBC, FactorRiesgoBC factorRiesgoBC,
    SeguimientoBC seguimientoBC) : Controller
{
    private const int TamanoPagina = 10;
    private const int TamanoPaginaAlertas = 100;
    private const string EstadoAsignacionActiva = "Activa";

    private static readonly string[] EstadosSolicitud =
    [
        SolicitudBC.EstadoPendiente,
        SolicitudBC.EstadoEnAtencion,
        SolicitudBC.EstadoAtendida
    ];

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-ES");

    private int CedulaEmpleado =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/personal/estadisticas")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Estadisticas()
    {
        var resumen = await estadisticaBC.ObtenerResumen();
        ViewData["Title"] = "Estadísticas";
        ViewData["PanelActivo"] = "estadisticas";

        return View(new EstadisticaViewModel
        {
            TotalUsuarios = resumen.TotalUsuarios,
            TotalCasos = resumen.TotalCasos,
            TotalAlertas = resumen.TotalAlertas,
            TotalSolicitudes = resumen.TotalSolicitudes,
            CasosPorEstado = resumen.CasosPorEstado
                .Select(x => new EstadisticaElementoViewModel(x.Nombre, x.Total))
                .ToList(),
            SolicitudesPorEstado = resumen.SolicitudesPorEstado
                .Select(x => new EstadisticaElementoViewModel(x.Nombre, x.Total))
                .ToList(),
            AlertasPorRiesgo = resumen.AlertasPorRiesgo
                .Select(x => new EstadisticaElementoViewModel(x.Nombre, x.Total))
                .ToList()
        });
    }

    [HttpGet("/personal/factores-riesgo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> FactoresRiesgo()
    {
        var casos = await factorRiesgoBC.ObtenerCasos(CedulaEmpleado);
        ViewData["Title"] = "Factores de riesgo";
        ViewData["PanelActivo"] = "factores";

        return View(new FactoresRiesgoViewModel
        {
            Casos = casos
                .Select(c => new FactorRiesgoCasoViewModel
                {
                    IdCaso = c.IdCaso,
                    Codigo = c.Codigo,
                    Usuario = c.Usuario,
                    Estado = c.Estado,
                    Factores = c.Factores
                        .Select(f => new FactorRiesgoViewModel(f.Nombre, f.Descripcion))
                        .ToList()
                })
                .ToList()
        });
    }

    [HttpGet("/personal/seguimientos")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Seguimientos()
    {
        var casos = await seguimientoBC.ObtenerCasos(CedulaEmpleado);
        ViewData["Title"] = "Seguimientos";
        ViewData["PanelActivo"] = "seguimientos";

        return View(new SeguimientosViewModel
        {
            Casos = casos
                .Select(c => new SeguimientoCasoViewModel
                {
                    IdCaso = c.IdCaso,
                    Codigo = c.Codigo,
                    Usuario = c.Usuario,
                    Estado = c.Estado,
                    Historial = c.Historial
                        .Select(s => new SeguimientoViewModel(s.Id, s.Fecha, s.Observaciones))
                        .ToList()
                })
                .ToList()
        });
    }

    [HttpPost("/personal/seguimientos/registrar")]
    public async Task<IActionResult> RegistrarSeguimiento(int idCaso, string observaciones)
    {
        string? error = await seguimientoBC.Registrar(idCaso, CedulaEmpleado, observaciones);
        TempData[error is null ? "Mensaje" : "Error"] =
            error ?? "El seguimiento se registró correctamente.";
        return RedirectToAction(nameof(Seguimientos));
    }

    [HttpGet]
    public async Task<IActionResult> GestionCasos(
        int? estado, int? estadoFiltro, int? cedulaUsuario, int pagina = 1)
    {
        // Las tarjetas de estado envían "estado" (0 = todos); el selector
        // del formulario envía "estadoFiltro".
        int? filtroEstado = estado.HasValue
            ? (estado.Value == 0 ? null : estado)
            : estadoFiltro;

        if (pagina < 1) pagina = 1;

        int total = await casoBC.Contar(
            CedulaEmpleado, filtroEstado, cedulaUsuario);
        int totalPaginas = Math.Max(
            1, (int)Math.Ceiling(total / (double)TamanoPagina));
        if (pagina > totalPaginas) pagina = totalPaginas;

        var casos = await casoBC.Listar(
            CedulaEmpleado, filtroEstado, cedulaUsuario, pagina, TamanoPagina);

        var estados = new List<GestionCasoEstadoViewModel>();
        foreach (var estadoCaso in await casoBC.ObtenerEstadosCaso())
        {
            estados.Add(new GestionCasoEstadoViewModel
            {
                IdEstadoCaso = estadoCaso.IdEstadoCaso,
                Nombre = estadoCaso.Nombre,
                Descripcion = estadoCaso.Descripcion,
                Total = await casoBC.Contar(
                    CedulaEmpleado, estadoCaso.IdEstadoCaso, cedulaUsuario)
            });
        }

        var filas = new List<GestionCasoFilaViewModel>();
        foreach (var caso in casos)
        {
            var (_, alerta) = await casoBC.ObtenerDetalle(
                caso.IdCaso, CedulaEmpleado);

            filas.Add(MapearFila(caso, alerta is not null));
        }

        var empleadosAsignables = await casoBC.ObtenerEmpleadosAsignables();

        var estadosAsignacion = await casoBC.ObtenerEstadosAsignacion();

        return View(new GestionCasosViewModel
        {
            Casos = filas,
            Estados = estados,
            Pagina = pagina,
            TotalPaginas = totalPaginas,
            Total = total,
            TotalGeneral = await casoBC.Contar(CedulaEmpleado, null, cedulaUsuario),
            EstadoSeleccionado = filtroEstado,
            CedulaUsuario = cedulaUsuario,
            AlertasDisponibles = await ObtenerAlertasDisponibles(),
            EmpleadosAsignables = empleadosAsignables
            .Select(e => new GestionCasoEmpleadoViewModel
            {
                Cedula = e.Cedula,
                Nombre = $"{e.CedulaNavigation.Nombre} {e.CedulaNavigation.PrimerApellido} {e.CedulaNavigation.SegundoApellido}".Trim()
            })
            .ToList(),

            EstadosAsignacion = estadosAsignacion
            .Select(e => new GestionCasoAsignacionEstadoViewModel
            {
                IdEstadoAsignacion = e.IdEstadoAsignacion,
                Nombre = e.Nombre
            })
            .ToList(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> CrearCaso(
        string? origen,
        int? idAlerta,
        int? idUsuario,
        int? cedulaUsuario,
        int? idEstadoCaso,
        string? descripcion,
        string? returnUrl)
    {
        bool desdeAlerta = string.Equals(
            origen, "alerta", StringComparison.OrdinalIgnoreCase);
        bool manual = string.Equals(
            origen, "manual", StringComparison.OrdinalIgnoreCase);

        if (!desdeAlerta && !manual)
            return VolverConError("Seleccione el origen del caso.", returnUrl);

        // Permite reabrir el modal en el mismo origen si la operación falla.
        TempData["OrigenNuevoCaso"] = desdeAlerta ? "alerta" : "manual";

        // El usuario debe provenir de la búsqueda y coincidir con la cédula visible.
        if (idUsuario is null || idUsuario <= 0
            || cedulaUsuario is null || cedulaUsuario != idUsuario)
            return VolverConError(
                "Busque y seleccione un usuario válido.", returnUrl);

        if (idEstadoCaso is null || idEstadoCaso <= 0)
            return VolverConError(
                "Seleccione el estado inicial del caso.", returnUrl);

        if (desdeAlerta && (idAlerta is null || idAlerta <= 0))
            return VolverConError(
                "Seleccione una alerta de origen.", returnUrl);

        var estadosAsignacion = await casoBC.ObtenerEstadosAsignacion();
        var estadoActiva = estadosAsignacion.FirstOrDefault(e =>
            string.Equals(
                e.Nombre, EstadoAsignacionActiva, StringComparison.OrdinalIgnoreCase));

        if (estadoActiva is null)
            return VolverConError(
                "No se encontró el estado de asignación inicial.", returnUrl);

        try
        {
            var (idCaso, error) = await casoBC.Crear(
                CedulaEmpleado,
                new CrearCasoDatos
                {
                    IdAlerta = desdeAlerta ? idAlerta : null,
                    CedulaUsuario = idUsuario.Value,
                    Descripcion = descripcion ?? "",
                    IdEstadoCaso = idEstadoCaso.Value,
                    CedulaEmpleadoAsignado = CedulaEmpleado,
                    IdEstadoAsignacion = estadoActiva.IdEstadoAsignacion
                });

            if (error is not null)
                return VolverConError(error, returnUrl);

            TempData["Mensaje"] = $"Caso CAS-{idCaso} creado correctamente.";

            // Se vuelve a la primera página sin filtros para que el caso
            // recién creado (el más reciente) quede visible.
            return RedirectToAction(nameof(GestionCasos));
        }
        catch (Exception)
        {
            return VolverConError(
                "No se pudo completar la operación.", returnUrl);
        }
    }

    private IActionResult VolverConError(string mensaje, string? returnUrl)
    {
        TempData["Error"] = mensaje;
        TempData["AbrirModalNuevo"] = true;

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(GestionCasos));
    }

    private async Task<List<GestionCasoAlertaViewModel>> ObtenerAlertasDisponibles()
    {
        var disponibles = new List<GestionCasoAlertaViewModel>();

        int total = await alertaBC.Contar(null, null);
        if (total == 0)
            return disponibles;

        int paginas = (int)Math.Ceiling(
            total / (double)TamanoPaginaAlertas);

        var alertas = new List<Alertum>();
        for (int pagina = 1; pagina <= paginas; pagina++)
        {
            alertas.AddRange(await alertaBC.Listar(
                null, null, pagina, TamanoPaginaAlertas));
        }

        var cedulas = alertas
            .Select(CedulaUsuarioDeAlerta)
            .Distinct()
            .ToList();
        var nombres = await alertaBC.ObtenerNombresPersonas(cedulas);

        foreach (var alerta in alertas)
        {
            var (_, yaTieneCaso, _) =
                await casoBC.ObtenerAlertaParaCaso(alerta.IdAlerta);
            if (yaTieneCaso)
                continue;

            int cedula = CedulaUsuarioDeAlerta(alerta);
            string nombre = nombres.TryGetValue(cedula, out string? encontrado)
                ? encontrado
                : $"Usuario {cedula}";

            disponibles.Add(new GestionCasoAlertaViewModel
            {
                IdAlerta = alerta.IdAlerta,
                Codigo = $"ALT-{alerta.IdAlerta}",
                Fecha = alerta.FechaGeneracion.ToString("dd MMM yyyy", Cultura),
                Estado = alerta.IdEstadoAlertaNavigation.Nombre,
                NivelRiesgo = alerta.IdAnalisisNavigation
                    .IdNivelRiesgoNavigation.Nombre,
                CedulaUsuario = cedula,
                Usuario = nombre,
                Observaciones = alerta.Observaciones
            });
        }

        return disponibles;
    }

    private static int CedulaUsuarioDeAlerta(Alertum alerta)
    {
        return alerta.IdAnalisisNavigation.IdMensajeNavigation
            .IdConversacionNavigation.CedulaUsuario;
    }

    private static GestionCasoFilaViewModel MapearFila(Caso caso, bool desdeAlerta)
    {
        var actual = caso.Asignacioncasos
            .OrderByDescending(a => a.IdAsignacion)
            .FirstOrDefault();

        var persona = caso.CedulaUsuarioNavigation?.CedulaNavigation;
        DateTime actualizacion = actual?.FechaAsignacion ?? caso.FechaApertura;

        return new GestionCasoFilaViewModel
        {
            IdCaso = caso.IdCaso,
            Codigo = $"CAS-{caso.IdCaso}",
            FechaApertura = caso.FechaApertura.ToString("dd MMM yyyy", Cultura),
            CedulaUsuario = caso.CedulaUsuario,
            Usuario = NombreAbreviado(persona),
            Iniciales = Iniciales(persona),
            CedulaParcial = EnmascararCedula(caso.CedulaUsuario),
            IdEstadoCaso = caso.IdEstadoCaso,
            EstadoCaso = caso.IdEstadoCasoNavigation.Nombre,
            ClaseEstado = ClaseEstado(caso.IdEstadoCasoNavigation.Nombre),
            DesdeAlerta = desdeAlerta,
            Actualizacion = FormatearFecha(actualizacion)
        };
    }

    private static string NombreAbreviado(Persona? persona)
    {
        if (persona is null)
            return "";

        string inicial = string.IsNullOrWhiteSpace(persona.Nombre)
            ? ""
            : $"{persona.Nombre.Trim()[0]}.";
        string apellido = string.IsNullOrWhiteSpace(persona.PrimerApellido)
            ? ""
            : $"{persona.PrimerApellido.Trim()[0]}.";

        return $"{inicial} {apellido}".Trim();
    }

    private static string Iniciales(Persona? persona)
    {
        if (persona is null)
            return "";

        return $"{PrimeraLetra(persona.Nombre)}{PrimeraLetra(persona.PrimerApellido)}"
            .ToUpperInvariant();
    }

    private static char PrimeraLetra(string? texto)
    {
        return string.IsNullOrWhiteSpace(texto) ? ' ' : texto.Trim()[0];
    }

    private static string EnmascararCedula(int cedula)
    {
        string texto = cedula.ToString(CultureInfo.InvariantCulture);

        return texto.Length <= 3
            ? texto
            : new string('•', texto.Length - 3) + texto[^3..];
    }

    private static string ClaseEstado(string nombre)
    {
        return nombre switch
        {
            "Abierto" => "estado-abierto",
            "En seguimiento" => "estado-seguimiento",
            "Cerrado" => "estado-cerrado",
            _ => "estado-cerrado"
        };
    }

    private static string FormatearFecha(DateTime fecha)
    {
        DateTime hoy = DateTime.Today;

        if (fecha.Date == hoy)
            return $"Hoy, {fecha:HH:mm}";
        if (fecha.Date == hoy.AddDays(-1))
            return $"Ayer, {fecha:HH:mm}";
        if (fecha.Year == hoy.Year)
            return fecha.ToString("dd MMM", Cultura);

        return fecha.ToString("dd MMM yyyy", Cultura);
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstadoCaso(
        int idCaso,
        int idEstadoCaso)
    {
        if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int cedulaEmpleado))
        {
            TempData["Error"] = "No se pudo identificar al empleado.";
            return RedirectToAction(nameof(GestionCasos));
        }

        string? error = await casoBC.CambiarEstado(
            idCaso,
            idEstadoCaso,
            cedulaEmpleado);

        if (error is null)
        {
            TempData["Mensaje"] = "El estado del caso se actualizó correctamente.";
        }
        else
        {
            TempData["Error"] = error;
        }

        return RedirectToAction(nameof(GestionCasos));
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerDetalleCaso(int idCaso)
    {
        var (caso, alerta) = await casoBC.ObtenerDetalle(
            idCaso, CedulaEmpleado);

        if (caso is null)
            return NotFound(new { mensaje = "El caso no existe o no tiene acceso." });

        var asignaciones = caso.Asignacioncasos
            .OrderByDescending(a => a.IdAsignacion)
            .ToList();

        var actual = asignaciones.FirstOrDefault();

        var persona = caso.CedulaUsuarioNavigation?.CedulaNavigation;

        string nombreUsuario = persona is null
            ? "Usuario no disponible"
            : $"{persona.Nombre} {persona.PrimerApellido} {persona.SegundoApellido}".Trim();

        string nombreResponsable = actual?.CedulaEmpleadoNavigation?.CedulaNavigation is Persona empleado
            ? $"{empleado.Nombre} {empleado.PrimerApellido} {empleado.SegundoApellido}".Trim()
            : "No asignado";

        var detalle = new GestionCasoDetalleViewModel
        {
            IdCaso = caso.IdCaso,
            Codigo = $"CAS-{caso.IdCaso}",
            Usuario = nombreUsuario,
            Cedula = caso.CedulaUsuario.ToString(),
            FechaApertura = caso.FechaApertura.ToString("dd/MM/yyyy HH:mm"),
            Estado = caso.IdEstadoCasoNavigation.Nombre,
            Responsable = nombreResponsable,
            Descripcion = caso.Descripcion ?? "",

            DesdeAlerta = alerta is not null,
            IdAlerta = alerta?.IdAlerta,
            CodigoAlerta = alerta is null ? "" : $"ALT-{alerta.IdAlerta}",
            EstadoAlerta = alerta?.IdEstadoAlertaNavigation?.Nombre ?? "",
            NivelRiesgo = alerta?.IdAnalisisNavigation?.IdNivelRiesgoNavigation?.Nombre ?? "",
            ObservacionesAlerta = alerta?.Observaciones ?? "",

            HistorialAsignaciones = asignaciones
                .Select(a => new GestionCasoAsignacionViewModel
                {
                    Empleado = a.CedulaEmpleadoNavigation?.CedulaNavigation is Persona p
                        ? $"{p.Nombre} {p.PrimerApellido} {p.SegundoApellido}".Trim()
                        : $"Empleado {a.CedulaEmpleado}",

                    Fecha = a.FechaAsignacion.ToString("dd/MM/yyyy HH:mm"),

                    Estado = a.IdEstadoAsignacionNavigation?.Nombre ?? ""
                })
                .ToList()
        };

        return Json(detalle);
    }

    [HttpPost]
    public async Task<IActionResult> ReasignarCaso(
    int idCaso,
    int cedulaNuevoEmpleado)
    {
        var estados = await casoBC.ObtenerEstadosAsignacion();

        var estadoActivo = estados.FirstOrDefault(e =>
            string.Equals(
                e.Nombre,
                EstadoAsignacionActiva,
                StringComparison.OrdinalIgnoreCase));

        if (estadoActivo is null)
        {
            TempData["Error"] = "No se encontró el estado Activa de la asignación.";
            return RedirectToAction(nameof(GestionCasos));
        }

        string? error = await casoBC.Reasignar(
            idCaso,
            CedulaEmpleado,
            cedulaNuevoEmpleado,
            estadoActivo.IdEstadoAsignacion);

        if (error is null)
        {
            TempData["Mensaje"] = "El caso fue reasignado correctamente.";
        }
        else
        {
            TempData["Error"] = error;
        }

        return RedirectToAction(nameof(GestionCasos));
    }

    // ===================== Solicitudes de acompañamiento =====================

    [HttpGet]
    public async Task<IActionResult> SolicitudesAcompanamiento(
        int? estado, string? busqueda, DateTime? desde, DateTime? hasta, int pagina = 1)
    {
        int? filtroEstado = estado > 0 ? estado : null;

        string? termino = string.IsNullOrWhiteSpace(busqueda) ? null : busqueda.Trim();
        if (termino is { Length: > 100 })
            termino = termino[..100];

        if (pagina < 1) pagina = 1;

        var modelo = new GestionSolicitudesViewModel
        {
            EstadoSeleccionado = filtroEstado,
            Busqueda = termino,
            Desde = desde?.ToString("yyyy-MM-dd"),
            Hasta = hasta?.ToString("yyyy-MM-dd")
        };

        try
        {
            int total = await solicitudBC.Contar(filtroEstado, termino, desde, hasta);
            int totalPaginas = Math.Max(
                1, (int)Math.Ceiling(total / (double)TamanoPagina));
            if (pagina > totalPaginas) pagina = totalPaginas;

            var solicitudes = await solicitudBC.Listar(
                filtroEstado, termino, desde, hasta, pagina, TamanoPagina);
            var totales = await solicitudBC.ContarPorEstado();
            var estados = await solicitudBC.ObtenerEstados();
            var sinCaso = await solicitudBC.ListarSinCaso();

            modelo.Pagina = pagina;
            modelo.TotalPaginas = totalPaginas;
            modelo.Total = total;
            modelo.TotalGeneral = totales.Values.Sum();
            modelo.Solicitudes = solicitudes.Select(MapearFilaSolicitud).ToList();
            modelo.Estados = estados
                .Select(e => new SolicitudEstadoViewModel
                {
                    IdEstadoSolicitud = e.IdEstadoSolicitud,
                    Nombre = e.Nombre,
                    Clave = ClaveEstadoSolicitud(e.Nombre),
                    Total = totales.GetValueOrDefault(e.IdEstadoSolicitud)
                })
                .ToList();
            modelo.SolicitudesSinCaso = sinCaso
                .Select(s => new SolicitudSinCasoViewModel
                {
                    IdSolicitud = s.IdSolicitud,
                    Texto = $"SOL-{s.IdSolicitud} · "
                        + $"{NombreAbreviado(s.CedulaUsuarioNavigation?.CedulaNavigation)} · "
                        + s.FechaSolicitud.ToString("dd MMM yyyy", Cultura)
                })
                .ToList();
        }
        catch (Exception)
        {
            modelo.ErrorCarga = "No se pudieron cargar las solicitudes. Intente nuevamente.";
        }

        return View(modelo);
    }

    [HttpGet]
    public async Task<IActionResult> DetalleSolicitud(int idSolicitud)
    {
        try
        {
            var solicitud = await solicitudBC.ObtenerDetalle(idSolicitud);
            if (solicitud is null)
                return NotFound(new { mensaje = "La solicitud no existe." });

            return Json(MapearDetalleSolicitud(solicitud));
        }
        catch (Exception)
        {
            return StatusCode(
                500, new { mensaje = "No se pudo consultar la solicitud." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstadoSolicitud(
        int idSolicitud, int idEstadoSolicitud, string? returnUrl)
    {
        try
        {
            var (error, aviso) = await solicitudBC.CambiarEstado(
                idSolicitud, idEstadoSolicitud, CedulaEmpleado);

            if (error is not null)
            {
                TempData["Error"] = error;
            }
            else
            {
                string mensaje = $"El estado de SOL-{idSolicitud} se actualizó correctamente.";
                TempData["Mensaje"] = aviso is null ? mensaje : $"{mensaje} {aviso}";
            }
        }
        catch (Exception)
        {
            TempData["Error"] = "No se pudo completar la operación.";
        }

        return VolverASolicitudes(returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> CrearCasoDesdeSolicitud(
        int idSolicitud, string? returnUrl)
    {
        try
        {
            var (idCaso, error) = await solicitudBC.CrearCaso(
                CedulaEmpleado, idSolicitud);

            if (error is not null)
                TempData["Error"] = error;
            else
                TempData["Mensaje"] =
                    $"Caso CAS-{idCaso} creado desde SOL-{idSolicitud}. La solicitud pasó a «En atención».";
        }
        catch (Exception)
        {
            TempData["Error"] = "No se pudo completar la operación.";
        }

        return VolverASolicitudes(returnUrl);
    }

    private IActionResult VolverASolicitudes(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(SolicitudesAcompanamiento));
    }

    private static SolicitudFilaViewModel MapearFilaSolicitud(
        Solicitudacompanamiento solicitud)
    {
        var persona = solicitud.CedulaUsuarioNavigation?.CedulaNavigation;
        var (caso, asignacion) = CasoDeSolicitud(solicitud);
        var profesional = asignacion?.CedulaEmpleadoNavigation?.CedulaNavigation;
        string estado = solicitud.IdEstadoSolicitudNavigation.Nombre;

        return new SolicitudFilaViewModel
        {
            IdSolicitud = solicitud.IdSolicitud,
            Codigo = $"SOL-{solicitud.IdSolicitud}",
            FechaCorta = solicitud.FechaSolicitud.ToString("dd MMM", Cultura),
            Fecha = solicitud.FechaSolicitud.ToString("dd MMM yyyy", Cultura),
            Hora = solicitud.FechaSolicitud.ToString("HH:mm", Cultura),
            Usuario = NombreAbreviado(persona),
            Iniciales = Iniciales(persona),
            CedulaParcial = EnmascararCedula(solicitud.CedulaUsuario),
            Motivo = Resumir(solicitud.Descripcion, 80),
            Estado = estado,
            Clave = ClaveEstadoSolicitud(estado),
            ClaseEstado = ClaseEstadoSolicitud(estado),
            CodigoCaso = caso is null ? "" : $"CAS-{caso.IdCaso}",
            Profesional = profesional is null
                ? ""
                : $"{PrimeraLetra(profesional.Nombre)}. {profesional.PrimerApellido}",
            ProfesionalDesde = asignacion is null
                ? ""
                : asignacion.FechaAsignacion.ToString("dd MMM yyyy", Cultura)
        };
    }

    private static SolicitudDetalleViewModel MapearDetalleSolicitud(
        Solicitudacompanamiento solicitud)
    {
        var (caso, asignacion) = CasoDeSolicitud(solicitud);
        string estado = solicitud.IdEstadoSolicitudNavigation.Nombre;

        var acciones = EstadosSolicitud
            .Where(destino => SolicitudBC.TransicionPermitida(estado, destino))
            .Select(ClaveEstadoSolicitud)
            .ToList();
        if (SolicitudBC.PuedeCrearCaso(estado, caso is not null))
            acciones.Add("caso");

        return new SolicitudDetalleViewModel
        {
            IdSolicitud = solicitud.IdSolicitud,
            Codigo = $"SOL-{solicitud.IdSolicitud}",
            Usuario = NombreCompleto(solicitud.CedulaUsuarioNavigation?.CedulaNavigation),
            Cedula = solicitud.CedulaUsuario.ToString(CultureInfo.InvariantCulture),
            FechaEnvio = solicitud.FechaSolicitud
                .ToString("dd 'de' MMMM 'de' yyyy, HH:mm", Cultura),
            Estado = estado,
            Clave = ClaveEstadoSolicitud(estado),
            ClaseEstado = ClaseEstadoSolicitud(estado),
            Descripcion = solicitud.Descripcion,
            TieneCaso = caso is not null,
            CodigoCaso = caso is null ? "" : $"CAS-{caso.IdCaso}",
            Profesional = NombreCompleto(
                asignacion?.CedulaEmpleadoNavigation?.CedulaNavigation),
            AsignadoEl = asignacion is null
                ? ""
                : asignacion.FechaAsignacion.ToString("dd MMM yyyy", Cultura),
            AccionesPermitidas = acciones
        };
    }

    // Caso vinculado a la solicitud y su asignación vigente.
    private static (Caso? Caso, Asignacioncaso? Asignacion) CasoDeSolicitud(
        Solicitudacompanamiento solicitud)
    {
        var caso = solicitud.IdCasos.OrderByDescending(c => c.IdCaso).FirstOrDefault();
        var asignacion = caso?.Asignacioncasos
            .OrderByDescending(a => a.IdAsignacion)
            .FirstOrDefault();

        return (caso, asignacion);
    }

    private static string NombreCompleto(Persona? persona)
    {
        return persona is null
            ? ""
            : $"{persona.Nombre} {persona.PrimerApellido} {persona.SegundoApellido}".Trim();
    }

    private static string Resumir(string texto, int maximo)
    {
        string limpio = string.Join(
            ' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        return limpio.Length <= maximo ? limpio : limpio[..maximo].TrimEnd() + "…";
    }

    private static string ClaveEstadoSolicitud(string nombre)
    {
        return nombre switch
        {
            SolicitudBC.EstadoPendiente => "pendiente",
            SolicitudBC.EstadoEnAtencion => "en_atencion",
            SolicitudBC.EstadoAtendida => "atendida",
            _ => "pendiente"
        };
    }

    private static string ClaseEstadoSolicitud(string nombre)
    {
        return ClaveEstadoSolicitud(nombre) switch
        {
            "en_atencion" => "sa-b-atencion",
            "atendida" => "sa-b-atendida",
            _ => "sa-b-pend"
        };
    }
}