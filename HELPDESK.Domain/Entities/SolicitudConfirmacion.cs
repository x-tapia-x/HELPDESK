using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class SolicitudConfirmacion
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string SolicitadaPorId { get; set; } = string.Empty;

    public EstadoSolicitudConfirmacion Estado { get; set; } =
        EstadoSolicitudConfirmacion.Pendiente;

    public DateTime FechaSolicitud { get; set; }

    public DateTime FechaLimite { get; set; }

    public DateTime? FechaRespuesta { get; set; }
}