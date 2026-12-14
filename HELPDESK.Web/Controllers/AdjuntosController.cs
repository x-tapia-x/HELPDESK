using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
namespace HELPDESK.Web.Controllers;
[Authorize]
public sealed class AdjuntosController(IAdjuntoService adjuntos, IIncidenciaService incidencias, AlmacenamientoAdjuntos almacen, ILogger<AdjuntosController> logger) : Controller
{
    private string? Actor => User.FindFirstValue(ClaimTypes.NameIdentifier);
    private IActionResult Volver(int id) => RedirectToAction("Detalles", "Incidencias", new { id }, "adjuntos");
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(AlmacenamientoAdjuntos.MaximoSolicitud)]
    [RequestFormLimits(MultipartBodyLengthLimit = AlmacenamientoAdjuntos.MaximoSolicitud)]
    public async Task<IActionResult> Subir(int incidenciaId, IFormFile? archivo)
    {
        if (!ModelState.IsValid || incidenciaId <= 0) return BadRequest();
        var actor = Actor; if (actor == null) return Challenge();
        if (!await incidencias.PuedeConsultarAsync(incidenciaId, actor)) return Forbid();
        if (archivo == null || archivo.Length == 0 || archivo.Length > almacen.MaxBytes) { TempData["Error"] = "Selecciona un archivo no vacío que respete el límite indicado."; return Volver(incidenciaId); }
        try { await using var stream = archivo.OpenReadStream(); await adjuntos.SubirAsync(incidenciaId, actor, archivo.FileName, stream, HttpContext.RequestAborted); TempData["Mensaje"] = "Archivo adjuntado correctamente."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        catch (Exception ex) when (ex is IOException or DbUpdateException) { logger.LogError(ex, "No se pudo completar la subida."); TempData["Error"] = "No se pudo guardar el archivo. Consulta con administración."; }
        return Volver(incidenciaId);
    }
    [HttpGet]
    public async Task<IActionResult> Descargar(int incidenciaId, int id)
    {
        if (!ModelState.IsValid || incidenciaId <= 0 || id <= 0) return BadRequest(); var actor = Actor; if (actor == null) return Challenge();
        try { var archivo = await adjuntos.DescargarAsync(incidenciaId, id, actor); if (archivo == null) return NotFound("Archivo no disponible."); Response.Headers["X-Content-Type-Options"] = "nosniff"; Response.Headers["Cache-Control"] = "no-store"; return File(archivo.Contenido, "application/octet-stream", archivo.NombreArchivo); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException) { return NotFound("Archivo no disponible."); }
        catch (Exception ex) when (ex is IOException or DbUpdateException) { logger.LogError(ex, "No se pudo preparar la descarga."); return StatusCode(503, "Descarga temporalmente no disponible."); }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Eliminar(int incidenciaId, int id)
    {
        if (!ModelState.IsValid || incidenciaId <= 0 || id <= 0) return BadRequest(); var actor = Actor; if (actor == null) return Challenge();
        try { var resultado = await adjuntos.EliminarAsync(incidenciaId, id, actor); TempData["Mensaje"] = resultado.ArchivoAusente ? "Se retiró el registro del archivo que ya no estaba disponible." : "Adjunto eliminado correctamente."; if (resultado.LimpiezaPendiente) TempData["Error"] = "El adjunto ya no está disponible. Queda una limpieza física pendiente de administración."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        catch (Exception ex) when (ex is IOException or DbUpdateException) { logger.LogError(ex, "No se pudo completar la eliminación."); TempData["Error"] = "No se pudo confirmar la eliminación. Consulta con administración."; }
        return Volver(incidenciaId);
    }
}
