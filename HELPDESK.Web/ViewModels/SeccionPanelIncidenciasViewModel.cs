using HELPDESK.Application.Models;

namespace HELPDESK.Web.ViewModels;

public sealed record SeccionPanelIncidenciasViewModel(string Titulo, string Descripcion, IReadOnlyList<FilaIncidencia> Filas, FiltroIncidencias Filtro);
