using HELPDESK.Infrastructure.Identity;
using HELPDESK.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HELPDESK.Web.Controllers;

public class CuentaController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;

    public CuentaController(
        SignInManager<ApplicationUser> signInManager)
    {
        _signInManager = signInManager;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        ViewData["ReturnUrl"] = returnUrl;

        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginViewModel modelo,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(modelo);

        var usuario = await _signInManager.UserManager
            .FindByEmailAsync(modelo.Email);

        if (usuario == null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Correo o contraseña incorrectos.");

            return View(modelo);
        }

        if (!usuario.Activo)
        {
            // Verificar sin emitir cookies y conservar el mecanismo de bloqueo de Identity.
            var verificacion = await _signInManager.CheckPasswordSignInAsync(usuario, modelo.Password, lockoutOnFailure: true);
            ModelState.AddModelError(string.Empty, verificacion.Succeeded
                ? "La cuenta está desactivada. Contacta con administración."
                : "Correo o contraseña incorrectos.");
            return View(modelo);
        }

        var resultado = await _signInManager.PasswordSignInAsync(
            usuario,
            modelo.Password,
            modelo.Recordarme,
            lockoutOnFailure: true);

        if (resultado.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        // No revelar si existe una cuenta bloqueada ante credenciales no verificadas.
        // Identity mantiene el bloqueo; solo se unifica el mensaje al usuario.
        ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");

        return View(modelo);
    }

    [Authorize]
    [HttpGet]
    public IActionResult AccesoDenegado()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return RedirectToAction(nameof(Login));
    }
}