using System.ComponentModel.DataAnnotations;

namespace HELPDESK.Web.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Introduce tu correo electrónico.")]
    [EmailAddress(ErrorMessage = "Introduce un correo válido.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Introduce tu contraseña.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Mantener la sesión iniciada")]
    public bool Recordarme { get; set; }
}