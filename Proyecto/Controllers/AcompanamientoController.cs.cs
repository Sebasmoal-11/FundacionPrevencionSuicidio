using System.Globalization;
using System.Security.Claims;
using FundacionPrevencion.BC;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Models;
using Proyecto.ViewModels;

namespace Proyecto.Controllers;

// Solicitudes de acompañamiento desde el espacio del usuario.
// Solo cuentas de tipo "usuario" (política CuentaUsuario); el personal no entra aquí.
[Authorize(Policy = "CuentaUsuario")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AcompanamientoController(SolicitudBC solicitudBC) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-ES");

    // La cédula SIEMPRE sale de la identidad autenticada, nunca del cliente.
    private bool TryCedulaUsuario(out int cedula)
    {
        return int.TryParse(
                   User.FindFirstValue(ClaimTypes.NameIdentifier), out cedula)
               && cedula > 0;
    }



    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        if (!TryCedulaUsuario(out int cedula))
            return Unauthorized(new { mensaje = "No se pudo identificar al usuario." });

        try
        {
            var solicitudes = await solicitudBC.ListarDeUsuario(cedula);
            return Json(solicitudes.Select(Mapear).ToList());
        }
        catch (Exception)
        {
            return StatusCode(
                500, new { mensaje = "No se pudieron cargar tus solicitudes. Intenta nuevamente." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Detalle(int idSolicitud)
    {
        if (!TryCedulaUsuario(out int cedula))
            return Unauthorized(new { mensaje = "No se pudo identificar al usuario." });

        try
        {
            // Se filtra por id de solicitud Y cédula del usuario autenticado.
            var solicitud = await solicitudBC.ObtenerDeUsuario(idSolicitud, cedula);

            // Misma respuesta si no existe o si pertenece a otra persona.
            if (solicitud is null)
                return NotFound(new { mensaje = "La solicitud no existe." });

            return Json(Mapear(solicitud));
        }
        catch (Exception)
        {
            return StatusCode(
                500, new { mensaje = "No se pudo consultar la solicitud." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Crear(string? descripcion)
    {
        if (!TryCedulaUsuario(out int cedula))
            return Unauthorized(new { mensaje = "No se pudo identificar al usuario." });

        try
        {
            var (idSolicitud, error) = await solicitudBC.Registrar(cedula, descripcion);

            if (error is not null)
                return BadRequest(new { mensaje = error });

            return Json(new
            {
                idSolicitud,
                codigo = $"SOL-{idSolicitud}",
                mensaje = "Tu solicitud fue registrada correctamente."
            });
        }
        catch (Exception)
        {
            return StatusCode(
                500, new { mensaje = "No se pudo registrar tu solicitud. Intenta nuevamente." });
        }
    }

    private static SolicitudUsuarioViewModel Mapear(Solicitudacompanamiento solicitud)
    {
        // Mismo criterio que el módulo del personal: último caso y su última asignación.
        var asignacion = solicitud.IdCasos
            .OrderByDescending(c => c.IdCaso)
            .FirstOrDefault()
            ?.Asignacioncasos
            .OrderByDescending(a => a.IdAsignacion)
            .FirstOrDefault();

        var profesional = asignacion?.CedulaEmpleadoNavigation?.CedulaNavigation;
        string estado = solicitud.IdEstadoSolicitudNavigation.Nombre;

        return new SolicitudUsuarioViewModel
        {
            IdSolicitud = solicitud.IdSolicitud,
            Codigo = $"SOL-{solicitud.IdSolicitud}",
            Fecha = solicitud.FechaSolicitud
                .ToString("dd 'de' MMMM 'de' yyyy, HH:mm", Cultura),
            Descripcion = solicitud.Descripcion,
            Estado = estado,
            Clave = ClaveEstado(estado),
            TieneProfesional = profesional is not null,
            // Solo nombre y la inicial del primer apellido.
            Profesional = profesional is null
                ? ""
                : $"{profesional.Nombre.Trim()} {Inicial(profesional.PrimerApellido)}".Trim(),
            AsignadoEl = asignacion is null
                ? ""
                : asignacion.FechaAsignacion.ToString("dd MMM yyyy", Cultura)
        };
    }

    private static string Inicial(string? texto)
    {
        return string.IsNullOrWhiteSpace(texto) ? "" : $"{texto.Trim()[0]}.";
    }

    private static string ClaveEstado(string nombre)
    {
        return nombre switch
        {
            SolicitudBC.EstadoPendiente => "pendiente",
            SolicitudBC.EstadoEnAtencion => "en-atencion",
            SolicitudBC.EstadoAtendida => "atendida",
            _ => "otro"
        };
    }
}