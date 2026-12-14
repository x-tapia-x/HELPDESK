using HELPDESK.Application.Models;
using HELPDESK.Application.Exceptions;
using HELPDESK.Domain.Enums;

using HELPDESK.Application.Interfaces;
using HELPDESK.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using HELPDESK.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HELPDESK.Web.Controllers;

[Authorize]
public class IncidenciasController : Controller
{
    private readonly IIncidenciaService _incidenciaService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IComentarioService _comentarios;

    public IncidenciasController(
     IIncidenciaService incidenciaService,
     UserManager<ApplicationUser> userManager, IComentarioService comentarios)
    {
        _incidenciaService = incidenciaService;
        _userManager = userManager;
        _comentarios = comentarios;
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? vista = null, string? grupo = null,
        string? numero = null, string? asunto = null, EstadoIncidencia? estado = null,
        PrioridadIncidencia? prioridad = null, int? categoriaId = null, string? tecnicoId = null,
        string? solicitanteId = null, DateOnly? creacionDesde = null, DateOnly? creacionHasta = null,
        DateOnly? actualizacionDesde = null, DateOnly? actualizacionHasta = null,
        string? orden = null, int pagina = 1, int tamanoPagina = 20)
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (usuarioId == null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Los filtros o la paginación no son válidos.");
        try
        {
            var modelo = await _incidenciaService.ConsultarListadoAsync(usuarioId, new FiltroIncidencias
            {
                Vista = vista ?? "todas", Grupo = grupo, Numero = numero, Asunto = asunto,
                Estado = estado, Prioridad = prioridad, CategoriaId = categoriaId,
                TecnicoId = tecnicoId, SolicitanteId = solicitanteId,
                CreacionDesde = creacionDesde, CreacionHasta = creacionHasta,
                ActualizacionDesde = actualizacionDesde, ActualizacionHasta = actualizacionHasta,
                Orden = orden ?? "actualizacion", Pagina = pagina, TamanoPagina = tamanoPagina
            });
            ViewData["VistaIncidencias"] = modelo.Filtro.Vista;
            return View(modelo);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet]
    public IActionResult Crear()
    {
        return View(new CrearIncidenciaViewModel());
    }


    private async Task<List<SelectListItem>> ObtenerTecnicosDisponiblesAsync()
    {
        var usuarios = await _userManager.GetUsersInRoleAsync("Tecnico");

        return usuarios
            .Where(u => u.Activo)
            .OrderBy(u => u.Apellidos)
            .ThenBy(u => u.Nombre)
            .Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.Nombre} {u.Apellidos} ({u.Email})"
            })
            .ToList();
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Responsable")]
    public async Task<IActionResult> Asignar(int id)
    {
        if (!await _incidenciaService.PuedeGestionarAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "")) return Forbid();
        var incidencia = await _incidenciaService.ObtenerPorIdAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");

        if (incidencia == null)
            return NotFound();

        if (incidencia.Estado is EstadoIncidencia.Resuelta or EstadoIncidencia.Cerrada)
        {
            TempData["Error"] = "Reabre la incidencia antes de reasignar.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        var modelo = new AsignarTecnicoViewModel
        {
            IncidenciaId = incidencia.Id,
            NumeroIncidencia = incidencia.Numero,
            Asunto = incidencia.Asunto,
            TecnicosDisponibles = await ObtenerTecnicosDisponiblesAsync()
        };

        if (!modelo.TecnicosDisponibles.Any())
        {
            TempData["Error"] = "No hay técnicos activos disponibles.";
            return RedirectToAction(nameof(Detalles), new { id });
        }

        return View(modelo);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrador,Responsable")]
    public async Task<IActionResult> Asignar(AsignarTecnicoViewModel modelo)
    {
        if (!await _incidenciaService.PuedeGestionarAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "")) return Forbid();
        var incidencia = await _incidenciaService
            .ObtenerPorIdAsync(modelo.IncidenciaId, User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");

        if (incidencia == null)
            return NotFound();

        var tecnico = string.IsNullOrWhiteSpace(modelo.TecnicoId)
            ? null
            : await _userManager.FindByIdAsync(modelo.TecnicoId);

        if (tecnico == null ||
            !tecnico.Activo ||
            !await _userManager.IsInRoleAsync(tecnico, "Tecnico"))
        {
            ModelState.AddModelError(
                nameof(modelo.TecnicoId),
                "El técnico seleccionado no es válido o está inactivo.");
        }

        if (!ModelState.IsValid)
        {
            modelo.NumeroIncidencia = incidencia.Numero;
            modelo.Asunto = incidencia.Asunto;
            modelo.TecnicosDisponibles = await ObtenerTecnicosDisponiblesAsync();

            return View(modelo);
        }

        var responsableId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (responsableId == null)
            return Challenge();

        try { await _incidenciaService.AsignarTecnicoAsync(
            modelo.IncidenciaId,
            modelo.TecnicoId,
            responsableId,
            modelo.Motivo); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Detalles), new { id = modelo.IncidenciaId }); }

        TempData["Mensaje"] = "La incidencia se ha asignado correctamente.";

        return RedirectToAction(nameof(Detalles), new
        {
            id = modelo.IncidenciaId
        });
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(
        CrearIncidenciaViewModel modelo)
    {
        if (!ModelState.IsValid)
            return View(modelo);

        var usuarioId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (usuarioId == null)
            return Challenge();

        try { await _incidenciaService.CrearAsync(
            modelo.Asunto,
            modelo.Descripcion,
            usuarioId); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { ModelState.AddModelError("", ex.Message); return View(modelo); }

        TempData["Mensaje"] =
            "La incidencia se ha registrado correctamente.";

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Detalles(int id)
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (usuarioId == null) return Challenge();
        var incidencia = await _incidenciaService.ObtenerPorIdAsync(id, usuarioId);
        if (incidencia == null) return Forbid();

        // Recuperamos el técnico asignado actualmente.
        string? tecnicoId;
        try { tecnicoId = await _incidenciaService.ObtenerTecnicoAsignadoIdAsync(id, usuarioId); }
        catch (UnauthorizedAccessException) { return Forbid(); }

        ApplicationUser? tecnico = null;

        if (!string.IsNullOrEmpty(tecnicoId))
        {
            tecnico = await _userManager.FindByIdAsync(tecnicoId);
        }

        var modelo = new DetalleIncidenciaViewModel
        {
            Id = incidencia.Id,
            Numero = incidencia.Numero,
            Asunto = incidencia.Asunto,
            Descripcion = incidencia.Descripcion,
            CategoriaId = incidencia.CategoriaId,
            Estado = incidencia.Estado,
            Prioridad = incidencia.Prioridad,
            FechaCreacion = incidencia.FechaCreacion,
            FechaActualizacion = incidencia.FechaActualizacion,
            FechaResolucion = incidencia.FechaResolucion,
            FechaCierre = incidencia.FechaCierre,
            TecnicoAsignadoNombre = tecnico == null
                ? null
                : $"{tecnico.Nombre} {tecnico.Apellidos}",
            TecnicoAsignadoEmail = tecnico?.Email
        };

        try
        {
            modelo.Transiciones = await _incidenciaService.TransicionesAsync(id, usuarioId);
            modelo.Confirmacion = await _incidenciaService.ConfirmacionActualAsync(id, usuarioId);
            if (incidencia.Estado == EstadoIncidencia.Resuelta && modelo.Confirmacion?.Estado != EstadoSolicitudConfirmacion.Pendiente)
            {
                modelo.Transiciones.Clear();
                modelo.PuedeRenovarConfirmacion = await _incidenciaService.PuedeGestionarAsync(usuarioId);
            }
            modelo.HistorialEstados = await _incidenciaService.HistorialEstadosAsync(id, usuarioId);
            modelo.HistorialAsignaciones = await _incidenciaService.HistorialAsignacionesAsync(id, usuarioId);
            modelo.Participantes = await _incidenciaService.ParticipantesAsync(id, usuarioId);
            modelo.Comentarios = await _comentarios.ObtenerPorIncidenciaAsync(id, usuarioId);
            modelo.PuedeNotasInternas = await _incidenciaService.PuedeVerNotasInternasAsync(id, usuarioId);
            modelo.AuditoriaParticipaciones = await _incidenciaService.HistorialParticipacionesAsync(id, usuarioId);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        modelo.PuedeGestionar = await _incidenciaService.PuedeGestionarAsync(usuarioId) && incidencia.Estado is not (EstadoIncidencia.Resuelta or EstadoIncidencia.Cerrada);
        var ids = modelo.Participantes.Select(p => p.UsuarioId)
            .Concat(modelo.HistorialEstados.Select(h => h.UsuarioId))
            .Concat(modelo.HistorialAsignaciones.SelectMany(h => new[] { h.TecnicoAnteriorId, h.TecnicoNuevoId, h.ResponsableId }))
            .Concat(modelo.Comentarios.Select(c => c.UsuarioId))
            .Concat(modelo.AuditoriaParticipaciones.Select(a => a.UsuarioId))
            .Append(incidencia.SolicitanteId)
            .OfType<string>().Distinct().ToList();
        var nombres = await _userManager.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Nombre, u.Apellidos }).ToListAsync();
        modelo.Nombres = nombres.ToDictionary(u => u.Id, u => $"{u.Nombre} {u.Apellidos}");
        modelo.SolicitanteNombre = modelo.Nombre(incidencia.SolicitanteId);
        if (modelo.PuedeGestionar)
        {
            modelo.UsuariosDisponibles = await _userManager.Users.AsNoTracking().Where(u => u.Activo)
                .OrderBy(u => u.Apellidos).ThenBy(u => u.Nombre)
                .Select(u => new SelectListItem { Value = u.Id, Text = u.Nombre + " " + u.Apellidos + " (" + u.Email + ")" })
                .ToListAsync();
        }
        return View(modelo);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Comentar(int id, TipoComentario? tipoComentario, string? contenido)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Challenge();
        if (!ModelState.IsValid || tipoComentario is null) return BadRequest();
        try
        {
            await _comentarios.CrearAsync(id, actor, tipoComentario.Value, contenido ?? "");
            TempData["Mensaje"] = "Comentario publicado correctamente.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Detalles), null, new { id }, "comentarios");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id, EstadoIncidencia? nuevoEstado, string? motivo, int? solicitudId = null)
    {
        if (!ModelState.IsValid || nuevoEstado is null || !Enum.IsDefined(nuevoEstado.Value)) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Challenge();
        try { await _incidenciaService.CambiarEstadoAsync(id, nuevoEstado.Value, actor, motivo, solicitudId); TempData["Mensaje"] = "Estado actualizado."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Detalles), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrador,Responsable")]
    public async Task<IActionResult> RenovarConfirmacion(int id)
    {
        if (!ModelState.IsValid) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Challenge();
        try { await _incidenciaService.RenovarConfirmacionAsync(id, actor); TempData["Mensaje"] = "Solicitud de confirmación renovada."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Detalles), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrador,Responsable")]
    public async Task<IActionResult> Participante(int id, string participanteId, TipoParticipacion? tipo, bool? finalizar)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(participanteId) || tipo is null || finalizar is null) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Challenge();
        try { await _incidenciaService.GestionarParticipanteAsync(id, participanteId, tipo.Value, finalizar.Value, actor); TempData["Mensaje"] = "Participación actualizada."; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperacionIncidenciaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Detalles), new { id });
    }
}
