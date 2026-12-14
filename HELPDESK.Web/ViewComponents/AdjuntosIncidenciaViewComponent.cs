using HELPDESK.Application.Interfaces;
using HELPDESK.Application.Models;
using HELPDESK.Infrastructure.Services;
using HELPDESK.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
namespace HELPDESK.Web.ViewComponents;
public sealed record AdjuntosIncidenciaModelo(int IncidenciaId, long MaxBytes, List<AdjuntoInfo> Adjuntos, Dictionary<string, string> Autores);
public sealed class AdjuntosIncidenciaViewComponent(IAdjuntoService adjuntos, AlmacenamientoAdjuntos almacen, UserManager<ApplicationUser> usuarios) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int incidenciaId)
    {
        var actor = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier); if (actor == null) return View("NoDisponible");
        try { var archivos = await adjuntos.ObtenerPorIncidenciaAsync(incidenciaId, actor); var ids = archivos.Select(a => a.UsuarioId).Distinct().ToList(); var autores = ids.Count == 0 ? new Dictionary<string,string>() : await usuarios.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellidos); return View(new AdjuntosIncidenciaModelo(incidenciaId, almacen.MaxBytes, archivos, autores)); }
        catch (UnauthorizedAccessException) { return View("NoDisponible"); }
    }
}
