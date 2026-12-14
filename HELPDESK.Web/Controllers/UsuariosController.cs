using HELPDESK.Application.Interfaces;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

using HELPDESK.Infrastructure.Identity;
using HELPDESK.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HELPDESK.Web.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuariosController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly IRegistroAuditoriaService _auditoria;

    private static readonly string[] RolesPermitidos =
    {
        "Administrador",
        "Responsable",
        "Tecnico"
    };

    public UsuariosController(
        UserManager<ApplicationUser> userManager, ApplicationDbContext db, IRegistroAuditoriaService auditoria)
    {
        _userManager = userManager;
        _db = db;
        _auditoria = auditoria;
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? vista = null)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null) return Challenge();
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _auditoria.EsAdministradorAsync(actor)) return Forbid();
        vista ??= "todos";
        if (vista is not ("todos" or "activos" or "tecnicosactivos")) return BadRequest("Vista de usuarios no válida.");
        var consulta = _userManager.Users.AsNoTracking();
        if (vista == "activos") consulta = consulta.Where(u => u.Activo);
        if (vista == "tecnicosactivos")
        {
            var tecnicos = from ur in _db.UserRoles.AsNoTracking()
                           join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           where r.NormalizedName == "TECNICO"
                           select ur.UserId;
            consulta = consulta.Where(u => u.Activo && tecnicos.Contains(u.Id));
        }
        var usuarios = await consulta.OrderBy(u => u.Apellidos).ThenBy(u => u.Nombre).ThenBy(u => u.Id)
            .Select(u => new { u.Id, u.Nombre, u.Apellidos, u.Email, u.Activo, u.FechaAlta }).ToListAsync();
        // Carga de funciones en un lote, sin una consulta por usuario.
        var roles = await (from ur in _db.UserRoles.AsNoTracking()
                           join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           join u in consulta on ur.UserId equals u.Id
                           where r.Name != null
                           select new { ur.UserId, Rol = r.Name! }).ToListAsync();
        var porUsuario = roles.ToLookup(r => r.UserId, r => r.Rol);
        var modelo = usuarios.Select(usuario => new UsuarioListadoViewModel
        {
            Id = usuario.Id, NombreCompleto = $"{usuario.Nombre} {usuario.Apellidos}",
            Email = usuario.Email ?? string.Empty, Roles = porUsuario[usuario.Id].Distinct().OrderBy(r => r).ToList(),
            Activo = usuario.Activo, FechaAlta = usuario.FechaAlta
        }).ToList();
        await tx.CommitAsync();
        ViewData["VistaUsuarios"] = vista;
        return View(modelo);
    }

    [HttpGet]
    public IActionResult Crear()
    {
        return View(new CrearUsuarioViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(CrearUsuarioViewModel modelo)
    {
        // Comprobar que los roles solicitados son válidos.
        if (modelo.RolesSeleccionados.Any(
            rol => !RolesPermitidos.Contains(rol)))
        {
            ModelState.AddModelError(
                nameof(modelo.RolesSeleccionados),
                "Se ha seleccionado una función no válida.");
        }

        if (!ModelState.IsValid)
            return View(modelo);

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor == null || !await _auditoria.EsAdministradorAsync(actor)) return Forbid();
        var usuarioExistente = await _userManager
            .FindByEmailAsync(modelo.Email);

        if (usuarioExistente != null)
        {
            ModelState.AddModelError(
                nameof(modelo.Email),
                "Ya existe una cuenta con ese correo electrónico.");

            return View(modelo);
        }

        var usuario = new ApplicationUser
        {
            UserName = modelo.Email,
            Email = modelo.Email,
            EmailConfirmed = true,
            Nombre = modelo.Nombre.Trim(),
            Apellidos = modelo.Apellidos.Trim(),
            FechaAlta = DateTime.UtcNow,
            Activo = true
        };

        var resultado = await _userManager.CreateAsync(
            usuario,
            modelo.Password);

        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(modelo);
        }

        // Asignar los roles seleccionados.
        if (modelo.RolesSeleccionados.Any())
        {
            var resultadoRoles = await _userManager.AddToRolesAsync(
                usuario,
                modelo.RolesSeleccionados.Distinct());

            if (!resultadoRoles.Succeeded)
            {
                // Se revierte la transacción al salir.

                foreach (var error in resultadoRoles.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return View(modelo);
            }
        }

        await _auditoria.RegistrarCambioUsuarioAsync(actor, usuario.Id, "UsuarioCreado");
        if (modelo.RolesSeleccionados.Any()) await _auditoria.RegistrarCambioUsuarioAsync(actor, usuario.Id, "RolesInicialesAsignados");
        await tx.CommitAsync();
        TempData["Mensaje"] = "El usuario se ha creado correctamente.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(string id)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var usuarioActualId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (usuarioActualId == null || !await _auditoria.EsAdministradorAsync(usuarioActualId)) return Forbid();
        var usuario = await _userManager.FindByIdAsync(id);

        if (usuario == null)
            return NotFound();

        // No permitir que el administrador se desactive a sí mismo.
        if (usuario.Id == usuarioActualId)
        {
            TempData["Error"] =
                "No puedes desactivar tu propia cuenta.";

            return RedirectToAction(nameof(Index));
        }

        usuario.Activo = !usuario.Activo;

        // Persiste Activo y un nuevo sello de seguridad en la misma actualización.
        // Una cookie anterior no volverá a ser válida al reactivar la cuenta.
        var resultado = await _userManager.UpdateSecurityStampAsync(usuario);

        if (!resultado.Succeeded)
        {
            TempData["Error"] =
                "No se pudo modificar el estado del usuario.";
        }
        else
        {
            await _auditoria.RegistrarCambioUsuarioAsync(usuarioActualId, usuario.Id, usuario.Activo ? "UsuarioActivado" : "UsuarioDesactivado");
            await tx.CommitAsync();
            TempData["Mensaje"] = usuario.Activo
                ? "El usuario se ha activado correctamente."
                : "El usuario se ha desactivado correctamente.";
        }

        return RedirectToAction(nameof(Index));
    }
}
