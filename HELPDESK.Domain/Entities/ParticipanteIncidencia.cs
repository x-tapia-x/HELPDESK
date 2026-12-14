using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class ParticipanteIncidencia
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string UsuarioId { get; set; } = string.Empty;

    public TipoParticipacion Tipo { get; set; }

    public DateTime FechaIncorporacion { get; set; }

    public DateTime? FechaFin { get; set; }

}