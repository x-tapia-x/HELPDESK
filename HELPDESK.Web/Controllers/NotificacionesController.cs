using System.Security.Claims;
using HELPDESK.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HELPDESK.Web.Controllers;

[Authorize]
public class NotificacionesController(INotificacionService notificaciones) : Controller
{
    private string? Actor => User.FindFirstValue(ClaimTypes.NameIdentifier);
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (Actor is not string actor) return Challenge();
        try { return View(await notificaciones.ObtenerDelUsuarioAsync(actor)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Leer(int id)
    {
        if (!ModelState.IsValid) return BadRequest();
        if (Actor is not string actor) return Challenge();
        try { await notificaciones.MarcarComoLeidaAsync(id, actor); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Index));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LeerTodas()
    {
        if (Actor is not string actor) return Challenge();
        try { await notificaciones.MarcarTodasComoLeidasAsync(actor); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Index));
    }
}
