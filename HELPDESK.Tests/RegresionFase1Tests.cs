using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Models;
using System.Reflection;
using System.Security.Claims;
using HELPDESK.Application.Interfaces;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Data;
using HELPDESK.Infrastructure.Identity;
using HELPDESK.Infrastructure.Services;
using HELPDESK.Web.Controllers;
using HELPDESK.Web.Security;
using HELPDESK.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HELPDESK.Tests;

// SQLite real y Identity real, aislados por prueba. No se toca helpdesk.db.
// Estas pruebas ejercitan cookies, políticas y acciones; no arrancan Kestrel
// ni renderizan las vistas Razor. Las pruebas manuales cubren el navegador.
public sealed partial class RegresionFase1Tests : IAsyncLifetime
{
    private const string Password = "Prueba!2026-A"; // Solo para datos efímeros de prueba.
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private WebApplication _app = null!;
    private readonly string _adjuntosTemp = Path.Combine(Path.GetTempPath(), "helpdesk-fase5-" + Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
            ApplicationName = typeof(CuentaController).Assembly.GetName().Name
        });
        builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        builder.Services.AgregarIdentidadHelpdesk();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
        builder.Services.AddScoped<IIncidenciaService, IncidenciaService>();
        builder.Services.AddScoped<IComentarioService, ComentarioService>();
        builder.Services.AddScoped<INotificacionService, NotificacionService>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new AlmacenamientoAdjuntos(_adjuntosTemp, 64 * 1024));
        builder.Services.AddScoped<AdjuntoService>();
        builder.Services.AddScoped<IAdjuntoService>(sp => sp.GetRequiredService<AdjuntoService>());
        builder.Services.AddScoped<IRegistroAuditoriaService, RegistroAuditoriaService>();
        builder.Services.AddSingleton(new HELPDESK.Web.Services.FechaPresentacion(TimeZoneInfo.Utc));
        _app = builder.Build();
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync(); // Migración original, no EnsureCreated.
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminUser:Email"] = "admin@example.test",
            ["AdminUser:Password"] = Password
        }).Build();
        await IdentitySeeder.SeedAsync(scope.ServiceProvider, config);
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        await _connection.DisposeAsync();
        if (Directory.Exists(_adjuntosTemp)) Directory.Delete(_adjuntosTemp, recursive: true);
    }

    private async Task<string> CrearUsuarioAsync(string email, string? rol = null, bool activo = true)
    {
        using var scope = _app.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var usuario = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true,
            Nombre = "Usuario", Apellidos = "Prueba", Activo = activo, FechaAlta = DateTime.UtcNow
        };
        Assert.True((await manager.CreateAsync(usuario, Password)).Succeeded);
        if (rol is not null)
            Assert.True((await manager.AddToRoleAsync(usuario, rol)).Succeeded);
        return usuario.Id;
    }

    private static DefaultHttpContext Contexto(IServiceProvider services, ClaimsPrincipal? principal = null)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("helpdesk.example.test");
        context.Response.Body = new MemoryStream();
        if (principal is not null)
            context.User = principal;
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        return context;
    }

    private static T Preparar<T>(T controller, DefaultHttpContext context) where T : Controller
    {
        // Las acciones invocadas directamente no pasan por el activador MVC.
        // Inicializar el contexto completo para usar el UrlHelper real.
        var nombreControlador = typeof(T).Name;
        if (nombreControlador.EndsWith("Controller", StringComparison.Ordinal))
            nombreControlador = nombreControlador[..^"Controller".Length];

        var rutas = new RouteData();
        rutas.Values["controller"] = nombreControlador;
        var descriptor = new ControllerActionDescriptor
        {
            ControllerName = nombreControlador,
            ControllerTypeInfo = typeof(T).GetTypeInfo()
        };
        controller.ControllerContext = new ControllerContext(
            new ActionContext(context, rutas, descriptor));
        controller.TempData = new TempDataDictionary(context, new TempDataPrueba());
        return controller;
    }

    private async Task<(IActionResult Resultado, string? Cookie)> LoginAsync(string email, string password = Password)
    {
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var context = Contexto(services);
        context.Request.Method = "POST";
        var controller = Preparar(new CuentaController(services.GetRequiredService<SignInManager<ApplicationUser>>()), context);
        var resultado = await controller.Login(new LoginViewModel { Email = email, Password = password });
        var nombre = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme).Cookie.Name;
        var cookie = context.Response.Headers["Set-Cookie"]
            .Select(h => h!.Split(';')[0])
            .FirstOrDefault(h => h.StartsWith(nombre + "=", StringComparison.Ordinal));
        return (resultado, cookie);
    }

    private async Task<AuthenticateResult> AutenticarAsync(string cookie)
    {
        using var scope = _app.Services.CreateScope();
        var context = Contexto(scope.ServiceProvider);
        context.Request.Headers["Cookie"] = cookie;
        return await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
    }

    private async Task<ClaimsPrincipal> PrincipalAsync(string email)
    {
        var login = await LoginAsync(email);
        Assert.IsType<RedirectToActionResult>(login.Resultado);
        Assert.NotNull(login.Cookie);
        var auth = await AutenticarAsync(login.Cookie!);
        Assert.True(auth.Succeeded);
        return auth.Principal!;
    }

    private static IncidenciasController Incidencias(IServiceProvider services, ClaimsPrincipal principal)
        => Preparar(new IncidenciasController(services.GetRequiredService<IIncidenciaService>(),
            services.GetRequiredService<UserManager<ApplicationUser>>(), services.GetRequiredService<IComentarioService>()), Contexto(services, principal));

    [Fact]
    public async Task Login_valido_emite_cookie_y_credenciales_invalidas_no()
    {
        await CrearUsuarioAsync("empleado@example.test");
        var valido = await LoginAsync("empleado@example.test");
        var redireccion = Assert.IsType<RedirectToActionResult>(valido.Resultado);
        Assert.Equal("Index", redireccion.ActionName);
        Assert.Equal("Home", redireccion.ControllerName);
        Assert.NotNull(valido.Cookie);
        Assert.True((await AutenticarAsync(valido.Cookie!)).Succeeded);
        var invalido = await LoginAsync("empleado@example.test", "Incorrecta!1");
        Assert.IsType<ViewResult>(invalido.Resultado);
        Assert.Null(invalido.Cookie);
    }

    [Fact]
    public async Task Logout_elimina_cookie_de_aplicacion_y_redirige_a_login()
    {
        await CrearUsuarioAsync("empleado@example.test");
        var login = await LoginAsync("empleado@example.test");
        Assert.NotNull(login.Cookie);
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var context = Contexto(services);
        context.Request.Headers["Cookie"] = login.Cookie!;
        context.Request.Method = "POST";
        var auth = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        Assert.True(auth.Succeeded);
        context.User = auth.Principal!;
        var controller = Preparar(new CuentaController(services.GetRequiredService<SignInManager<ApplicationUser>>()), context);
        var result = Assert.IsType<RedirectToActionResult>(await controller.Logout());
        Assert.Equal(nameof(CuentaController.Login), result.ActionName);
        var nombre = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme).Cookie.Name;
        Assert.Contains(context.Response.Headers["Set-Cookie"],
            h => h is not null && h.StartsWith(nombre + "=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Desactivar_y_reactivar_desde_administracion_no_revive_cookie_anterior()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        var login = await LoginAsync("empleado@example.test");
        Assert.NotNull(login.Cookie);
        var admin = await PrincipalAsync("admin@example.test");

        async Task CambiarEstadoAsync()
        {
            using var scope = _app.Services.CreateScope();
            var services = scope.ServiceProvider;
            var controller = Preparar(new UsuariosController(services.GetRequiredService<UserManager<ApplicationUser>>(), services.GetRequiredService<ApplicationDbContext>(), services.GetRequiredService<IRegistroAuditoriaService>()),
                Contexto(services, admin));
            Assert.IsType<RedirectToActionResult>(await controller.CambiarEstado(id));
            Assert.Null(controller.TempData["Error"]);
        }

        await CambiarEstadoAsync();
        Assert.False((await AutenticarAsync(login.Cookie!)).Succeeded);
        var bloqueado = await LoginAsync("empleado@example.test");
        Assert.IsType<ViewResult>(bloqueado.Resultado);
        Assert.Null(bloqueado.Cookie);
        await CambiarEstadoAsync();
        Assert.False((await AutenticarAsync(login.Cookie!)).Succeeded);
        Assert.NotNull((await LoginAsync("empleado@example.test")).Cookie);
    }

    [Fact]
    public async Task Cuenta_inactiva_sin_cambio_de_sello_tampoco_puede_usar_cookie()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        var login = await LoginAsync("empleado@example.test");
        Assert.NotNull(login.Cookie);
        using (var scope = _app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var usuario = (await manager.FindByIdAsync(id))!;
            usuario.Activo = false;
            Assert.True((await manager.UpdateAsync(usuario)).Succeeded);
        }
        Assert.False((await AutenticarAsync(login.Cookie!)).Succeeded);
    }

    [Fact]
    public async Task Cambio_de_rol_no_conserva_permisos_antiguos_en_cookie()
    {
        var id = await CrearUsuarioAsync("responsable@example.test", "Responsable");
        var login = await LoginAsync("responsable@example.test");
        Assert.NotNull(login.Cookie);
        Assert.True((await AutenticarAsync(login.Cookie!)).Principal!.IsInRole("Responsable"));
        using (var scope = _app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var usuario = (await manager.FindByIdAsync(id))!;
            Assert.True((await manager.RemoveFromRoleAsync(usuario, "Responsable")).Succeeded);
            Assert.True((await manager.AddToRoleAsync(usuario, "Tecnico")).Succeeded);
        }
        var auth = await AutenticarAsync(login.Cookie!);
        Assert.True(auth.Succeeded);
        Assert.False(auth.Principal!.IsInRole("Responsable"));
        Assert.True(auth.Principal.IsInRole("Tecnico"));
    }

    [Fact]
    public async Task Politicas_protegen_rutas_y_restringen_asignacion_y_usuarios()
    {
        await CrearUsuarioAsync("empleado@example.test");
        await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        await CrearUsuarioAsync("responsable@example.test", "Responsable");
        var empleado = await PrincipalAsync("empleado@example.test");
        var tecnico = await PrincipalAsync("tecnico@example.test");
        var responsable = await PrincipalAsync("responsable@example.test");
        var admin = await PrincipalAsync("admin@example.test");
        var anonimo = new ClaimsPrincipal(new ClaimsIdentity());
        using var scope = _app.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var fallback = await provider.GetFallbackPolicyAsync();
        Assert.NotNull(fallback);
        Assert.False((await authorization.AuthorizeAsync(anonimo, null, fallback!.Requirements)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(empleado, null, fallback.Requirements)).Succeeded);

        var asignarPost = typeof(IncidenciasController).GetMethod(nameof(IncidenciasController.Asignar),
            new[] { typeof(AsignarTecnicoViewModel) })!;
        var metadatos = typeof(IncidenciasController).GetCustomAttributes(true)
            .Concat(asignarPost.GetCustomAttributes(true)).OfType<IAuthorizeData>();
        var politicaAsignar = (await AuthorizationPolicy.CombineAsync(provider, metadatos))!;
        Assert.False((await authorization.AuthorizeAsync(empleado, null, politicaAsignar.Requirements)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(tecnico, null, politicaAsignar.Requirements)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(responsable, null, politicaAsignar.Requirements)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(admin, null, politicaAsignar.Requirements)).Succeeded);
        Assert.NotNull(asignarPost.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());

        var politicaUsuarios = (await AuthorizationPolicy.CombineAsync(provider,
            typeof(UsuariosController).GetCustomAttributes(true).OfType<IAuthorizeData>()))!;
        Assert.False((await authorization.AuthorizeAsync(responsable, null, politicaUsuarios.Requirements)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(admin, null, politicaUsuarios.Requirements)).Succeeded);
        var loginGet = typeof(CuentaController).GetMethod(nameof(CuentaController.Login), new[] { typeof(string) })!;
        Assert.NotNull(loginGet.GetCustomAttribute<AllowAnonymousAttribute>());
        var cuenta = Preparar(new CuentaController(scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>()),
            Contexto(scope.ServiceProvider, empleado));
        Assert.IsType<ViewResult>(cuenta.AccesoDenegado());
        Assert.Equal(403, cuenta.Response.StatusCode);
    }

    [Fact]
    public async Task Administrador_puede_crear_usuario_con_rol_y_este_puede_iniciar_sesion()
    {
        var admin = await PrincipalAsync("admin@example.test");
        using (var scope = _app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var manager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var controller = Preparar(new UsuariosController(manager, services.GetRequiredService<ApplicationDbContext>(), services.GetRequiredService<IRegistroAuditoriaService>()), Contexto(services, admin));
            var result = await controller.Crear(new CrearUsuarioViewModel
            {
                Nombre = "Nuevo", Apellidos = "Técnico", Email = "nuevo@example.test",
                Password = Password, ConfirmarPassword = Password, RolesSeleccionados = new() { "Tecnico" }
            });
            Assert.IsType<RedirectToActionResult>(result);
            var usuario = await manager.FindByEmailAsync("nuevo@example.test");
            Assert.NotNull(usuario);
            Assert.True(usuario!.Activo);
            Assert.True(await manager.IsInRoleAsync(usuario, "Tecnico"));
        }
        Assert.True((await PrincipalAsync("nuevo@example.test")).IsInRole("Tecnico"));
    }

    [Fact]
    public async Task Incidencia_creacion_detalle_asignacion_y_reasignacion_conservan_flujo()
    {
        var empleadoId = await CrearUsuarioAsync("empleado@example.test");
        await CrearUsuarioAsync("otro@example.test");
        var tecnicoId = await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        var tecnico2Id = await CrearUsuarioAsync("tecnico2@example.test", "Tecnico");
        var empleado = await PrincipalAsync("empleado@example.test");
        var otro = await PrincipalAsync("otro@example.test");
        var tecnico = await PrincipalAsync("tecnico@example.test");
        var tecnico2 = await PrincipalAsync("tecnico2@example.test");
        var admin = await PrincipalAsync("admin@example.test");
        int id;
        using (var scope = _app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var controller = Incidencias(services, empleado);
            Assert.IsType<RedirectToActionResult>(await controller.Crear(new CrearIncidenciaViewModel
            { Asunto = "Correo", Descripcion = "No funciona" }));
            var db = services.GetRequiredService<ApplicationDbContext>();
            var incidencia = await db.Incidencias.SingleAsync();
            Assert.Equal(empleadoId, incidencia.SolicitanteId);
            Assert.Equal(EstadoIncidencia.Nueva, incidencia.Estado);
            Assert.Matches(@"^INF-\d{6}-001$", incidencia.Numero);
            id = incidencia.Id;
            Assert.IsType<ViewResult>(await controller.Detalles(id));
            Assert.Single(Assert.IsType<PaginaIncidencias>(Assert.IsType<ViewResult>(await controller.Index()).Model).Filas);
            Assert.Empty(Assert.IsType<PaginaIncidencias>(Assert.IsType<ViewResult>(await Incidencias(services, otro).Index()).Model).Filas);
            Assert.IsType<ForbidResult>(await Incidencias(services, otro).Detalles(id));
            Assert.IsType<ForbidResult>(await Incidencias(services, tecnico).Detalles(id));
        }
        using (var scope = _app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var controller = Incidencias(services, admin);
            Assert.IsType<ViewResult>(await controller.Asignar(new AsignarTecnicoViewModel { IncidenciaId = id, TecnicoId = "" }));
            Assert.False(controller.ModelState.IsValid);
            controller.ModelState.Clear();
            var invalido = await controller.Asignar(new AsignarTecnicoViewModel { IncidenciaId = id, TecnicoId = empleadoId });
            Assert.IsType<ViewResult>(invalido);
            Assert.False(controller.ModelState.IsValid);
            controller.ModelState.Clear();
            Assert.IsType<RedirectToActionResult>(await controller.Asignar(new AsignarTecnicoViewModel
            { IncidenciaId = id, TecnicoId = tecnicoId, Motivo = "Asignación inicial" }));
            var db = services.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(EstadoIncidencia.Asignada, (await db.Incidencias.SingleAsync()).Estado);
            Assert.Single(await db.HistorialAsignaciones.ToListAsync());
            Assert.Equal(2, await db.HistorialEstados.CountAsync());
            Assert.Contains(await db.HistorialEstados.ToListAsync(), h => h.EstadoAnterior == null && h.EstadoNuevo == EstadoIncidencia.Nueva);
            Assert.IsType<ViewResult>(await Incidencias(services, tecnico).Detalles(id));
            Assert.Single(Assert.IsType<PaginaIncidencias>(Assert.IsType<ViewResult>(await Incidencias(services, tecnico).Index()).Model).Filas);
            Assert.IsType<ViewResult>(await Incidencias(services, empleado).Detalles(id));
            Assert.IsType<RedirectToActionResult>(await controller.Asignar(new AsignarTecnicoViewModel
            { IncidenciaId = id, TecnicoId = tecnicoId }));
            Assert.Single(await db.HistorialAsignaciones.ToListAsync());
            Assert.IsType<RedirectToActionResult>(await controller.Asignar(new AsignarTecnicoViewModel
            { IncidenciaId = id, TecnicoId = tecnico2Id, Motivo = "Reasignación" }));
            Assert.Equal(2, await db.HistorialAsignaciones.CountAsync());
            var activo = await db.ParticipantesIncidencia.SingleAsync(p => p.FechaFin == null);
            Assert.Equal(tecnico2Id, activo.UsuarioId);
            Assert.IsType<ForbidResult>(await Incidencias(services, tecnico).Detalles(id));
            Assert.IsType<ViewResult>(await Incidencias(services, tecnico2).Detalles(id));
            Assert.IsType<ViewResult>(await Incidencias(services, empleado).Detalles(id));
        }
    }

    [Fact]
    public async Task Comentarios_publicos_no_devuelven_notas_internas_ni_otra_incidencia()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var incidencias = services.GetRequiredService<IIncidenciaService>();
        var comentarios = services.GetRequiredService<IComentarioService>();
        var primera = await incidencias.CrearAsync("Primera", "Descripción", id);
        var segunda = await incidencias.CrearAsync("Segunda", "Descripción", id);
        await comentarios.CrearAsync(primera.Id, id, TipoComentario.Publico, "Visible");
        var gestor = await CrearUsuarioAsync("gestor-comentarios@example.test", "Responsable");
        await comentarios.CrearAsync(primera.Id, gestor, TipoComentario.Interno, "Privado");
        await comentarios.CrearAsync(segunda.Id, id, TipoComentario.Publico, "Otra incidencia");
        var publicos = await comentarios.ObtenerPorIncidenciaAsync(primera.Id, id);
        Assert.Equal("Visible", Assert.Single(publicos).Contenido);
        var todos = await comentarios.ObtenerPorIncidenciaAsync(primera.Id, gestor);
        Assert.Equal(2, todos.Count);
        Assert.Contains(todos, c => c.Tipo == TipoComentario.Interno);
    }

    [Fact]
    public async Task Seeder_no_eleva_una_cuenta_existente_sin_rol_administrador()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        using var scope = _app.Services.CreateScope();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminUser:Email"] = "empleado@example.test", ["AdminUser:Password"] = Password
        }).Build();
        await IdentitySeeder.SeedAsync(scope.ServiceProvider, config);
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.False(await manager.IsInRoleAsync((await manager.FindByIdAsync(id))!, "Administrador"));
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public DateTimeOffset Instante { get; set; } = instante;
        public override DateTimeOffset GetUtcNow() => Instante;
    }

    [Fact]
    public async Task Fase2_numeracion_diaria_reinicia_en_zona_configurada_y_registra_creacion()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reloj = new RelojPrueba(new DateTimeOffset(2026, 12, 12, 22, 59, 0, TimeSpan.Zero));
        var service = new IncidenciaService(db, reloj, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var a = await service.CrearAsync("A", "Descripción", id);
        var b = await service.CrearAsync("B", "Descripción", id);
        reloj.Instante = reloj.Instante.AddMinutes(2);
        var c = await service.CrearAsync("C", "Descripción", id);
        Assert.Equal("INF-261212-001", a.Numero);
        Assert.Equal("INF-261212-002", b.Numero);
        Assert.Equal("INF-261213-001", c.Numero);
        var historial = await service.HistorialEstadosAsync(c.Id, id);
        var inicial = Assert.Single(historial);
        Assert.Null(inicial.EstadoAnterior);
        Assert.Equal(EstadoIncidencia.Nueva, inicial.EstadoNuevo);
        Assert.Equal(id, inicial.UsuarioId);
        Assert.Equal(c.FechaCreacion, inicial.FechaCambio);
        Assert.Equal(3, await db.HistorialEstados.CountAsync());
    }

    [Fact]
    public async Task Fase2_numeracion_usa_maximo_con_huecos_y_conserva_numeros_anteriores()
    {
        var id = await CrearUsuarioAsync("empleado@example.test");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reloj = new RelojPrueba(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
        var servicio = new IncidenciaService(db, reloj, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var anteriores = new[] { "INC-123456789012", "INF-261212-001", "INF-261212-003" };
        foreach (var numero in anteriores)
            db.Incidencias.Add(new HELPDESK.Domain.Entities.Incidencia
            {
                Numero = numero, Asunto = "Registro previo", Descripcion = "Descripción", SolicitanteId = id,
                FechaCreacion = reloj.Instante.UtcDateTime, FechaActualizacion = reloj.Instante.UtcDateTime
            });
        await db.SaveChangesAsync();
        Assert.Equal("INF-261212-004", (await servicio.CrearAsync("Siguiente", "Descripción", id)).Numero);
        db.Incidencias.Add(new HELPDESK.Domain.Entities.Incidencia
        {
            Numero = "INF-261212-999", Asunto = "Registro previo", Descripcion = "Descripción", SolicitanteId = id,
            FechaCreacion = reloj.Instante.UtcDateTime, FechaActualizacion = reloj.Instante.UtcDateTime
        });
        await db.SaveChangesAsync();
        Assert.Equal("INF-261212-1000", (await servicio.CrearAsync("Siguiente", "Descripción", id)).Numero);
        var numeros = await db.Incidencias.Select(i => i.Numero).ToListAsync();
        Assert.All(anteriores, numero => Assert.Contains(numero, numeros));
        Assert.Equal(numeros.Count, numeros.Distinct().Count());
    }

    [Fact]
    public async Task Fase2_permisos_participacion_y_roles_se_consultan_en_base_de_datos()
    {
        var empleado = await CrearUsuarioAsync("empleado@example.test");
        var copia = await CrearUsuarioAsync("copia@example.test");
        var tecnico = await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        var colaborador = await CrearUsuarioAsync("colaborador@example.test", "Tecnico");
        var responsable = await CrearUsuarioAsync("responsable@example.test", "Responsable");
        var inactivo = await CrearUsuarioAsync("inactivo@example.test", "Tecnico", false);
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var manager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = (await manager.FindByEmailAsync("admin@example.test"))!.Id;
        var servicio = services.GetRequiredService<IIncidenciaService>();
        var i = await servicio.CrearAsync("Incidencia", "Descripción", empleado);
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, empleado));
        Assert.False(await servicio.PuedeConsultarAsync(i.Id, copia));
        Assert.False(await servicio.PuedeConsultarAsync(i.Id, tecnico));
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, responsable));
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, admin));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CrearAsync("No", "Descripción", inactivo));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.AsignarTecnicoAsync(i.Id, tecnico, empleado, null));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.AsignarTecnicoAsync(i.Id, inactivo, responsable, null));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.AsignarTecnicoAsync(i.Id, copia, responsable, null));
        await servicio.AsignarTecnicoAsync(i.Id, tecnico, responsable, null);
        await servicio.GestionarParticipanteAsync(i.Id, copia, TipoParticipacion.PersonaEnCopia, false, responsable);
        await servicio.GestionarParticipanteAsync(i.Id, colaborador, TipoParticipacion.TecnicoColaborador, false, admin);
        await servicio.GestionarParticipanteAsync(i.Id, colaborador, TipoParticipacion.TecnicoColaborador, false, admin);
        Assert.Equal(3, (await servicio.ParticipantesAsync(i.Id, empleado)).Count);
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, tecnico));
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, colaborador));
        Assert.True(await servicio.PuedeConsultarAsync(i.Id, copia));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, colaborador, null);
        Assert.Equal(EstadoIncidencia.EnProgreso, (await servicio.ObtenerPorIdAsync(i.Id, empleado))!.Estado);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.GestionarParticipanteAsync(i.Id, copia, TipoParticipacion.PersonaEnCopia, true, empleado));
        await servicio.GestionarParticipanteAsync(i.Id, copia, TipoParticipacion.PersonaEnCopia, true, responsable);
        await servicio.GestionarParticipanteAsync(i.Id, colaborador, TipoParticipacion.TecnicoColaborador, true, admin);
        Assert.False(await servicio.PuedeConsultarAsync(i.Id, copia));
        Assert.False(await servicio.PuedeConsultarAsync(i.Id, colaborador));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnEspera, colaborador, "Sin permiso"));
        Assert.Null(await servicio.ObtenerPorIdAsync(i.Id, copia));
        Assert.Equal(2, (await servicio.ParticipantesAsync(i.Id, empleado)).Count(p => p.FechaFin != null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.HistorialEstadosAsync(i.Id, copia));
        Assert.Single(await servicio.ObtenerVisiblesAsync(empleado));
        Assert.Empty(await servicio.ObtenerVisiblesAsync(copia));
        // Una cookie con el rol anterior no basta: el servicio consulta el rol persistido.
        Assert.True((await manager.RemoveFromRoleAsync((await manager.FindByIdAsync(responsable))!, "Responsable")).Succeeded);
        Assert.False(await servicio.PuedeGestionarAsync(responsable));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.AsignarTecnicoAsync(i.Id, colaborador, responsable, null));
    }

    [Fact]
    public async Task Fase2_transiciones_reasignacion_rechazo_cierre_y_reapertura_con_historial()
    {
        var empleado = await CrearUsuarioAsync("empleado@example.test");
        var tecnico = await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        var tecnico2 = await CrearUsuarioAsync("tecnico2@example.test", "Tecnico");
        var responsable = await CrearUsuarioAsync("responsable@example.test", "Responsable");
        using var scope = _app.Services.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<IIncidenciaService>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var i = await servicio.CrearAsync("Incidencia", "Descripción", empleado);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.PendienteAsignacion, empleado, null));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, responsable, null));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.PendienteAsignacion, responsable, null);
        await servicio.AsignarTecnicoAsync(i.Id, tecnico, responsable, "Inicial");
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico, null);
        await servicio.AsignarTecnicoAsync(i.Id, tecnico2, responsable, "Relevo");
        Assert.Equal(EstadoIncidencia.EnProgreso, (await servicio.ObtenerPorIdAsync(i.Id, empleado))!.Estado);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, "No autorizado"));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico2, "Igual"));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico2, " "));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnEspera, tecnico2, "Esperando respuesta");
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico2, null);
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico2, "Solución aplicada");
        Assert.NotNull((await servicio.ObtenerPorIdAsync(i.Id, empleado))!.FechaResolucion);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.AsignarTecnicoAsync(i.Id, tecnico, responsable, "No debe cambiar Resuelta"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, tecnico2, null));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, empleado, "Persiste el problema", (await servicio.ConfirmacionActualAsync(i.Id, empleado))!.Id);
        Assert.Null((await servicio.ObtenerPorIdAsync(i.Id, empleado))!.FechaResolucion);
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico2, "Nueva solución");
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, (await servicio.ConfirmacionActualAsync(i.Id, empleado))!.Id);
        Assert.NotNull((await servicio.ObtenerPorIdAsync(i.Id, empleado))!.FechaCierre);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.AsignarTecnicoAsync(i.Id, tecnico, responsable, "No debe cambiar Cerrada"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, empleado, "Reabrir"));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, responsable, null));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, responsable, "Reapertura autorizada");
        var reabierta = (await servicio.ObtenerPorIdAsync(i.Id, empleado))!;
        Assert.Null(reabierta.FechaResolucion);
        Assert.Null(reabierta.FechaCierre);
        Assert.Equal(EstadoIncidencia.EnProgreso, reabierta.Estado);
        var historia = await servicio.HistorialEstadosAsync(i.Id, empleado);
        Assert.Equal(new[] { EstadoIncidencia.Nueva, EstadoIncidencia.PendienteAsignacion, EstadoIncidencia.Asignada, EstadoIncidencia.EnProgreso, EstadoIncidencia.EnEspera, EstadoIncidencia.EnProgreso, EstadoIncidencia.Resuelta, EstadoIncidencia.EnProgreso, EstadoIncidencia.Resuelta, EstadoIncidencia.Cerrada, EstadoIncidencia.EnProgreso }, historia.Select(h => h.EstadoNuevo).ToArray());
        for (var n = 1; n < historia.Count; n++)
            Assert.Equal<EstadoIncidencia?>(historia[n - 1].EstadoNuevo, historia[n].EstadoAnterior);
        Assert.Equal(responsable, historia.Last().UsuarioId);
        Assert.Equal("Reapertura autorizada", historia.Last().Motivo);
        var asignaciones = await servicio.HistorialAsignacionesAsync(i.Id, responsable);
        Assert.Equal(2, asignaciones.Count);
        Assert.Equal(tecnico, asignaciones.Last().TecnicoAnteriorId);
        Assert.Equal(tecnico2, asignaciones.Last().TecnicoNuevoId);
        Assert.Equal(tecnico2, (await db.ParticipantesIncidencia.SingleAsync(p => p.IncidenciaId == i.Id && p.FechaFin == null)).UsuarioId);
    }

    [Fact]
    public async Task Fase2_creaciones_y_asignaciones_simultaneas_en_conexiones_independientes()
    {
        var empleado = await CrearUsuarioAsync("empleado@example.test");
        var tecnico = await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        var tecnico2 = await CrearUsuarioAsync("tecnico2@example.test", "Tecnico");
        var responsable = await CrearUsuarioAsync("responsable@example.test", "Responsable");
        var archivo = Path.Combine(Path.GetTempPath(), $"helpdesk-fase2-{Guid.NewGuid():N}.db");
        var cadena = new SqliteConnectionStringBuilder { DataSource = archivo, ForeignKeys = true, Pooling = false, DefaultTimeout = 30 }.ToString();
        try
        {
            await using (var destino = new SqliteConnection(cadena))
            {
                await destino.OpenAsync();
                _connection.BackupDatabase(destino);
            }
            var opciones = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(cadena).Options;
            var reloj = new RelojPrueba(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
            var zona = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
            var inicio = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var altas = Enumerable.Range(1, 8).Select(n => Task.Run(async () =>
            {
                await inicio.Task;
                await using var contexto = new ApplicationDbContext(opciones);
                return await new IncidenciaService(contexto, reloj, zona).CrearAsync($"Alta {n}", "Descripción", empleado);
            })).ToArray();
            inicio.SetResult(true);
            var creadas = await Task.WhenAll(altas);
            Assert.Equal(Enumerable.Range(1, 8).Select(n => $"INF-261212-{n:D3}").ToArray(), creadas.Select(i => i.Numero).OrderBy(n => n).ToArray());
            var id = creadas[0].Id;
            var inicioAsignacion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var tareas = new[] { tecnico, tecnico2 }.Select(t => Task.Run(async () =>
            {
                await inicioAsignacion.Task;
                await using var contexto = new ApplicationDbContext(opciones);
                await new IncidenciaService(contexto, reloj, zona).AsignarTecnicoAsync(id, t, responsable, "Concurrente");
            })).ToArray();
            inicioAsignacion.SetResult(true);
            await Task.WhenAll(tareas);
            var inicioCambio = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cambios = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                await inicioCambio.Task;
                await using var contexto = new ApplicationDbContext(opciones);
                try
                {
                    await new IncidenciaService(contexto, reloj, zona).CambiarEstadoAsync(id, EstadoIncidencia.EnProgreso, responsable, null);
                    return true;
                }
                catch (OperacionIncidenciaException) { return false; }
            })).ToArray();
            inicioCambio.SetResult(true);
            var resultados = await Task.WhenAll(cambios);
            Assert.Single(resultados.Where(r => r));
            await using var verificacion = new ApplicationDbContext(opciones);
            Assert.Equal(8, await verificacion.Incidencias.CountAsync());
            Assert.Equal(10, await verificacion.HistorialEstados.CountAsync());
            Assert.Equal(EstadoIncidencia.EnProgreso, (await verificacion.Incidencias.SingleAsync(i => i.Id == id)).Estado);
            Assert.Equal(1, await verificacion.HistorialEstados.CountAsync(h => h.IncidenciaId == id && h.EstadoNuevo == EstadoIncidencia.EnProgreso));
            Assert.Equal(2, await verificacion.HistorialAsignaciones.CountAsync(h => h.IncidenciaId == id));
            Assert.Single(await verificacion.ParticipantesIncidencia.Where(p => p.IncidenciaId == id && p.FechaFin == null && p.Tipo == TipoParticipacion.TecnicoAsignado).ToListAsync());
            // La restricción de BD debe rechazar también una escritura que eluda el servicio.
            var duplicada = new HELPDESK.Domain.Entities.Incidencia { Numero = creadas[0].Numero, Asunto = "Duplicada", Descripcion = "Descripción", SolicitanteId = empleado, FechaCreacion = reloj.Instante.UtcDateTime, FechaActualizacion = reloj.Instante.UtcDateTime };
            verificacion.Incidencias.Add(duplicada);
            await Assert.ThrowsAsync<DbUpdateException>(() => verificacion.SaveChangesAsync());
        }
        finally { File.Delete(archivo); }
    }

    [Fact]
    public async Task Fase2_login_inactivo_solo_informa_estado_con_password_correcta()
    {
        await CrearUsuarioAsync("inactivo@example.test", activo: false);
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        foreach (var (password, mensaje) in new[] { ("Incorrecta!1", "Correo o contraseña incorrectos."), (Password, "La cuenta está desactivada. Contacta con administración.") })
        {
            var context = Contexto(services);
            var controller = Preparar(new CuentaController(services.GetRequiredService<SignInManager<ApplicationUser>>()), context);
            Assert.IsType<ViewResult>(await controller.Login(new LoginViewModel { Email = "inactivo@example.test", Password = password }));
            Assert.Contains(controller.ModelState.Values.SelectMany(v => v.Errors), e => e.ErrorMessage == mensaje);
            Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));
        }
    }

    [Fact]
    public async Task Fase2_controlador_rechaza_operaciones_y_ofrece_transiciones_autorizadas()
    {
        var empleadoId = await CrearUsuarioAsync("empleado@example.test");
        var tecnicoId = await CrearUsuarioAsync("tecnico@example.test", "Tecnico");
        var responsableId = await CrearUsuarioAsync("responsable@example.test", "Responsable");
        var empleado = await PrincipalAsync("empleado@example.test");
        var tecnico = await PrincipalAsync("tecnico@example.test");
        var responsable = await PrincipalAsync("responsable@example.test");
        using var scope = _app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var servicio = services.GetRequiredService<IIncidenciaService>();
        var i = await servicio.CrearAsync("Controlador", "Descripción", empleadoId);
        var cEmpleado = Incidencias(services, empleado);
        var cTecnico = Incidencias(services, tecnico);
        var cResponsable = Incidencias(services, responsable);
        Assert.IsType<ForbidResult>(await cEmpleado.CambiarEstado(i.Id, EstadoIncidencia.PendienteAsignacion, null));
        Assert.IsType<ForbidResult>(await cEmpleado.Participante(i.Id, tecnicoId, TipoParticipacion.TecnicoColaborador, false));
        Assert.IsType<BadRequestResult>(await cResponsable.CambiarEstado(i.Id, null, null));
        Assert.IsType<BadRequestResult>(await cResponsable.CambiarEstado(i.Id, (EstadoIncidencia)999, null));
        Assert.IsType<ForbidResult>(await cTecnico.Detalles(i.Id));
        await servicio.AsignarTecnicoAsync(i.Id, tecnicoId, responsableId, "Asignación");
        var vista = Assert.IsType<ViewResult>(await cTecnico.Detalles(i.Id));
        var detalle = Assert.IsType<DetalleIncidenciaViewModel>(vista.Model);
        Assert.Equal(EstadoIncidencia.EnProgreso, Assert.Single(detalle.Transiciones));
        Assert.Equal(2, detalle.HistorialEstados.Count);
        Assert.Single(detalle.HistorialAsignaciones);
        Assert.False(detalle.PuedeGestionar);
        Assert.Empty(Assert.IsType<DetalleIncidenciaViewModel>(Assert.IsType<ViewResult>(await cEmpleado.Detalles(i.Id)).Model).Transiciones);
        Assert.IsType<RedirectToActionResult>(await cTecnico.CambiarEstado(i.Id, EstadoIncidencia.EnProgreso, null));
        Assert.Equal(EstadoIncidencia.EnProgreso, (await servicio.ObtenerPorIdAsync(i.Id, empleadoId))!.Estado);
    }

    [Fact]
    public async Task Fase2_post_sin_antiforgery_es_rechazado_por_pipeline_MVC()
    {
        // Kestrel real en puerto efímero; sin TestHost ni paquetes adicionales.
        var login = await LoginAsync("admin@example.test");
        Assert.NotNull(login.Cookie);
        _app.Urls.Clear();
        _app.Urls.Add("http://127.0.0.1:0");
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await _app.StartAsync();
        try
        {
            using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "admin@example.test", ["Password"] = Password });
            using var respuesta = await cliente.PostAsync(_app.Urls.Single() + "/Cuenta/Login", formulario);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.False(respuesta.Headers.Contains("Set-Cookie"));
            using var peticion = new HttpRequestMessage(HttpMethod.Post, _app.Urls.Single() + "/Incidencias/Crear");
            peticion.Headers.TryAddWithoutValidation("Cookie", login.Cookie);
            peticion.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["Asunto"] = "Sin token", ["Descripcion"] = "No debe guardarse" });
            using var protegida = await cliente.SendAsync(peticion);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, protegida.StatusCode);
            using var scope = _app.Services.CreateScope();
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Incidencias.ToListAsync());
        }
        finally { await _app.StopAsync(); }
    }

    [Fact]
    public async Task Fase3_comentarios_autor_fecha_orden_y_validacion()
    {
        var empleado = await CrearUsuarioAsync("autor@example.test");
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var incidencias = sp.GetRequiredService<IIncidenciaService>();
        var comentarios = sp.GetRequiredService<IComentarioService>();
        var i = await incidencias.CrearAsync("Conversación", "Descripción", empleado);
        var antes = DateTime.UtcNow;
        var primero = await comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, "  Primero  ");
        var segundo = await comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, "Segundo");
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, "  "));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, new string('x', 5001)));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => comentarios.CrearAsync(i.Id, empleado, (TipoComentario)99, "Inválido"));
        var lista = await comentarios.ObtenerPorIncidenciaAsync(i.Id, empleado);
        Assert.Equal(new[] { primero.Id, segundo.Id }, lista.Select(c => c.Id).ToArray());
        Assert.Equal("Primero", lista[0].Contenido);
        Assert.All(lista, c => { Assert.Equal(empleado, c.UsuarioId); Assert.InRange(c.FechaCreacion, antes, DateTime.UtcNow); });
    }

    [Fact]
    public async Task Fase3_notas_restringidas_por_participacion_rol_y_cuenta()
    {
        var empleado = await CrearUsuarioAsync("solicitante3@example.test");
        var externo = await CrearUsuarioAsync("externo3@example.test");
        var tecnico = await CrearUsuarioAsync("tecnico3@example.test", "Tecnico");
        var colaborador = await CrearUsuarioAsync("colaborador3@example.test", "Tecnico");
        var gestor = await CrearUsuarioAsync("gestor3@example.test", "Responsable");
        var inactivo = await CrearUsuarioAsync("inactivo3@example.test", "Responsable", false);
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var incidencias = sp.GetRequiredService<IIncidenciaService>();
        var comentarios = sp.GetRequiredService<IComentarioService>();
        var i = await incidencias.CrearAsync("Permisos", "Descripción", empleado);
        var otra = await incidencias.CrearAsync("Otra", "Descripción", tecnico);
        await comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, "Público");
        await comentarios.CrearAsync(i.Id, gestor, TipoComentario.Interno, "Privado");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.CrearAsync(i.Id, empleado, TipoComentario.Interno, "Prohibido"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.CrearAsync(i.Id, externo, TipoComentario.Publico, "Prohibido"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.ObtenerPorIncidenciaAsync(i.Id, externo));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.ObtenerPorIncidenciaAsync(i.Id, inactivo));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.CrearAsync(otra.Id, tecnico, TipoComentario.Interno, "Rol insuficiente"));
        await incidencias.AsignarTecnicoAsync(i.Id, tecnico, gestor, null);
        await incidencias.GestionarParticipanteAsync(i.Id, colaborador, TipoParticipacion.TecnicoColaborador, false, gestor);
        await incidencias.GestionarParticipanteAsync(i.Id, externo, TipoParticipacion.PersonaEnCopia, false, gestor);
        await comentarios.CrearAsync(i.Id, tecnico, TipoComentario.Interno, "Técnico");
        await comentarios.CrearAsync(i.Id, colaborador, TipoComentario.Interno, "Colaborador");
        Assert.Equal(4, (await comentarios.ObtenerPorIncidenciaAsync(i.Id, gestor)).Count);
        Assert.Equal(4, (await comentarios.ObtenerPorIncidenciaAsync(i.Id, tecnico)).Count);
        Assert.Equal(4, (await comentarios.ObtenerPorIncidenciaAsync(i.Id, colaborador)).Count);
        Assert.Single(await comentarios.ObtenerPorIncidenciaAsync(i.Id, empleado));
        Assert.Single(await comentarios.ObtenerPorIncidenciaAsync(i.Id, externo));
        Assert.Empty(await comentarios.ObtenerPorIncidenciaAsync(otra.Id, tecnico));
        await incidencias.GestionarParticipanteAsync(i.Id, colaborador, TipoParticipacion.TecnicoColaborador, true, gestor);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.ObtenerPorIncidenciaAsync(i.Id, colaborador));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => comentarios.CrearAsync(i.Id, colaborador, TipoComentario.Interno, "Finalizado"));
    }

    [Fact]
    public async Task Fase3_historial_unificado_registra_actor_y_no_mezcla_incidencias()
    {
        var empleado = await CrearUsuarioAsync("historia3@example.test");
        var gestor = await CrearUsuarioAsync("historiagestor3@example.test", "Responsable");
        var tecnico = await CrearUsuarioAsync("historiatecnico3@example.test", "Tecnico");
        var copia = await CrearUsuarioAsync("historiacopia3@example.test");
        var principal = await PrincipalAsync("historiagestor3@example.test");
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var servicio = sp.GetRequiredService<IIncidenciaService>();
        var i = await servicio.CrearAsync("Actividad", "Descripción", empleado);
        var otra = await servicio.CrearAsync("Otra", "Descripción", empleado);
        await servicio.GestionarParticipanteAsync(otra.Id, copia, TipoParticipacion.PersonaEnCopia, false, gestor);
        await servicio.GestionarParticipanteAsync(i.Id, copia, TipoParticipacion.PersonaEnCopia, false, gestor);
        await servicio.GestionarParticipanteAsync(i.Id, copia, TipoParticipacion.PersonaEnCopia, true, gestor);
        await servicio.AsignarTecnicoAsync(i.Id, tecnico, gestor, "Asignación inicial");
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico, null);
        var vista = Assert.IsType<ViewResult>(await Incidencias(sp, principal).Detalles(i.Id));
        var detalle = Assert.IsType<DetalleIncidenciaViewModel>(vista.Model);
        var eventos = detalle.Actividad().ToList();
        Assert.Equal(6, eventos.Count);
        Assert.Equal(2, detalle.AuditoriaParticipaciones.Count);
        Assert.All(detalle.AuditoriaParticipaciones, a => Assert.Equal(gestor, a.UsuarioId));
        Assert.Contains(eventos, e => e.Titulo.StartsWith("Finalización:") && e.Actor == gestor);
        Assert.Contains(eventos, e => e.Motivo == "Asignación inicial" && e.Actor == gestor);
        Assert.Equal(eventos.Select(e => e.Fecha).OrderBy(f => f).ToArray(), eventos.Select(e => e.Fecha).ToArray());
        Assert.Single(await servicio.HistorialParticipacionesAsync(otra.Id, gestor));
    }

    [Fact]
    public async Task Fase3_controlador_no_expone_notas_y_publica_con_actor_autenticado()
    {
        var empleado = await CrearUsuarioAsync("web3@example.test");
        var gestor = await CrearUsuarioAsync("webgestor3@example.test", "Responsable");
        var principal = await PrincipalAsync("web3@example.test");
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var servicio = sp.GetRequiredService<IIncidenciaService>();
        var comentarios = sp.GetRequiredService<IComentarioService>();
        var i = await servicio.CrearAsync("Web", "Descripción", empleado);
        await comentarios.CrearAsync(i.Id, gestor, TipoComentario.Interno, "Secreto");
        var c = Incidencias(sp, principal);
        Assert.IsType<ForbidResult>(await c.Comentar(i.Id, TipoComentario.Interno, "Prohibido"));
        Assert.IsType<RedirectToActionResult>(await c.Comentar(i.Id, TipoComentario.Publico, "Mensaje"));
        var detalle = Assert.IsType<DetalleIncidenciaViewModel>(Assert.IsType<ViewResult>(await c.Detalles(i.Id)).Model);
        Assert.False(detalle.PuedeNotasInternas);
        Assert.Equal(empleado, Assert.Single(detalle.Comentarios).UsuarioId);
        Assert.Equal("Mensaje", detalle.Comentarios[0].Contenido);
    }

    private sealed class TempDataPrueba : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    [Fact]
    public async Task Fase4_confirmacion_caducidad_renovacion_respuestas_y_auditoria()
    {
        var empleado = await CrearUsuarioAsync("f4empleado@example.test");
        var tecnico = await CrearUsuarioAsync("f4tecnico@example.test", "Tecnico");
        var gestor = await CrearUsuarioAsync("f4gestor@example.test", "Responsable");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reloj = new RelojPrueba(DateTimeOffset.UtcNow);
        IIncidenciaService servicio = new IncidenciaService(db, reloj, TimeZoneInfo.Utc);
        var i = await servicio.CrearAsync("Problema", "Detalle", empleado);
        await servicio.AsignarTecnicoAsync(i.Id, tecnico, gestor, null);
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico, null);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, " "));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, "Solución");
        var primera = (await servicio.ConfirmacionActualAsync(i.Id, empleado))!;
        Assert.Equal(primera.FechaSolicitud.AddDays(7), primera.FechaLimite);
        Assert.Equal(tecnico, primera.SolicitadaPorId);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, gestor, null, primera.Id));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.RenovarConfirmacionAsync(i.Id, gestor));
        reloj.Instante = reloj.Instante.AddDays(7);
        Assert.Equal(EstadoSolicitudConfirmacion.Vencida, (await servicio.ConfirmacionActualAsync(i.Id, empleado))!.Estado);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, primera.Id));
        Assert.Equal(EstadoIncidencia.Resuelta, (await servicio.ObtenerPorIdAsync(i.Id, empleado))!.Estado);
        Assert.Equal(EstadoSolicitudConfirmacion.Vencida, (await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync()).Estado);
        await servicio.RenovarConfirmacionAsync(i.Id, gestor);
        var segunda = (await servicio.ConfirmacionActualAsync(i.Id, empleado))!;
        Assert.NotEqual(primera.Id, segunda.Id);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, primera.Id));
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, empleado, " ", segunda.Id));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, empleado, "Persiste", segunda.Id);
        var rechazada = await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync(x => x.Id == segunda.Id);
        Assert.Equal(EstadoSolicitudConfirmacion.NoConfirmada, rechazada.Estado);
        Assert.NotNull(rechazada.FechaRespuesta);
        Assert.Equal(EstadoIncidencia.EnProgreso, (await servicio.ObtenerPorIdAsync(i.Id, empleado))!.Estado);
        Assert.Null((await servicio.ObtenerPorIdAsync(i.Id, empleado))!.FechaResolucion);
        Assert.True(await db.RegistrosAuditoria.AnyAsync(x => x.Accion == "ConfirmacionRechazada" && x.UsuarioId == empleado && x.Detalles == "OK"));
        Assert.True(await db.HistorialEstados.AnyAsync(h => h.IncidenciaId == i.Id && h.UsuarioId == empleado && h.Motivo == "Persiste"));
        Assert.False(await db.RegistrosAuditoria.AnyAsync(r => r.Detalles == "Persiste"));
        Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == tecnico && n.Titulo == "Resolución rechazada"));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, "Nueva solución");
        var tercera = (await servicio.ConfirmacionActualAsync(i.Id, empleado))!;
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, segunda.Id));
        await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, tercera.Id);
        Assert.Equal(EstadoIncidencia.Cerrada, (await servicio.ObtenerPorIdAsync(i.Id, empleado))!.Estado);
        var confirmada = await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync(x => x.Id == tercera.Id);
        Assert.Equal(EstadoSolicitudConfirmacion.Confirmada, confirmada.Estado);
        Assert.NotNull(confirmada.FechaRespuesta);
        Assert.True(await db.RegistrosAuditoria.AnyAsync(x => x.Accion == "ConfirmacionAceptada" && x.UsuarioId == empleado && x.IdentificadorElemento == tercera.Id.ToString()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, tercera.Id));
    }

    [Fact]
    public async Task Fase4_notificaciones_destinatarios_privacidad_lectura_y_persistencia()
    {
        var empleado = await CrearUsuarioAsync("f4autor@example.test");
        var tecnico = await CrearUsuarioAsync("f4asignado@example.test", "Tecnico");
        var gestor = await CrearUsuarioAsync("f4responsable@example.test", "Responsable");
        var ajeno = await CrearUsuarioAsync("f4ajeno@example.test");
        int incidenciaId;
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var servicio = scope.ServiceProvider.GetRequiredService<IIncidenciaService>();
            var comentarios = scope.ServiceProvider.GetRequiredService<IComentarioService>();
            Assert.IsType<IncidenciaService>(servicio);
            Assert.IsType<ComentarioService>(comentarios);
            Assert.Same(servicio, scope.ServiceProvider.GetRequiredService<IIncidenciaService>());
            var i = await servicio.CrearAsync("Problema", "Detalle", empleado); incidenciaId = i.Id;
            Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == gestor && n.IncidenciaId == i.Id));
            await servicio.AsignarTecnicoAsync(i.Id, tecnico, gestor, null);
            Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == tecnico && n.IncidenciaId == i.Id));
            var antes = await db.Notificaciones.CountAsync();
            await comentarios.CrearAsync(i.Id, tecnico, TipoComentario.Interno, "Privado");
            Assert.Equal(antes, await db.Notificaciones.CountAsync());
            await comentarios.CrearAsync(i.Id, empleado, TipoComentario.Publico, "Público");
            Assert.False(await db.Notificaciones.AnyAsync(n => n.Titulo == "Nuevo comentario público" && (n.UsuarioId == empleado || n.UsuarioId == ajeno)));
            Assert.True(await db.Notificaciones.AnyAsync(n => n.Titulo == "Nuevo comentario público" && n.UsuarioId == tecnico));
            await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico, null);
            await servicio.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, "Solución");
            Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == empleado && n.Titulo == "Confirmación pendiente"));
        }
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var avisos = scope.ServiceProvider.GetRequiredService<INotificacionService>();
            Assert.IsType<NotificacionService>(avisos);
            Assert.Same(avisos, scope.ServiceProvider.GetRequiredService<INotificacionService>());
            var filas = await avisos.ObtenerDelUsuarioAsync(tecnico);
            Assert.NotEmpty(filas); Assert.All(filas, n => Assert.Equal(tecnico, n.UsuarioId));
            Assert.Equal(filas.Count(n => n.FechaLectura == null), await avisos.ContarNoLeidasAsync(tecnico));
            Assert.Empty(await avisos.ObtenerDelUsuarioAsync(ajeno));
            var id = filas.First().Id;
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => avisos.MarcarComoLeidaAsync(id, ajeno));
            await avisos.MarcarComoLeidaAsync(id, tecnico);
            Assert.NotNull((await db.Notificaciones.AsNoTracking().SingleAsync(n => n.Id == id)).FechaLectura);
            await avisos.MarcarTodasComoLeidasAsync(tecnico);
            Assert.All(await avisos.ObtenerDelUsuarioAsync(tecnico), n => Assert.NotNull(n.FechaLectura));
            Assert.Equal(0, await avisos.ContarNoLeidasAsync(tecnico));
            Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == empleado && n.IncidenciaId == incidenciaId && n.FechaLectura == null));
        }
    }

    [Fact]
    public async Task Fase4_concurrencia_de_resolucion_y_respuesta_persiste_en_sqlite()
    {
        var empleado = await CrearUsuarioAsync("f4concurrente@example.test");
        var tecnico = await CrearUsuarioAsync("f4concurrentetec@example.test", "Tecnico");
        var gestor = await CrearUsuarioAsync("f4concurrentegestor@example.test", "Responsable");
        var archivo = Path.Combine(Path.GetTempPath(), $"helpdesk-fase4-{Guid.NewGuid():N}.db");
        var cadena = new SqliteConnectionStringBuilder { DataSource = archivo, ForeignKeys = true, Pooling = false, DefaultTimeout = 30 }.ToString();
        try
        {
            await using (var destino = new SqliteConnection(cadena))
            {
                await destino.OpenAsync();
                _connection.BackupDatabase(destino);
            }
            var opciones = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(cadena).Options;
            int id;
            await using (var db = new ApplicationDbContext(opciones))
            {
                IIncidenciaService servicio = new IncidenciaService(db);
                id = (await servicio.CrearAsync("Concurrente", "Detalle", empleado)).Id;
                await servicio.AsignarTecnicoAsync(id, tecnico, gestor, null);
                await servicio.CambiarEstadoAsync(id, EstadoIncidencia.EnProgreso, tecnico, null);
            }
            async Task<bool[]> Competir(Func<IIncidenciaService, Task> operacion)
            {
                var inicio = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var tareas = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
                {
                    await inicio.Task;
                    await using var contexto = new ApplicationDbContext(opciones);
                    try { await operacion(new IncidenciaService(contexto)); return true; }
                    catch (OperacionIncidenciaException) { return false; }
                    catch (UnauthorizedAccessException) { return false; }
                })).ToArray();
                inicio.SetResult(true);
                return await Task.WhenAll(tareas);
            }
            Assert.Single((await Competir(s => s.CambiarEstadoAsync(id, EstadoIncidencia.Resuelta, tecnico, "Solución concurrente"))).Where(x => x));
            int solicitudId;
            await using (var db = new ApplicationDbContext(opciones))
            {
                var solicitud = await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync();
                solicitudId = solicitud.Id;
                Assert.Equal(EstadoSolicitudConfirmacion.Pendiente, solicitud.Estado);
                Assert.Equal(1, await db.Notificaciones.CountAsync(n => n.UsuarioId == empleado && n.Titulo == "Confirmación pendiente"));
            }
            Assert.Single((await Competir(s => s.CambiarEstadoAsync(id, EstadoIncidencia.Cerrada, empleado, null, solicitudId))).Where(x => x));
            await using (var db = new ApplicationDbContext(opciones))
            {
                Assert.Equal(EstadoIncidencia.Cerrada, (await db.Incidencias.AsNoTracking().SingleAsync(i => i.Id == id)).Estado);
                Assert.Equal(EstadoSolicitudConfirmacion.Confirmada, (await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync()).Estado);
                Assert.Equal(1, await db.HistorialEstados.CountAsync(h => h.IncidenciaId == id && h.EstadoNuevo == EstadoIncidencia.Cerrada));
                Assert.Equal(1, await db.RegistrosAuditoria.CountAsync(a => a.Accion == "ConfirmacionAceptada"));
                INotificacionService avisos = new NotificacionService(db, new IncidenciaService(db));
                Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == tecnico && n.Titulo == "Resolución confirmada"));
                Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == gestor && n.Titulo == "Resolución confirmada"));
                await avisos.MarcarTodasComoLeidasAsync(tecnico);
            }
            // La conexión anterior se cerró; la lectura persistida sobrevive al nuevo contexto.
            await using (var db = new ApplicationDbContext(opciones))
            {
                INotificacionService avisos = new NotificacionService(db, new IncidenciaService(db));
                var filas = await avisos.ObtenerDelUsuarioAsync(tecnico);
                Assert.NotEmpty(filas);
                Assert.All(filas, n => Assert.NotNull(n.FechaLectura));
            }
        }
        finally { File.Delete(archivo); }
    }

    [Fact]
    public async Task Fase4_notificaciones_ocultas_al_perder_acceso_o_desactivarse()
    {
        var empleado = await CrearUsuarioAsync("f4permisos@example.test");
        var tecnico = await CrearUsuarioAsync("f4saliente@example.test", "Tecnico");
        var sustituto = await CrearUsuarioAsync("f4sustituto@example.test", "Tecnico");
        var gestor = await CrearUsuarioAsync("f4permisosgestor@example.test", "Responsable");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        IIncidenciaService servicio = new IncidenciaService(db);
        INotificacionService avisos = new NotificacionService(db, servicio);
        var i = await servicio.CrearAsync("Permisos", "Detalle", empleado);
        await servicio.AsignarTecnicoAsync(i.Id, tecnico, gestor, null);
        var id = Assert.Single(await avisos.ObtenerDelUsuarioAsync(tecnico)).Id;
        await servicio.AsignarTecnicoAsync(i.Id, sustituto, gestor, "Cambio");
        Assert.Empty(await avisos.ObtenerDelUsuarioAsync(tecnico));
        Assert.Equal(0, await avisos.ContarNoLeidasAsync(tecnico));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => avisos.MarcarComoLeidaAsync(id, tecnico));
        await avisos.MarcarTodasComoLeidasAsync(tecnico);
        Assert.Null((await db.Notificaciones.AsNoTracking().SingleAsync(n => n.Id == id)).FechaLectura);
        var usuario = await db.Users.SingleAsync(u => u.Id == sustituto);
        usuario.Activo = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => avisos.ObtenerDelUsuarioAsync(sustituto));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => avisos.MarcarTodasComoLeidasAsync(sustituto));
    }

    [Fact]
    public async Task Fase4_centro_notificaciones_HTTP_propiedad_y_antiforgery()
    {
        var propio = await CrearUsuarioAsync("f4http@example.test");
        var otro = await CrearUsuarioAsync("f4httpotro@example.test");
        int propioId, otroId;
        using (var scope = _app.Services.CreateScope())
        {
            var avisos = scope.ServiceProvider.GetRequiredService<INotificacionService>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await avisos.CrearAsync(propio, null, "Aviso propio exclusivo", "Mensaje propio", TipoNotificacion.Informativa);
            await avisos.CrearAsync(propio, null, "Segundo aviso propio", "Mensaje propio", TipoNotificacion.Informativa);
            await avisos.CrearAsync(otro, null, "Aviso ajeno exclusivo", "Mensaje ajeno", TipoNotificacion.Informativa);
            propioId = await db.Notificaciones.Where(n => n.Titulo == "Aviso propio exclusivo").Select(n => n.Id).SingleAsync();
            otroId = await db.Notificaciones.Where(n => n.UsuarioId == otro).Select(n => n.Id).SingleAsync();
        }
        var login = await LoginAsync("f4http@example.test");
        var admin = await LoginAsync("admin@example.test");
        Assert.NotNull(login.Cookie); Assert.NotNull(admin.Cookie);
        _app.Urls.Clear(); _app.Urls.Add("http://127.0.0.1:0");
        _app.UseRouting(); _app.UseAuthentication(); _app.UseAuthorization();
        _app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await _app.StartAsync();
        try
        {
            using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
            var url = _app.Urls.Single();
            using var get = new HttpRequestMessage(HttpMethod.Get, url + "/Notificaciones?usuarioId=" + Uri.EscapeDataString(otro));
            get.Headers.TryAddWithoutValidation("Cookie", login.Cookie);
            using var pagina = await cliente.SendAsync(get);
            Assert.Equal(System.Net.HttpStatusCode.OK, pagina.StatusCode);
            var html = await pagina.Content.ReadAsStringAsync();
            Assert.Contains("Aviso propio exclusivo", html);
            Assert.DoesNotContain("Aviso ajeno exclusivo", html);
            var input = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*>").Value;
            var token = System.Text.RegularExpressions.Regex.Match(input, "value=\"([^\"]+)\"").Groups[1].Value;
            Assert.False(string.IsNullOrWhiteSpace(token));
            var antiforgeryCookie = pagina.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0])
                .Single(x => x.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
            var cookie = login.Cookie + "; " + antiforgeryCookie;
            async Task<HttpResponseMessage> Post(string ruta, int id, bool conToken)
            {
                using var peticion = new HttpRequestMessage(HttpMethod.Post, url + ruta);
                peticion.Headers.TryAddWithoutValidation("Cookie", cookie);
                var datos = new Dictionary<string, string> { ["id"] = id.ToString() };
                if (conToken) datos["__RequestVerificationToken"] = System.Net.WebUtility.HtmlDecode(token);
                peticion.Content = new FormUrlEncodedContent(datos);
                return await cliente.SendAsync(peticion);
            }
            using (var renovar = new HttpRequestMessage(HttpMethod.Post, url + "/Incidencias/RenovarConfirmacion"))
            {
                renovar.Headers.TryAddWithoutValidation("Cookie", admin.Cookie);
                renovar.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = "1" });
                using var sinToken = await cliente.SendAsync(renovar);
                Assert.Equal(System.Net.HttpStatusCode.BadRequest, sinToken.StatusCode);
            }
            using (var sinToken = await Post("/Notificaciones/Leer", propioId, false))
                Assert.Equal(System.Net.HttpStatusCode.BadRequest, sinToken.StatusCode);
            using (var sinToken = await Post("/Notificaciones/LeerTodas", 0, false))
                Assert.Equal(System.Net.HttpStatusCode.BadRequest, sinToken.StatusCode);
            using (var ajena = await Post("/Notificaciones/Leer", otroId, true))
            {
                Assert.True(ajena.StatusCode == System.Net.HttpStatusCode.Forbidden ||
                    (ajena.StatusCode == System.Net.HttpStatusCode.Redirect && ajena.Headers.Location?.OriginalString.Contains("/Cuenta/AccesoDenegado", StringComparison.Ordinal) == true));
            }
            using (var propia = await Post("/Notificaciones/Leer", propioId, true))
                Assert.Equal(System.Net.HttpStatusCode.Redirect, propia.StatusCode);
            using (var scope = _app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                Assert.NotNull((await db.Notificaciones.AsNoTracking().SingleAsync(n => n.Id == propioId)).FechaLectura);
                Assert.Null((await db.Notificaciones.AsNoTracking().SingleAsync(n => n.Id == otroId)).FechaLectura);
            }
            using (var todas = await Post("/Notificaciones/LeerTodas", 0, true))
                Assert.Equal(System.Net.HttpStatusCode.Redirect, todas.StatusCode);
            using (var scope = _app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                Assert.False(await db.Notificaciones.AnyAsync(n => n.UsuarioId == propio && n.FechaLectura == null));
                Assert.True(await db.Notificaciones.AnyAsync(n => n.UsuarioId == otro && n.FechaLectura == null));
            }
        }
        finally { await _app.StopAsync(); }
    }
}
