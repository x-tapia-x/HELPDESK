namespace HELPDESK.Domain.Entities;

public class Adjunto
{
    public int Id { get; set; }

    public int IncidenciaId { get; set; }

    public string UsuarioId { get; set; } = string.Empty;

    public string NombreArchivo { get; set; } = string.Empty;

    public string RutaAlmacenamiento { get; set; } = string.Empty;

    public string TipoContenido { get; set; } = string.Empty;

    public long Tamano { get; set; }

    public DateTime FechaSubida { get; set; }
}