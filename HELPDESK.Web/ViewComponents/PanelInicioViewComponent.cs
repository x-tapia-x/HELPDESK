using System.Security.Claims;
using HELPDESK.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HELPDESK.Web.ViewComponents;

public sealed class PanelInicioViewComponent(IIncidenciaService incidencias) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var id = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) return View("NoDisponible");
        try { return View(await incidencias.ConsultarPanelAsync(id)); }
        catch (UnauthorizedAccessException) { return View("NoDisponible"); }
    }
}
