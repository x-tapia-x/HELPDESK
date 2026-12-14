using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class HistorialEstado
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public EstadoIncidencia? EstadoAnterior { get; set; }

    public EstadoIncidencia EstadoNuevo { get; set; }

    public string? UsuarioId { get; set; }

    public string? Motivo { get; set; }

    public DateTime FechaCambio { get; set; }
}