using HELPDESK.Domain.Enums;

namespace HELPDESK.Application.Models;

// Parámetros GET. Las fechas representan días completos de la zona configurada.
// Los identificadores y las opciones de relación se validan en Infrastructure.
public sealed record FiltroIncidencias
{
    public string Vista { get; init; } = "todas";
    public string? Grupo { get; init; }
    public string? Numero { get; init; }
    public string? Asunto { get; init; }
    public EstadoIncidencia? Estado { get; init; }
    public PrioridadIncidencia? Prioridad { get; init; }
    public int? CategoriaId { get; init; }
    public string? TecnicoId { get; init; }
    public string? SolicitanteId { get; init; }
    public DateOnly? CreacionDesde { get; init; }
    public DateOnly? CreacionHasta { get; init; }
    public DateOnly? ActualizacionDesde { get; init; }
    public DateOnly? ActualizacionHasta { get; init; }
    public string Orden { get; init; } = "actualizacion";
    public int Pagina { get; init; } = 1;
    public int TamanoPagina { get; init; } = 20;
}

public sealed record OpcionConsulta(string Valor, string Nombre);

// Sin descripción, comentarios, adjuntos, correos ni motivos de historial.
public sealed class FilaIncidencia
{
    public int Id { get; init; }
    public string Numero { get; init; } = "";
    public string Asunto { get; init; } = "";
    public EstadoIncidencia Estado { get; init; }
    public PrioridadIncidencia Prioridad { get; init; }
    public DateTime FechaCreacion { get; init; }
    public DateTime FechaActualizacion { get; init; }
    public int? CategoriaId { get; init; }
    public string? CategoriaNombre { get; init; }
    public string SolicitanteId { get; init; } = "";
    public string? TecnicoId { get; init; }
    public string SolicitanteNombre { get; set; } = "Usuario";
    public string? TecnicoNombre { get; set; }
    public bool EsSolicitante { get; init; }
    public bool EsCopia { get; init; }
    public bool EsAsignada { get; init; }
    public bool EsColaborador { get; init; }
    public bool ConfirmacionPendiente { get; init; }
}

public sealed record PerfilIncidencias(bool Administrador, bool Responsable, bool Tecnico)
{
    public bool Gestor => Administrador || Responsable;
    // Prioridad para cuentas con varios roles; el listado mantiene todas sus vistas autorizadas.
    public string Nombre => Administrador ? "Administrador" : Responsable ? "Responsable" : Tecnico ? "Técnico" : "Empleado";
    public string VistaPanel => Gestor ? "todas" : Tecnico ? "trabajo" : "propias";
    public IReadOnlyList<OpcionConsulta> Vistas()
    {
        var opciones = new List<OpcionConsulta>
        {
            new("todas", Gestor ? "Todas las incidencias" : Tecnico ? "Incidencias accesibles" : "Mis incidencias"),
            new("propias", "Mis solicitudes"), new("copia", "En copia")
        };
        if (Tecnico) { opciones.Add(new("asignadas", "Asignadas a mí")); opciones.Add(new("colaboraciones", "Mis colaboraciones")); opciones.Add(new("trabajo", "Mi trabajo técnico")); }
        if (Gestor) opciones.Add(new("pendientes", "Pendientes de asignación"));
        return opciones;
    }
}

public sealed record PaginaIncidencias(
    IReadOnlyList<FilaIncidencia> Filas, int Total, FiltroIncidencias Filtro, PerfilIncidencias Perfil,
    IReadOnlyList<OpcionConsulta> Categorias, IReadOnlyList<OpcionConsulta> Tecnicos,
    IReadOnlyList<OpcionConsulta> Solicitantes)
{
    public int Pagina => Filtro.Pagina;
    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling((double)Total / Filtro.TamanoPagina));
}

public sealed record IndicadorIncidencias(string Titulo, int Total, FiltroIncidencias Filtro);
public sealed record ConteoEstado(EstadoIncidencia Estado, int Total);
public sealed record ConteoPrioridad(PrioridadIncidencia Prioridad, int Total);
public sealed record CargaTecnico(string Id, string Nombre, bool Activo, int Total);
public sealed record ActividadPanel(int IncidenciaId, string Numero, string Accion, DateTime Fecha);
public sealed record EvolucionDia(DateOnly DiaUtc, int Creadas, int Cierres);

public sealed class PanelIncidencias
{
    public required PerfilIncidencias Perfil { get; init; }
    public List<IndicadorIncidencias> Indicadores { get; init; } = [];
    public List<ConteoEstado> Estados { get; init; } = [];
    public List<ConteoPrioridad> Prioridades { get; init; } = [];
    public List<FilaIncidencia> Recientes { get; init; } = [];
    public List<FilaIncidencia> Atencion { get; init; } = [];
    public List<FilaIncidencia> Pendientes { get; init; } = [];
    public List<FilaIncidencia> UltimasAsignadas { get; init; } = [];
    public List<CargaTecnico> Cargas { get; init; } = [];
    public List<ActividadPanel> Actividad { get; init; } = [];
    public List<EvolucionDia> Evolucion { get; init; } = [];
    public int? UsuariosActivos { get; init; }
    public int? TecnicosActivos { get; init; }
    public int ConfirmacionesPropias { get; init; }
}
