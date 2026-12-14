using System.ComponentModel.DataAnnotations;

namespace HELPDESK.Web.ViewModels;

public class CrearIncidenciaViewModel
{
    [Required(ErrorMessage = "El asunto es obligatorio.")]
    [StringLength(150, ErrorMessage = "El asunto no puede superar los 150 caracteres.")]
    [Display(Name = "Asunto")]
    public string Asunto { get; set; } = string.Empty;

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(4000, ErrorMessage = "La descripción no puede superar los 4000 caracteres.")]
    [Display(Name = "Descripción del problema")]
    public string Descripcion { get; set; } = string.Empty;
}