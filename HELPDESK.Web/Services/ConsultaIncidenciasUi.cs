using System.Globalization;
using HELPDESK.Application.Models;
using HELPDESK.Domain.Enums;

namespace HELPDESK.Web.Services;

public static class ConsultaIncidenciasUi
{
    public static readonly IReadOnlyList<OpcionConsulta> Grupos = new[]
    {
        new OpcionConsulta("abiertas", "Abiertas (sin resolver)"),
        new OpcionConsulta("altas", "Prioridad alta o crítica"),
        new OpcionConsulta("confirmacion", "Confirmación pendiente vigente"),
        new OpcionConsulta("sinconfirmacion", "Resueltas sin confirmación vigente"),
        new OpcionConsulta("sinactividad", "Sin actualización de gestión (7 días)"),
        new OpcionConsulta("cerradasrecientes", "Cerradas en los últimos 30 días"),
        new OpcionConsulta("atencion", "Requieren atención")
    };
    public static string Estado(EstadoIncidencia estado) => estado switch
    {
        EstadoIncidencia.PendienteAsignacion => "Pendiente de asignación",
        EstadoIncidencia.EnProgreso => "En progreso",
        EstadoIncidencia.EnEspera => "En espera",
        _ => estado.ToString()
    };
    public static string Prioridad(PrioridadIncidencia prioridad) => prioridad == PrioridadIncidencia.Critica ? "Crítica" : prioridad.ToString();
    public static string? Fecha(DateOnly? fecha) => fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // Utilizado tanto por las tarjetas como por los enlaces de paginación.
    // No usa los parámetros GET sin validar del navegador.
    public static Dictionary<string, string> Ruta(FiltroIncidencias f, int? pagina = null)
    {
        var valores = new Dictionary<string, string>
        {
            ["vista"] = f.Vista, ["orden"] = f.Orden,
            ["pagina"] = (pagina ?? f.Pagina).ToString(CultureInfo.InvariantCulture),
            ["tamanoPagina"] = f.TamanoPagina.ToString(CultureInfo.InvariantCulture)
        };
        void Agregar(string clave, string? valor) { if (!string.IsNullOrEmpty(valor)) valores[clave] = valor; }
        Agregar("grupo", f.Grupo); Agregar("numero", f.Numero); Agregar("asunto", f.Asunto);
        Agregar("estado", f.Estado?.ToString()); Agregar("prioridad", f.Prioridad?.ToString());
        Agregar("categoriaId", f.CategoriaId?.ToString(CultureInfo.InvariantCulture));
        Agregar("tecnicoId", f.TecnicoId); Agregar("solicitanteId", f.SolicitanteId);
        Agregar("creacionDesde", Fecha(f.CreacionDesde)); Agregar("creacionHasta", Fecha(f.CreacionHasta));
        Agregar("actualizacionDesde", Fecha(f.ActualizacionDesde)); Agregar("actualizacionHasta", Fecha(f.ActualizacionHasta));
        return valores;
    }
}
