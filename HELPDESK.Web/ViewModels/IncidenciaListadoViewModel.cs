using HELPDESK.Domain.Enums;

namespace HELPDESK.Web.ViewModels;

public class IncidenciaListadoViewModel
{
    public int Id { get; set; }

    public string Numero { get; set; } = string.Empty;

    public string Asunto { get; set; } = string.Empty;

    public EstadoIncidencia Estado { get; set; }

    public PrioridadIncidencia Prioridad { get; set; }

    public string SolicitanteNombre { get; set; } = string.Empty;
    public string? TecnicoNombre { get; set; }
    public DateTime FechaActualizacion { get; set; }

    public bool EsSolicitante { get; set; }
    public bool EsCopia { get; set; }
    public bool EsAsignada { get; set; }
    public bool EsColaborador { get; set; }

    public DateTime FechaCreacion { get; set; }
}