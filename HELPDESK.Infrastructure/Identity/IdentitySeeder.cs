using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HELPDESK.Infrastructure.Identity;

public static class IdentitySeeder
{
    private static readonly string[] Roles =
    {
        "Administrador",
        "Responsable",
        "Tecnico"
    };

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        // Crear los roles si todavía no existen.
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var resultado = await roleManager.CreateAsync(
                    new IdentityRole(role));

                if (!resultado.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"No se pudo crear el rol {role}: " +
                        string.Join(", ", resultado.Errors.Select(e => e.Description)));
                }
            }
        }

        // Las credenciales se obtienen de variables de entorno.
        var email = configuration["AdminUser:Email"];
        var password = configuration["AdminUser:Password"];

        // Si no se han configurado credenciales, se crean solo los roles.
        if (string.IsNullOrWhiteSpace(email) &&
            string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Debes configurar tanto el correo como la contraseña del administrador.");
        }

        var usuario = await userManager.FindByEmailAsync(email);

        if (usuario != null)
        {
            if (!await userManager.IsInRoleAsync(usuario, "Administrador"))
                services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder))
                    .LogWarning("El correo de arranque corresponde a una cuenta sin rol Administrador. No se concederán permisos automáticamente.");
            return;
        }

        usuario = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nombre = configuration["AdminUser:Nombre"] ?? "Administrador",
            Apellidos = configuration["AdminUser:Apellidos"] ?? "Sistema",
            FechaAlta = DateTime.UtcNow,
            Activo = true
        };

        var resultadoCreacion = await userManager.CreateAsync(usuario, password);
        if (!resultadoCreacion.Succeeded)
            throw new InvalidOperationException(
                "No se pudo crear el administrador: " +
                string.Join(", ", resultadoCreacion.Errors.Select(e => e.Description)));

        var resultadoRol = await userManager.AddToRoleAsync(usuario, "Administrador");
        if (!resultadoRol.Succeeded)
        {
            var limpieza = await userManager.DeleteAsync(usuario);
            if (!limpieza.Succeeded)
                services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder))
                    .LogError("No se pudo eliminar la cuenta incompleta del administrador inicial.");
            throw new InvalidOperationException(
                "No se pudo asignar el rol de Administrador: " +
                string.Join(", ", resultadoRol.Errors.Select(e => e.Description)));
        }
    }
}
