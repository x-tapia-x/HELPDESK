using HELPDESK.Domain.Enums;

namespace HELPDESK.Domain.Entities;

public class Comentario
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string UsuarioId { get; set; } = string.Empty;

    public TipoComentario Tipo { get; set; }

    public string Contenido { get; set; } = string.Empty;

    public DateTime FechaCreacion { get; set; }
}