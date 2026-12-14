
namespace HELPDESK.Web.ViewModels;

public class UsuarioListadoViewModel
{
    public string Id { get; set; } = string.Empty;

    public string NombreCompleto { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public List<string> Roles { get; set; } = new();

    public bool Activo { get; set; }

    public DateTime FechaAlta { get; set; }
}
