using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
namespace HELPDESK.Web.Controllers;
[Authorize(Roles = "Administrador")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditoriaController(IRegistroAuditoriaService auditoria) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? usuario, string? accion, string? entidad, DateOnly? desde, DateOnly? hasta, int pagina = 1, int tamanoPagina = 25)
    {
        if (!ModelState.IsValid) return BadRequest("Filtros de auditoría no válidos."); var actor = User.FindFirstValue(ClaimTypes.NameIdentifier); if (actor == null) return Challenge();
        try { return View(await auditoria.ConsultarAsync(actor, new FiltroAuditoria(usuario, accion, entidad, desde, hasta, pagina, tamanoPagina))); }
        catch (UnauthorizedAccessException) { return Forbid(); } catch (OperacionIncidenciaException ex) { return BadRequest(ex.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Detalles(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest(); var actor = User.FindFirstValue(ClaimTypes.NameIdentifier); if (actor == null) return Challenge();
        try { var registro = await auditoria.ObtenerAsync(actor, id); return registro == null ? NotFound() : View(registro); } catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
