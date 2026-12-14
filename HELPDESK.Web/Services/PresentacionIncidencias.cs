using HELPDESK.Application.Models;
using HELPDESK.Domain.Enums;
using HELPDESK.Web.ViewModels;
using System.Security.Claims;

namespace HELPDESK.Web.Services;

/// <summary>Etiquetas de navegación y utilidades de presentación.
/// Las consultas y la autorización real se ejecutan en IIncidenciaService.</summary>
public static class PresentacionIncidencias
{
    public static bool EsGestor(ClaimsPrincipal usuario) =>
        usuario.IsInRole("Administrador") || usuario.IsInRole("Responsable");

    public static string TituloGeneral(ClaimsPrincipal usuario) => EsGestor(usuario)
        ? "Todas las incidencias" : usuario.IsInRole("Tecnico") ? "Incidencias accesibles" : "Mis incidencias";

    public static IReadOnlyList<(string Clave, string Titulo)> Vistas(ClaimsPrincipal usuario) =>
        new PerfilIncidencias(usuario.IsInRole("Administrador"), usuario.IsInRole("Responsable"), usuario.IsInRole("Tecnico"))
            .Vistas().Select(v => (v.Valor, v.Nombre)).ToArray();

    public static string VistaActual(ClaimsPrincipal usuario, string? solicitada) =>
        Vistas(usuario).Any(v => v.Clave == solicitada) ? solicitada! : "todas";

    // Estas condiciones solo organizan las filas ya autorizadas: no conceden acceso.
    public static IEnumerable<IncidenciaListadoViewModel> Filtrar(
        IEnumerable<IncidenciaListadoViewModel> filas, string vista) => vista switch
    {
        "propias" => filas.Where(i => i.EsSolicitante),
        "copia" => filas.Where(i => i.EsCopia),
        "asignadas" => filas.Where(i => i.EsAsignada),
        "colaboraciones" => filas.Where(i => i.EsColaborador),
        "trabajo" => filas.Where(i => i.EsAsignada || i.EsColaborador),
        "pendientes" => filas.Where(i => i.Estado is EstadoIncidencia.Nueva or EstadoIncidencia.PendienteAsignacion),
        _ => filas
    };

    public static bool Abierta(IncidenciaListadoViewModel i) =>
        i.Estado is not (EstadoIncidencia.Resuelta or EstadoIncidencia.Cerrada);
}
