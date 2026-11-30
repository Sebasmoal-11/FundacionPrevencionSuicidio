using FundacionPrevencion.BW.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Proyecto.Models;

namespace Proyecto.Controllers;

[ApiController]
[AllowAnonymous]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Chatbot/visitante")]
public sealed class ChatbotVisitanteController(
    GeminiService gemini, AnalisisRiesgoService analisis, ILogger<ChatbotVisitanteController> logger) : ControllerBase
{
    private const int LimiteMensaje = 1000;
    private const int LimiteRespuesta = 1800;
    private const int LimiteTurnos = 4;

    [HttpPost("mensaje")]
    [EnableRateLimiting("chatbot-visitante")]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> Enviar(SolicitudVisitante solicitud, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
            return StatusCode(403);

        var mensaje = solicitud.Mensaje?.Trim();
        if (string.IsNullOrEmpty(mensaje) || mensaje.Length > LimiteMensaje
            || solicitud.Turnos is null || solicitud.Turnos.Count > LimiteTurnos
            || solicitud.Turnos.Any(t => t is null
                || string.IsNullOrWhiteSpace(t.Mensaje) || t.Mensaje.Length > LimiteMensaje
                || string.IsNullOrWhiteSpace(t.Respuesta) || t.Respuesta.Length > LimiteRespuesta))
        {
            return BadRequest(new { mensaje = "Escribe un mensaje válido de hasta 1000 caracteres." });
        }

        var historial = new List<Mensajechatbot>();
        foreach (var turno in solicitud.Turnos)
        {
            historial.Add(new Mensajechatbot { IdTipoEmisor = 1, Contenido = turno.Mensaje! });
            historial.Add(new Mensajechatbot { IdTipoEmisor = 2, Contenido = turno.Respuesta! });
        }
        historial.Add(new Mensajechatbot { IdTipoEmisor = 1, Contenido = mensaje });

        using var espera = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        espera.CancelAfter(TimeSpan.FromSeconds(25));
        var evaluarRiesgo = DetectarPeligroInmediato(mensaje, espera.Token);
        try
        {
            var enviar = gemini.EnviarMensaje(historial, espera.Token, usarModeloRapido: true);
            return Ok(new { respuesta = await enviar, mostrarRecursos = await evaluarRiesgo });
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            logger.LogWarning("El servicio de orientación para visitantes falló. Tipo: {TipoError}", ex.GetType().Name);
            return StatusCode(502, new
            {
                mensaje = "El asistente no está disponible en este momento.",
                mostrarRecursos = await evaluarRiesgo
            });
        }
    }

    private async Task<bool> DetectarPeligroInmediato(string mensaje, CancellationToken cancellationToken)
    {
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        espera.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var resultado = await analisis.AnalizarMensaje(mensaje, espera.Token, usarModeloRapido: true);
            return resultado.PosiblePeligroInmediato;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException
            or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning("El análisis de orientación no respondió. Tipo: {TipoError}", ex.GetType().Name);
            return false;
        }
    }

    public sealed record SolicitudVisitante(string? Mensaje, List<TurnoVisitante>? Turnos);
    public sealed record TurnoVisitante(string? Mensaje, string? Respuesta);
}
