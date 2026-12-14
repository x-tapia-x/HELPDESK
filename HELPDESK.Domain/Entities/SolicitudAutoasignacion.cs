using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class SolicitudAutoasignacion
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string TecnicoId { get; set; } = string.Empty;

    public EstadoSolicitudAutoasignacion Estado { get; set; } =
        EstadoSolicitudAutoasignacion.Pendiente;

    public string? ResponsableId { get; set; }

    public DateTime FechaSolicitud { get; set; }

    public DateTime? FechaDecision { get; set; }

    public string? MotivoDecision { get; set; }
}