using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Autenticacion;
using Proyecto.Models;
using Proyecto.ViewModels;

namespace Proyecto.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("comunicacion")]
public sealed class ComunicacionController(ApplicationDbContext db) : Controller
{
    private const int LimiteMensaje = 2000;

    [HttpGet("{idCaso:int?}")]
    public async Task<IActionResult> Index(int? idCaso, CancellationToken cancellationToken)
    {
        if (!Identificar(out int cedula, out bool personal))
            return Forbid();

        var casos = await Resumen(CasosDisponibles(cedula, personal), personal).ToListAsync(cancellationToken);
        var caso = idCaso is int id ? casos.Find(c => c.Id == id) : casos.FirstOrDefault();
        if (idCaso.HasValue && caso is null)
            return NotFound();

        var mensajes = new List<MensajeComunicacion>();
        if (caso is not null)
        {
            // Se vuelve a filtrar por la asignación en la misma consulta que lee el contenido.
            var conversaciones = db.Conversacionprofesionals
                .Where(c => c.IdCaso == caso.Id && c.IdEstadoActivoNavigation.Nombre == "Activo"
                    && CasosDisponibles(cedula, personal).Any(a => a.IdCaso == c.IdCaso));

            mensajes = await db.Mensajeusuarioprofesionals
                .Where(m => conversaciones.Any(c => c.IdConversacionProfesional == m.IdConversacionProfesional))
                .Select(m => new { Id = m.IdMensajeUsuario, Personal = false, m.Contenido, Fecha = m.FechaEnvio })
                .Concat(db.Mensajeempleadoprofesionals
                    .Where(m => conversaciones.Any(c => c.IdConversacionProfesional == m.IdConversacionProfesional))
                    .Select(m => new { Id = m.IdMensajeEmpleado, Personal = true, m.Contenido, Fecha = m.FechaEnvio }))
                .OrderBy(m => m.Fecha).ThenBy(m => m.Id).ThenBy(m => m.Personal)
                .Select(m => new MensajeComunicacion(m.Id, m.Personal, m.Contenido, m.Fecha))
                .ToListAsync(cancellationToken);
        }

        return View(new ComunicacionViewModel(casos, caso, mensajes, personal));
    }

    [HttpPost("{idCaso:int}/enviar")]
    public async Task<IActionResult> Enviar(int idCaso, string? contenido, CancellationToken cancellationToken)
    {
        if (!Identificar(out int cedula, out bool personal))
            return Forbid();

        await using var transaccion = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        // Serializa la apertura y el envío para un mismo caso.
        bool existe = await db.Casos.FromSql($"""
            SELECT * FROM dbo.caso WITH (UPDLOCK, HOLDLOCK) WHERE id_caso = {idCaso}
            """).AnyAsync(cancellationToken);
        if (!existe)
            return NotFound();

        var caso = await CasosDisponibles(cedula, personal)
            .Where(c => c.IdCaso == idCaso)
            .Select(c => new { Cerrado = c.IdEstadoCasoNavigation.Nombre == "Cerrado" })
            .SingleOrDefaultAsync(cancellationToken);
        if (caso is null)
            return NotFound();

        contenido = contenido?.Trim();
        if (caso.Cerrado || string.IsNullOrEmpty(contenido) || contenido.Length > LimiteMensaje)
        {
            TempData["ErrorComunicacion"] = caso.Cerrado
                ? "El caso está cerrado."
                : "Escribe un mensaje de entre 1 y 2000 caracteres.";
            return RedirectToAction(nameof(Index), new { idCaso });
        }

        int? conversacion = await db.Conversacionprofesionals
            .Where(c => c.IdCaso == idCaso && c.IdEstadoActivoNavigation.Nombre == "Activo")
            .OrderByDescending(c => c.IdConversacionProfesional)
            .Select(c => (int?)c.IdConversacionProfesional)
            .FirstOrDefaultAsync(cancellationToken);
        if (conversacion is null)
        {
            conversacion = await db.Database.SqlQuery<int>($"""
                SELECT ISNULL(MAX(id_conversacion_profesional), 0) + 1 AS [Value]
                FROM dbo.conversacionprofesional WITH (UPDLOCK, HOLDLOCK)
                """).SingleAsync(cancellationToken);
            await db.Database.ExecuteSqlAsync($"""
                INSERT dbo.conversacionprofesional (id_conversacion_profesional, id_caso, fecha_inicio, id_estado_activo)
                SELECT {conversacion.Value}, {idCaso}, SYSUTCDATETIME(), id_estado_activo
                FROM dbo.estadoactivo WHERE nombre = N'Activo'
                """, cancellationToken);
        }

        if (personal)
            await db.Database.ExecuteSqlAsync($"""
                INSERT dbo.mensajeempleadoprofesional (id_mensaje_empleado, id_conversacion_profesional, cedula_empleado, contenido, fecha_envio)
                SELECT ISNULL(MAX(id_mensaje_empleado), 0) + 1, {conversacion.Value}, {cedula}, {contenido}, SYSUTCDATETIME()
                FROM dbo.mensajeempleadoprofesional WITH (UPDLOCK, HOLDLOCK)
                """, cancellationToken);
        else
            await db.Database.ExecuteSqlAsync($"""
                INSERT dbo.mensajeusuarioprofesional (id_mensaje_usuario, id_conversacion_profesional, cedula_usuario, contenido, fecha_envio)
                SELECT ISNULL(MAX(id_mensaje_usuario), 0) + 1, {conversacion.Value}, {cedula}, {contenido}, SYSUTCDATETIME()
                FROM dbo.mensajeusuarioprofesional WITH (UPDLOCK, HOLDLOCK)
                """, cancellationToken);

        await transaccion.CommitAsync(cancellationToken);
        return RedirectToAction(nameof(Index), new { idCaso });
    }

    private bool Identificar(out int cedula, out bool personal)
    {
        personal = User.FindFirstValue(Cuentas.Tipo) == "empleado" && User.IsInRole(Cuentas.Personal);
        bool usuario = User.FindFirstValue(Cuentas.Tipo) == "usuario" && User.IsInRole(Cuentas.RolUsuario);
        return int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out cedula) && (personal || usuario);
    }

    private IQueryable<Caso> CasosDisponibles(int cedula, bool personal) =>
        from caso in db.Casos.AsNoTracking()
        where caso.IdEstadoActivoNavigation.Nombre == "Activo"
        let asignado = caso.Asignacioncasos
            .Where(a => a.IdEstadoAsignacionNavigation.Nombre == "Activa")
            .OrderByDescending(a => a.IdAsignacion).FirstOrDefault()
        where asignado != null && asignado.CedulaEmpleadoNavigation.IdEstadoActivoNavigation.Nombre == "Activo"
            && (personal ? asignado.CedulaEmpleado == cedula : caso.CedulaUsuario == cedula)
        select caso;

    private static IQueryable<CasoComunicacion> Resumen(IQueryable<Caso> casos, bool personal) =>
        from caso in casos
        let persona = personal
            ? caso.CedulaUsuarioNavigation.CedulaNavigation
            : caso.Asignacioncasos.Where(a => a.IdEstadoAsignacionNavigation.Nombre == "Activa")
                .OrderByDescending(a => a.IdAsignacion)
                .Select(a => a.CedulaEmpleadoNavigation.CedulaNavigation).FirstOrDefault()!
        orderby caso.IdCaso descending
        select new CasoComunicacion(caso.IdCaso, persona.Nombre + " " + persona.PrimerApellido,
            caso.IdEstadoCasoNavigation.Nombre == "Cerrado");
}
