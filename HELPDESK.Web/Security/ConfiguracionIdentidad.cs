using HELPDESK.Infrastructure.Data;
using HELPDESK.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace HELPDESK.Web.Security;

public static class ConfiguracionIdentidad
{
    public static IServiceCollection AgregarIdentidadHelpdesk(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // Identity valida el sello de seguridad y reconstruye los roles en cada
        // petición autenticada, también si se modificaron después del login.
        services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.Zero);

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Cuenta/Login";
            options.AccessDeniedPath = "/Cuenta/AccesoDenegado";
            options.Events.OnValidatePrincipal = async context =>
            {
                // No sustituir la comprobación nativa del sello de Identity.
                await SecurityStampValidator.ValidatePrincipalAsync(context);
                if (context.Principal?.Identity?.IsAuthenticated != true)
                    return;

                var userManager = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();
                var usuario = await userManager.GetUserAsync(context.Principal);
                if (usuario is null || !usuario.Activo)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                }
            };
        });

        // Cualquier nueva ruta MVC es privada salvo excepción explícita.
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build());

        return services;
    }
}
