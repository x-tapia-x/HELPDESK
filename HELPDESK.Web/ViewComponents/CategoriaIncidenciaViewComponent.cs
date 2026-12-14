using HELPDESK.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HELPDESK.Web.ViewComponents;

// Consulta de referencia, únicamente desde la vista de una incidencia ya autorizada.
// No expone un endpoint ni permite acceder a incidencias o cambiar su categoría.
public sealed class CategoriaIncidenciaViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int? categoriaId)
    {
        var nombre = categoriaId.HasValue
            ? await db.Categorias.AsNoTracking().Where(c => c.Id == categoriaId.Value)
                .Select(c => c.Nombre).SingleOrDefaultAsync()
            : null;
        return View("Default", (object)(nombre ?? (categoriaId.HasValue ? "Categoría no disponible" : "Sin categoría asignada")));
    }
}
