using HELPDESK.Infrastructure.Data;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using HELPDESK.Application.Interfaces;
using HELPDESK.Infrastructure.Services;
using HELPDESK.Web.Security;
using HELPDESK.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configura ConnectionStrings:DefaultConnection antes de iniciar HELPDESK.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AgregarIdentidadHelpdesk();

var zonaId = builder.Configuration["Helpdesk:ZonaHoraria"] ?? "Europe/Madrid";
TimeZoneInfo zona;
try
{
    zona = TimeZoneInfo.FindSystemTimeZoneById(zonaId);
}
catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
{
    throw new InvalidOperationException("La zona Helpdesk:ZonaHoraria no es válida en este sistema.", ex);
}
builder.Services.AddSingleton(new FechaPresentacion(zona));
builder.Services.AddSingleton(zona);
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<IIncidenciaService, IncidenciaService>();
builder.Services.AddScoped<IComentarioService, ComentarioService>();
var directorioAdjuntos = builder.Configuration["Adjuntos:Directorio"] ?? "App_Data/Adjuntos";
var almacen = new AlmacenamientoAdjuntos(Path.GetFullPath(directorioAdjuntos, builder.Environment.ContentRootPath), builder.Configuration.GetValue<long?>("Adjuntos:MaxBytes") ?? 10L * 1024 * 1024);
almacen.ValidarFueraDeWebRoot(builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
almacen.Preparar();
builder.Services.AddSingleton(almacen);
builder.Services.AddScoped<AdjuntoService>();
builder.Services.AddScoped<IAdjuntoService>(sp => sp.GetRequiredService<AdjuntoService>());
builder.Services.AddScoped<INotificacionService, NotificacionService>();
builder.Services.AddScoped<IRegistroAuditoriaService, RegistroAuditoriaService>();

// Defensa adicional para las acciones MVC que modifican datos.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    // Solo aplica las migraciones existentes si se habilita expresamente.
    if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        await db.Database.MigrateAsync();
    else if ((await db.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException(
            "Hay migraciones pendientes. Ejecuta dotnet ef database update o configura Database:ApplyMigrationsOnStartup=true.");

    await IdentitySeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
    await scope.ServiceProvider.GetRequiredService<AdjuntoService>().ReconciliarEliminacionesAsync();

    var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    if (!(await usuarios.GetUsersInRoleAsync("Administrador")).Any(u => u.Activo))
        app.Logger.LogWarning("No existe un administrador activo. Configura el administrador inicial antes de utilizar HELPDESK.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Los recursos públicos de la página de login no contienen datos privados.
app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
