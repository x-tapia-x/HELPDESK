namespace HELPDESK.Domain.Entities;

public class HistorialAsignacion
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string? TecnicoAnteriorId { get; set; }

    public string TecnicoNuevoId { get; set; } = string.Empty;

    public string ResponsableId { get; set; } = string.Empty;

    public string? Motivo { get; set; }

    public DateTime FechaAsignacion { get; set; }
}