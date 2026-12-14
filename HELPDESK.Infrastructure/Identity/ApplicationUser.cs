using Microsoft.AspNetCore.Identity;

namespace HELPDESK.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string Nombre { get; set; } = string.Empty;

    public string Apellidos { get; set; } = string.Empty;

    public DateTime FechaAlta { get; set; }

    public bool Activo { get; set; } = true;
}