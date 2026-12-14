using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class Incidencia
{
    public int Id { get; set; }

    public string Numero { get; set; } = string.Empty;

    public string Asunto { get; set; } = string.Empty;

    public string Descripcion { get; set; } = string.Empty;

    public string SolicitanteId { get; set; } = string.Empty;
    public int? CategoriaId { get; set; }

    public EstadoIncidencia Estado { get; set; } = EstadoIncidencia.Nueva;

    public PrioridadIncidencia Prioridad { get; set; } = PrioridadIncidencia.Normal;

    public DateTime FechaCreacion { get; set; }

    public DateTime FechaActualizacion { get; set; }

    public DateTime? FechaResolucion { get; set; }

    public DateTime? FechaCierre { get; set; }
}