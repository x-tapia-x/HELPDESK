
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HELPDESK.Web.ViewModels;

public class AsignarTecnicoViewModel
{
    public int IncidenciaId { get; set; }

    [BindNever, ValidateNever]
    public string NumeroIncidencia { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public string Asunto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Selecciona un técnico.")]
    [Display(Name = "Técnico asignado")]
    public string TecnicoId { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Motivo de la asignación")]
    public string? Motivo { get; set; }

    [BindNever, ValidateNever]
    public List<SelectListItem> TecnicosDisponibles { get; set; } = new();
}
