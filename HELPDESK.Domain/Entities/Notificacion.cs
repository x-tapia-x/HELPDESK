using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class Notificacion
{
    public int Id { get; set; }

    public string UsuarioId { get; set; } = string.Empty;

    public int? IncidenciaId { get; set; }

    public string Titulo { get; set; } = string.Empty;

    public string Mensaje { get; set; } = string.Empty;

    public TipoNotificacion Tipo { get; set; }

    public DateTime FechaCreacion { get; set; }

    public DateTime? FechaLectura { get; set; }
}