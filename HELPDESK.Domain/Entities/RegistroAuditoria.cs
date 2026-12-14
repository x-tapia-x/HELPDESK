
namespace HELPDESK.Domain.Entities;

public class RegistroAuditoria
{
    public int Id { get; set; }

    public string? UsuarioId { get; set; }

    public string Accion { get; set; } = string.Empty;

    public string ElementoAfectado { get; set; } = string.Empty;

    public string IdentificadorElemento { get; set; } = string.Empty;

    public string? Detalles { get; set; }

    public DateTime FechaAccion { get; set; }
}
