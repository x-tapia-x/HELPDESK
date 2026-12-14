using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Application.Models;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Data;
using HELPDESK.Infrastructure.Identity;
using HELPDESK.Infrastructure.Services;
using HELPDESK.Web.Controllers;
using HELPDESK.Web.Services;
using HELPDESK.Web.ViewModels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace HELPDESK.Tests;

public sealed partial class RegresionFase1Tests
{
    private static readonly DateTimeOffset AhoraF6 = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
    private static DateTime DiaF6(int diciembre, int hora = 12) => new(2026, 12, diciembre, hora, 0, 0, DateTimeKind.Utc);
    private static IncidenciaService ConsultasF6(ApplicationDbContext db, TimeZoneInfo? zona = null) => new(db, new RelojPrueba(AhoraF6), zona ?? TimeZoneInfo.Utc);

    private sealed record DatosConsultaF6(string Admin, string Responsable, string Empleado, string Otro, string Oculto,
        string Tecnico, string OtroTecnico, string TecnicoSinCarga, string Inactivo, int Categoria, int CategoriaCopia, int CategoriaOculta,
        Dictionary<string, int> Incidencias);

    // Datos exclusivos de la base aislada. Las prioridades y categorías se fijan en
    // persistencia porque no existe una operación web de edición de esos campos.
    private async Task<DatosConsultaF6> PrepararDatosF6Async()
    {
        var empleado = await CrearUsuarioAsync("f6empleado@example.test");
        var otro = await CrearUsuarioAsync("f6otro@example.test");
        var oculto = await CrearUsuarioAsync("f6oculto@example.test");
        var tecnico = await CrearUsuarioAsync("f6tecnico@example.test", "Tecnico");
        var otroTecnico = await CrearUsuarioAsync("f6otroTecnico@example.test", "Tecnico");
        var sinCarga = await CrearUsuarioAsync("f6sincarga@example.test", "Tecnico");
        var inactivo = await CrearUsuarioAsync("f6inactivo@example.test", "Tecnico", activo: false);
        var responsable = await CrearUsuarioAsync("f6responsable@example.test", "Responsable");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var admin = await db.Users.Where(u => u.Email == "admin@example.test").Select(u => u.Id).SingleAsync();
        var personaOculta = await db.Users.SingleAsync(u => u.Id == oculto);
        personaOculta.Nombre = "NombreRestringidoF6";
        var personaTecnica = await db.Users.SingleAsync(u => u.Id == tecnico);
        personaTecnica.Nombre = "TecnicoPrincipalF6";
        var cat1 = new Categoria { Nombre = "SoporteF6" };
        var cat2 = new Categoria { Nombre = "RedF6" };
        var cat3 = new Categoria { Nombre = "CategoriaRestringidaF6" };
        db.Categorias.AddRange(cat1, cat2, cat3);
        await db.SaveChangesAsync();
        var registros = new Dictionary<string, Incidencia>();
        void Alta(string clave, string asunto, string actor, EstadoIncidencia estado, PrioridadIncidencia prioridad,
            int categoria, DateTime creada, DateTime actualizada, DateTime? resuelta = null, DateTime? cerrada = null)
        {
            var i = new Incidencia { Numero = $"INF-{creada:yyMMdd}-{registros.Count + 1:D3}", Asunto = asunto,
                Descripcion = "DescripcionPrivadaF6", SolicitanteId = actor, Estado = estado, Prioridad = prioridad,
                CategoriaId = categoria, FechaCreacion = creada, FechaActualizacion = actualizada, FechaResolucion = resuelta, FechaCierre = cerrada };
            registros.Add(clave, i); db.Incidencias.Add(i);
        }
        Alta("a", "SolicitudF6 propia nueva", empleado, EstadoIncidencia.Nueva, PrioridadIncidencia.Normal, cat1.Id, DiaF6(10), DiaF6(10));
        Alta("b", "SolicitudF6 correo 100%_error", empleado, EstadoIncidencia.EnProgreso, PrioridadIncidencia.Alta, cat1.Id, DiaF6(1), DiaF6(2));
        Alta("c", "SolicitudF6 red compartida", otro, EstadoIncidencia.EnEspera, PrioridadIncidencia.Critica, cat2.Id, DiaF6(3), DiaF6(11));
        Alta("d", "SolicitudF6 ajena asignada", otro, EstadoIncidencia.Asignada, PrioridadIncidencia.Normal, cat3.Id, DiaF6(12), DiaF6(12));
        Alta("e", "SolicitudF6 personal del tecnico", tecnico, EstadoIncidencia.Nueva, PrioridadIncidencia.Baja, cat1.Id, DiaF6(12), DiaF6(12));
        Alta("f", "SolicitudF6 solucion vigente", empleado, EstadoIncidencia.Resuelta, PrioridadIncidencia.Normal, cat1.Id, DiaF6(10), DiaF6(11), DiaF6(11));
        Alta("g", "SolicitudF6 solucion vencida", empleado, EstadoIncidencia.Resuelta, PrioridadIncidencia.Alta, cat1.Id, new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc), DiaF6(1), DiaF6(1));
        Alta("h", "SolicitudF6 cerrada", otro, EstadoIncidencia.Cerrada, PrioridadIncidencia.Normal, cat3.Id, DiaF6(8), DiaF6(10), DiaF6(9), DiaF6(10));
        Alta("i", "SolicitudF6 critica por iniciar", empleado, EstadoIncidencia.Asignada, PrioridadIncidencia.Critica, cat1.Id, DiaF6(11), DiaF6(12));
        Alta("j", "SolicitudRestringidaF6", oculto, EstadoIncidencia.PendienteAsignacion, PrioridadIncidencia.Normal, cat3.Id, DiaF6(12), DiaF6(12));
        await db.SaveChangesAsync();
        void Participar(string clave, string actor, TipoParticipacion tipo, DateTime fecha, DateTime? fin = null) =>
            db.ParticipantesIncidencia.Add(new ParticipanteIncidencia { IncidenciaId = registros[clave].Id, UsuarioId = actor, Tipo = tipo, FechaIncorporacion = fecha, FechaFin = fin });
        Participar("b", otroTecnico, TipoParticipacion.TecnicoAsignado, DiaF6(1), DiaF6(2)); // asignación histórica
        Participar("b", tecnico, TipoParticipacion.TecnicoAsignado, DiaF6(2));
        Participar("b", tecnico, TipoParticipacion.TecnicoAsignado, DiaF6(2)); // anomalía histórica: no contar dos veces
        Participar("b", otroTecnico, TipoParticipacion.TecnicoColaborador, DiaF6(2));
        Participar("c", otroTecnico, TipoParticipacion.TecnicoAsignado, DiaF6(3));
        Participar("c", tecnico, TipoParticipacion.TecnicoColaborador, DiaF6(4));
        Participar("c", empleado, TipoParticipacion.PersonaEnCopia, DiaF6(4));
        Participar("d", otroTecnico, TipoParticipacion.TecnicoAsignado, DiaF6(12));
        Participar("f", tecnico, TipoParticipacion.TecnicoAsignado, DiaF6(10));
        Participar("g", otroTecnico, TipoParticipacion.TecnicoAsignado, DiaF6(1));
        Participar("h", tecnico, TipoParticipacion.TecnicoAsignado, DiaF6(8));
        Participar("i", tecnico, TipoParticipacion.TecnicoAsignado, DiaF6(12));
        db.SolicitudesConfirmacion.AddRange(
            new SolicitudConfirmacion { IncidenciaId = registros["f"].Id, SolicitadaPorId = tecnico, Estado = EstadoSolicitudConfirmacion.Confirmada, FechaSolicitud = DiaF6(10), FechaLimite = DiaF6(10).AddDays(7), FechaRespuesta = DiaF6(10) },
            new SolicitudConfirmacion { IncidenciaId = registros["f"].Id, SolicitadaPorId = tecnico, Estado = EstadoSolicitudConfirmacion.Pendiente, FechaSolicitud = DiaF6(11), FechaLimite = DiaF6(11).AddDays(7) },
            new SolicitudConfirmacion { IncidenciaId = registros["g"].Id, SolicitadaPorId = otroTecnico, Estado = EstadoSolicitudConfirmacion.Pendiente, FechaSolicitud = DiaF6(1), FechaLimite = DiaF6(1).AddDays(7) });
        foreach (var i in registros.Values)
        {
            db.HistorialEstados.Add(new HistorialEstado { IncidenciaId = i.Id, EstadoNuevo = EstadoIncidencia.Nueva, UsuarioId = i.SolicitanteId, FechaCambio = i.FechaCreacion });
            if (i.Estado != EstadoIncidencia.Nueva)
                db.HistorialEstados.Add(new HistorialEstado { IncidenciaId = i.Id, EstadoAnterior = EstadoIncidencia.Nueva, EstadoNuevo = i.Estado, UsuarioId = responsable, FechaCambio = i.FechaActualizacion, Motivo = "MotivoPrivadoF6" });
        }
        // Un cierre anterior a la resolución actual: la evolución debe contar el acontecimiento, no el estado presente.
        db.HistorialEstados.Add(new HistorialEstado { IncidenciaId = registros["f"].Id, EstadoAnterior = EstadoIncidencia.Resuelta, EstadoNuevo = EstadoIncidencia.Cerrada, UsuarioId = empleado, FechaCambio = DiaF6(10) });
        db.HistorialAsignaciones.Add(new HistorialAsignacion { IncidenciaId = registros["i"].Id, TecnicoNuevoId = tecnico, ResponsableId = responsable, FechaAsignacion = DiaF6(12), Motivo = "MotivoPrivadoF6" });
        db.Comentarios.Add(new Comentario { IncidenciaId = registros["b"].Id, UsuarioId = tecnico, Tipo = TipoComentario.Interno, Contenido = "NotaInternaPrivadaF6", FechaCreacion = DiaF6(12) });
        await db.SaveChangesAsync();
        return new DatosConsultaF6(admin, responsable, empleado, otro, oculto, tecnico, otroTecnico, sinCarga, inactivo, cat1.Id, cat2.Id, cat3.Id, registros.ToDictionary(x => x.Key, x => x.Value.Id));
    }

    private static int IndicadorF6(PanelIncidencias p, string nombre) => p.Indicadores.Single(i => i.Titulo == nombre).Total;
    private static async Task CompararIndicadoresF6(IIncidenciaService servicio, string actor, PanelIncidencias panel)
    {
        foreach (var i in panel.Indicadores)
        {
            var pagina = await servicio.ConsultarListadoAsync(actor, i.Filtro);
            Assert.Equal(i.Total, pagina.Total);
        }
    }

    [Fact]
    public async Task Fase6_panel_administrador_totales_distribuciones_actividad_evolucion_y_enlaces()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        IIncidenciaService s = ConsultasF6(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        var p = await s.ConsultarPanelAsync(d.Admin);
        Assert.True(p.Perfil.Administrador); Assert.Equal("todas", p.Perfil.VistaPanel);
        Assert.Equal(10, IndicadorF6(p, "Total de incidencias"));
        Assert.Equal(7, IndicadorF6(p, "Abiertas (sin resolver)"));
        Assert.Equal(1, IndicadorF6(p, "En progreso")); Assert.Equal(1, IndicadorF6(p, "En espera"));
        Assert.Equal(1, IndicadorF6(p, "Confirmación pendiente")); Assert.Equal(1, IndicadorF6(p, "Resueltas sin confirmación vigente"));
        Assert.Equal(1, IndicadorF6(p, "Cerradas")); Assert.Equal(4, IndicadorF6(p, "Prioridad alta o crítica (todos los estados)"));
        Assert.Equal(8, p.UsuariosActivos!.Value); Assert.Equal(3, p.TecnicosActivos!.Value);
        Assert.Equal(10, p.Estados.Sum(x => x.Total)); Assert.Equal(10, p.Prioridades.Sum(x => x.Total));
        Assert.Equal(2, p.Estados.Single(x => x.Estado == EstadoIncidencia.Resuelta).Total);
        Assert.Equal(2, p.Prioridades.Single(x => x.Prioridad == PrioridadIncidencia.Alta).Total);
        Assert.Equal(2, p.Prioridades.Single(x => x.Prioridad == PrioridadIncidencia.Critica).Total);
        Assert.Equal(14, p.Evolucion.Count); Assert.Equal(9, p.Evolucion.Sum(x => x.Creadas)); Assert.Equal(2, p.Evolucion.Sum(x => x.Cierres));
        Assert.Equal(2, p.Evolucion.Single(x => x.DiaUtc == new DateOnly(2026, 12, 10)).Cierres);
        Assert.InRange(p.Recientes.Count, 1, 6); Assert.InRange(p.Actividad.Count, 1, 8);
        Assert.Contains(p.Actividad, a => a.Accion == "Asignación" && a.IncidenciaId == d.Incidencias["i"]);
        Assert.Equal(p.Actividad.OrderByDescending(a => a.Fecha).Select(a => a.Fecha), p.Actividad.Select(a => a.Fecha));
        var json = JsonSerializer.Serialize(p); Assert.DoesNotContain("NotaInternaPrivadaF6", json); Assert.DoesNotContain("MotivoPrivadoF6", json); Assert.DoesNotContain("DescripcionPrivadaF6", json);
        await CompararIndicadoresF6(s, d.Admin, p);
    }

    [Fact]
    public async Task Fase6_panel_responsable_carga_por_principal_no_duplica_y_no_exhibe_datos_administrativos()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        IIncidenciaService s = ConsultasF6(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        var p = await s.ConsultarPanelAsync(d.Responsable);
        Assert.False(p.Perfil.Administrador); Assert.True(p.Perfil.Responsable);
        Assert.Null(p.UsuariosActivos); Assert.Null(p.TecnicosActivos); Assert.Empty(p.Evolucion); Assert.Empty(p.Actividad);
        Assert.Equal(3, IndicadorF6(p, "Pendientes de asignación")); Assert.Equal(2, IndicadorF6(p, "Asignadas · por iniciar"));
        Assert.Equal(1, IndicadorF6(p, "Sin actualización de gestión ≥ 7 días")); Assert.Equal(3, IndicadorF6(p, "Requieren atención"));
        Assert.Equal(3, p.Pendientes.Count); Assert.Equal(3, p.Atencion.Count);
        Assert.Equal(3, p.Cargas.Count); Assert.Equal(2, p.Cargas.Single(t => t.Id == d.Tecnico).Total); Assert.Equal(2, p.Cargas.Single(t => t.Id == d.OtroTecnico).Total);
        Assert.Equal(0, p.Cargas.Single(t => t.Id == d.TecnicoSinCarga).Total); Assert.DoesNotContain(p.Cargas, t => t.Id == d.Inactivo);
        Assert.Equal(4, p.Cargas.Sum(t => t.Total));
        var vacio = await s.ConsultarPanelAsync(d.TecnicoSinCarga);
        Assert.All(vacio.Indicadores, i => Assert.Equal(0, i.Total)); Assert.Empty(vacio.Recientes); Assert.All(vacio.Estados, e => Assert.Equal(0, e.Total));
        foreach (var t in p.Cargas)
            Assert.Equal(t.Total, (await s.ConsultarListadoAsync(d.Responsable, new FiltroIncidencias { Grupo = "abiertas", TecnicoId = t.Id })).Total);
        await CompararIndicadoresF6(s, d.Responsable, p);
    }

    [Fact]
    public async Task Fase6_panel_tecnico_trabajo_propio_colaboraciones_y_separacion_de_tecnicos()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        IIncidenciaService s = ConsultasF6(db);
        var p = await s.ConsultarPanelAsync(d.Tecnico);
        Assert.Equal("trabajo", p.Perfil.VistaPanel); Assert.Equal(5, p.Estados.Sum(x => x.Total));
        Assert.Equal(1, IndicadorF6(p, "Asignadas a mí · por iniciar")); Assert.Equal(1, IndicadorF6(p, "Mis colaboraciones"));
        Assert.Equal(3, IndicadorF6(p, "Abiertas (sin resolver)")); Assert.Equal(1, IndicadorF6(p, "En progreso")); Assert.Equal(1, IndicadorF6(p, "En espera"));
        Assert.Equal(1, IndicadorF6(p, "Confirmación pendiente")); Assert.Equal(1, IndicadorF6(p, "Cerradas · últimos 30 días"));
        Assert.Equal(3, p.Recientes.Count); Assert.Equal(d.Incidencias["i"], p.UltimasAsignadas.First().Id);
        Assert.DoesNotContain(p.Recientes, i => i.Id == d.Incidencias["e"] || i.Id == d.Incidencias["d"]);
        Assert.Empty(p.Cargas); Assert.Null(p.UsuariosActivos); Assert.Empty(p.Actividad);
        var visibles = await s.ConsultarListadoAsync(d.Tecnico, new FiltroIncidencias());
        Assert.Equal(6, visibles.Total); Assert.Contains(visibles.Filas, i => i.Id == d.Incidencias["e"] && i.EsSolicitante);
        Assert.DoesNotContain(visibles.Filas, i => i.Id == d.Incidencias["d"]);
        var filtradas = await s.ConsultarListadoAsync(d.Tecnico, new FiltroIncidencias { TecnicoId = d.OtroTecnico });
        Assert.Equal(d.Incidencias["c"], Assert.Single(filtradas.Filas).Id);
        var otroPanel = await s.ConsultarPanelAsync(d.OtroTecnico);
        Assert.Equal(4, otroPanel.Estados.Sum(i => i.Total)); Assert.DoesNotContain(otroPanel.Recientes, i => i.Id == d.Incidencias["i"]);
        await CompararIndicadoresF6(s, d.Tecnico, p);
        // Si pierde el rol técnico, no basta conservar la antigua participación ni un parámetro URL.
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var usuario = await manager.FindByIdAsync(d.Tecnico);
        Assert.NotNull(usuario); Assert.True((await manager.RemoveFromRoleAsync(usuario!, "Tecnico")).Succeeded);
        await Assert.ThrowsAsync<OperacionIncidenciaException>(() => s.ConsultarListadoAsync(d.Tecnico, new FiltroIncidencias { Vista = "trabajo" }));
        Assert.Equal(1, (await s.ConsultarListadoAsync(d.Tecnico, new FiltroIncidencias())).Total);
        Assert.Equal("Empleado", (await s.ConsultarPanelAsync(d.Tecnico)).Perfil.Nombre);
    }

    [Fact]
    public async Task Fase6_panel_empleado_solicitudes_propias_compartidas_y_confirmaciones_sin_filtraciones()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        IIncidenciaService s = ConsultasF6(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        var p = await s.ConsultarPanelAsync(d.Empleado);
        Assert.Equal("Empleado", p.Perfil.Nombre); Assert.Equal("propias", p.Perfil.VistaPanel);
        Assert.Equal(5, IndicadorF6(p, "Mis solicitudes")); Assert.Equal(1, IndicadorF6(p, "En copia"));
        Assert.Equal(3, IndicadorF6(p, "Abiertas (sin resolver)")); Assert.Equal(1, IndicadorF6(p, "En progreso"));
        Assert.Equal(1, p.ConfirmacionesPropias); Assert.Equal(1, IndicadorF6(p, "Resueltas sin confirmación vigente")); Assert.Equal(0, IndicadorF6(p, "Cerradas"));
        Assert.All(p.Recientes, i => Assert.True(i.EsSolicitante)); Assert.Equal(5, p.Recientes.Count);
        Assert.Empty(p.Cargas); Assert.Empty(p.Actividad); Assert.Empty(p.Evolucion); Assert.Null(p.UsuariosActivos);
        var visibles = await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias());
        Assert.Equal(6, visibles.Total); Assert.Contains(visibles.Filas, i => i.Id == d.Incidencias["c"] && i.EsCopia);
        Assert.DoesNotContain(visibles.Filas, i => i.Id == d.Incidencias["j"]);
        var json = JsonSerializer.Serialize(p); Assert.DoesNotContain("SolicitudRestringidaF6", json); Assert.DoesNotContain("NotaInternaPrivadaF6", json);
        Assert.Equal(1, IndicadorF6(await s.ConsultarPanelAsync(d.Oculto), "Mis solicitudes"));
        await CompararIndicadoresF6(s, d.Empleado, p);
    }

    [Fact]
    public async Task Fase6_filtros_combinados_aplican_todos_los_campos_y_escape_de_comodines()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        IIncidenciaService s = ConsultasF6(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        var f = new FiltroIncidencias { Vista = "propias", Grupo = "abiertas", Numero = "inf-261201", Asunto = "CORREO 100%_error",
            Estado = EstadoIncidencia.EnProgreso, Prioridad = PrioridadIncidencia.Alta, CategoriaId = d.Categoria,
            TecnicoId = d.Tecnico, SolicitanteId = d.Empleado, CreacionDesde = new(2026, 12, 1), CreacionHasta = new(2026, 12, 1),
            ActualizacionDesde = new(2026, 12, 2), ActualizacionHasta = new(2026, 12, 2), Orden = "creacion" };
        var pagina = await s.ConsultarListadoAsync(d.Empleado, f);
        Assert.Equal(1, pagina.Total); Assert.Equal(d.Incidencias["b"], Assert.Single(pagina.Filas).Id);
        Assert.Empty((await s.ConsultarListadoAsync(d.Empleado, f with { TecnicoId = d.OtroTecnico })).Filas); // colaborador y asignación finalizada no cuentan como principal
        Assert.Empty((await s.ConsultarListadoAsync(d.Empleado, f with { CategoriaId = d.CategoriaCopia })).Filas);
        Assert.Empty((await s.ConsultarListadoAsync(d.Empleado, f with { Prioridad = PrioridadIncidencia.Baja })).Filas);
        Assert.Empty((await s.ConsultarListadoAsync(d.Empleado, f with { ActualizacionDesde = new DateOnly(2026, 12, 1), ActualizacionHasta = new DateOnly(2026, 12, 1) })).Filas);
        Assert.Equal(d.Incidencias["b"], Assert.Single((await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { Asunto = "%_" })).Filas).Id);
        Assert.Empty((await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { Asunto = "' OR 1=1 --" })).Filas);
    }

    [Fact]
    public async Task Fase6_intervalos_de_fechas_locales_inclusivos_y_cambio_horario()
    {
        var actor = await CrearUsuarioAsync("f6fechas@example.test");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Madrid: 29/03/2026 dura 23 horas y 25/10/2026 dura 25 horas.
        DateTime Utc(int mes, int dia, int hora, int minuto = 0) => new(2026, mes, dia, hora, minuto, 0, DateTimeKind.Utc);
        var valores = new[] { Utc(3, 28, 22, 59), Utc(3, 28, 23), Utc(3, 29, 21, 59), Utc(3, 29, 22), Utc(10, 24, 21, 59), Utc(10, 24, 22), Utc(10, 25, 22, 59), Utc(10, 25, 23) };
        for (var n = 0; n < valores.Length; n++) db.Incidencias.Add(new Incidencia { Numero = $"F6-FECHA-{n}", Asunto = $"Fecha {n}", Descripcion = "Prueba", SolicitanteId = actor, FechaCreacion = valores[n], FechaActualizacion = valores[n] });
        await db.SaveChangesAsync();
        IIncidenciaService s = ConsultasF6(db, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var marzo = await s.ConsultarListadoAsync(actor, new FiltroIncidencias { CreacionDesde = new(2026, 3, 29), CreacionHasta = new(2026, 3, 29) });
        Assert.Equal(2, marzo.Total); Assert.Equal(new[] { "F6-FECHA-2", "F6-FECHA-1" }, marzo.Filas.Select(x => x.Numero).ToArray());
        var octubre = await s.ConsultarListadoAsync(actor, new FiltroIncidencias { ActualizacionDesde = new(2026, 10, 25), ActualizacionHasta = new(2026, 10, 25) });
        Assert.Equal(2, octubre.Total); Assert.Equal(new[] { "F6-FECHA-6", "F6-FECHA-5" }, octubre.Filas.Select(x => x.Numero).ToArray());
    }

    [Fact]
    public async Task Fase6_validacion_de_filtros_y_opciones_no_enumera_informacion_restringida()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        IIncidenciaService s = ConsultasF6(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        var pagina = await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias());
        Assert.DoesNotContain(pagina.Categorias, c => c.Valor == d.CategoriaOculta.ToString(CultureInfo.InvariantCulture));
        Assert.DoesNotContain(pagina.Solicitantes, u => u.Valor == d.Oculto || u.Nombre.Contains("NombreRestringidoF6"));
        Assert.DoesNotContain(pagina.Tecnicos, u => u.Valor == d.TecnicoSinCarga || u.Valor == d.Inactivo);
        Assert.Contains(pagina.Solicitantes, u => u.Valor == d.Otro); // visible por copia
        var prohibida = await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { SolicitanteId = d.Oculto });
        var inexistente = await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { SolicitanteId = "no-existe" });
        Assert.Equal(0, prohibida.Total); Assert.Equal(inexistente.Total, prohibida.Total);
        Assert.Equal(pagina.Solicitantes.ToArray(), prohibida.Solicitantes.ToArray());
        Assert.Equal(0, (await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { CategoriaId = d.CategoriaOculta })).Total);
        var numeroOculto = (await s.ConsultarListadoAsync(d.Admin, new FiltroIncidencias { Asunto = "SolicitudRestringidaF6" })).Filas.Single().Numero;
        Assert.Equal(0, (await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { Numero = numeroOculto })).Total);
        Assert.Equal(0, (await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias { TecnicoId = d.TecnicoSinCarga })).Total);
        FiltroIncidencias[] invalidos = [new() { Vista = "pendientes" }, new() { Vista = "trabajo" }, new() { Vista = "otra" }, new() { Grupo = "todo-ajeno" },
            new() { Estado = (EstadoIncidencia)999 }, new() { Prioridad = (PrioridadIncidencia)(-1) }, new() { CategoriaId = 0 }, new() { Pagina = 0 }, new() { TamanoPagina = 101 },
            new() { Orden = "invalido" }, new() { Numero = new string('A', 21) }, new() { Asunto = "a\0b" },
            new() { CreacionDesde = new(2026, 12, 12), CreacionHasta = new(2026, 12, 1) }, new() { ActualizacionHasta = DateOnly.MaxValue }];
        foreach (var f in invalidos) await Assert.ThrowsAsync<OperacionIncidenciaException>(() => s.ConsultarListadoAsync(d.Empleado, f));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.ConsultarListadoAsync(d.Inactivo, new FiltroIncidencias()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.ConsultarPanelAsync(d.Inactivo));
        Assert.Equal(6, (await s.ConsultarListadoAsync(d.Empleado, new FiltroIncidencias())).Total); // la transacción se libera al rechazar filtros
    }

    private sealed class CapturaSqlF6 : DbCommandInterceptor
    {
        public List<string> Comandos { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Comandos.Add(command.CommandText);
            return new ValueTask<InterceptionResult<DbDataReader>>(result);
        }
    }

    [Fact]
    public async Task Fase6_paginacion_SQL_estable_y_numero_de_consultas_independiente_del_tamano_de_pagina()
    {
        var actor = await CrearUsuarioAsync("f6paginacion@example.test");
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            for (var n = 1; n <= 47; n++) db.Incidencias.Add(new Incidencia { Numero = $"F6-PAG-{n:D3}", Asunto = "Paginación F6", Descripcion = "Prueba", SolicitanteId = actor, FechaCreacion = DiaF6(10), FechaActualizacion = DiaF6(10) });
            await db.SaveChangesAsync();
        }
        var captura = new CapturaSqlF6();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).AddInterceptors(captura).Options;
        await using var contexto = new ApplicationDbContext(options);
        IIncidenciaService s = ConsultasF6(contexto);
        var filtro = new FiltroIncidencias { Vista = "propias", Asunto = "Paginación F6", TamanoPagina = 1 };
        Assert.Single((await s.ConsultarListadoAsync(actor, filtro)).Filas);
        var comandosUno = captura.Comandos.Count;
        captura.Comandos.Clear();
        var uno = await s.ConsultarListadoAsync(actor, filtro with { TamanoPagina = 20 });
        Assert.Equal(47, uno.Total); Assert.Equal(3, uno.TotalPaginas); Assert.Equal(20, uno.Filas.Count);
        Assert.InRange(comandosUno, 1, 12); Assert.Equal(comandosUno, captura.Comandos.Count);
        Assert.Contains(captura.Comandos, sql => sql.Contains("COUNT(", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(captura.Comandos, sql => sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(captura.Comandos, sql => sql.Contains("\"Comentarios\"", StringComparison.Ordinal) || sql.Contains("\"Adjuntos\"", StringComparison.Ordinal));
        captura.Comandos.Clear();
        var dos = await s.ConsultarListadoAsync(actor, filtro with { TamanoPagina = 20, Pagina = 2 });
        Assert.Contains(captura.Comandos, sql => sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase) && sql.Contains("OFFSET", StringComparison.OrdinalIgnoreCase));
        var tres = await s.ConsultarListadoAsync(actor, filtro with { TamanoPagina = 20, Pagina = int.MaxValue });
        Assert.Equal(2, dos.Pagina); Assert.Equal(3, tres.Pagina); Assert.Equal(7, tres.Filas.Count);
        var ids = uno.Filas.Concat(dos.Filas).Concat(tres.Filas).Select(i => i.Id).ToArray();
        Assert.Equal(47, ids.Distinct().Count()); Assert.Equal(ids.OrderByDescending(i => i).ToArray(), ids);
        Assert.Empty(contexto.ChangeTracker.Entries<Incidencia>());
        captura.Comandos.Clear();
        var panel = await s.ConsultarPanelAsync(actor);
        Assert.Equal(47, IndicadorF6(panel, "Mis solicitudes")); Assert.Equal(6, panel.Recientes.Count);
        Assert.InRange(captura.Comandos.Count, 1, 12);
        Assert.Contains(captura.Comandos, sql => sql.Contains("GROUP BY", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(contexto.ChangeTracker.Entries<Incidencia>());
    }

    [Fact]
    public async Task Fase6_confirmacion_vigente_cambia_al_vencer_renovar_y_cerrar_sin_mutar_durante_consulta()
    {
        var empleado = await CrearUsuarioAsync("f6confirm@example.test");
        var tecnico = await CrearUsuarioAsync("f6confirmtec@example.test", "Tecnico");
        var responsable = await CrearUsuarioAsync("f6confirmresp@example.test", "Responsable");
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reloj = new RelojPrueba(AhoraF6);
        IIncidenciaService s = new IncidenciaService(db, reloj, TimeZoneInfo.Utc);
        var i = await s.CrearAsync("Confirmación F6", "Prueba", empleado);
        await s.AsignarTecnicoAsync(i.Id, tecnico, responsable, null);
        await s.CambiarEstadoAsync(i.Id, EstadoIncidencia.EnProgreso, tecnico, null);
        await s.CambiarEstadoAsync(i.Id, EstadoIncidencia.Resuelta, tecnico, "Solución de prueba");
        Assert.Equal(1, (await s.ConsultarPanelAsync(empleado)).ConfirmacionesPropias);
        var primera = await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync();
        reloj.Instante = reloj.Instante.AddDays(7);
        Assert.Equal(0, (await s.ConsultarPanelAsync(empleado)).ConfirmacionesPropias);
        Assert.Equal(1, (await s.ConsultarListadoAsync(empleado, new FiltroIncidencias { Grupo = "sinconfirmacion" })).Total);
        Assert.Equal(EstadoSolicitudConfirmacion.Pendiente, (await db.SolicitudesConfirmacion.AsNoTracking().SingleAsync()).Estado); // no escritura por GET
        await s.RenovarConfirmacionAsync(i.Id, responsable);
        var nueva = await db.SolicitudesConfirmacion.AsNoTracking().OrderByDescending(x => x.Id).FirstAsync();
        Assert.NotEqual(primera.Id, nueva.Id); Assert.Equal(1, (await s.ConsultarPanelAsync(empleado)).ConfirmacionesPropias);
        await s.CambiarEstadoAsync(i.Id, EstadoIncidencia.Cerrada, empleado, null, nueva.Id);
        Assert.Equal(0, (await s.ConsultarPanelAsync(empleado)).ConfirmacionesPropias);
        Assert.Equal(1, (await s.ConsultarListadoAsync(empleado, new FiltroIncidencias { Estado = EstadoIncidencia.Cerrada })).Total);
        Assert.Equal(2, await db.SolicitudesConfirmacion.CountAsync());
    }

    [Fact]
    public async Task Fase6_roles_multiples_y_controlador_no_confian_en_roles_declarados_por_el_cliente()
    {
        var d = await PrepararDatosF6Async();
        using var scope = _app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        IIncidenciaService s = ConsultasF6(sp.GetRequiredService<ApplicationDbContext>());
        // Las claims sintéticas no alteran la regla de visibilidad persistida.
        var falso = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, d.Empleado), new Claim(ClaimTypes.Role, "Administrador") }, "Prueba"));
        var controller = Incidencias(sp, falso);
        Assert.IsType<BadRequestObjectResult>(await controller.Index(vista: "pendientes"));
        var pagina = Assert.IsType<PaginaIncidencias>(Assert.IsType<ViewResult>(await controller.Index(solicitanteId: d.Oculto)).Model);
        Assert.Equal(0, pagina.Total);
        var manager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var usuario = await manager.FindByIdAsync(d.Tecnico);
        Assert.True((await manager.AddToRoleAsync(usuario!, "Responsable")).Succeeded);
        var panel = await s.ConsultarPanelAsync(d.Tecnico);
        Assert.Equal("Responsable", panel.Perfil.Nombre); Assert.Equal(10, panel.Estados.Sum(e => e.Total));
        Assert.Contains(panel.Perfil.Vistas(), v => v.Valor == "trabajo"); Assert.Contains(panel.Perfil.Vistas(), v => v.Valor == "pendientes");
        Assert.True((await manager.AddToRoleAsync(usuario!, "Administrador")).Succeeded);
        Assert.Equal("Administrador", (await s.ConsultarPanelAsync(d.Tecnico)).Perfil.Nombre);
    }

    [Fact]
    public void Fase6_rutas_de_paginacion_conservan_todos_los_filtros_y_formatos()
    {
        var f = new FiltroIncidencias { Vista = "trabajo", Grupo = "altas", Numero = "INF-26", Asunto = "100%_error & texto", Estado = EstadoIncidencia.EnProgreso,
            Prioridad = PrioridadIncidencia.Critica, CategoriaId = 4, TecnicoId = "t", SolicitanteId = "s",
            CreacionDesde = new(2026, 3, 1), CreacionHasta = new(2026, 3, 31), ActualizacionDesde = new(2026, 4, 1), ActualizacionHasta = new(2026, 4, 30), Orden = "creacion", Pagina = 2, TamanoPagina = 20 };
        var anterior = ConsultaIncidenciasUi.Ruta(f, 1); var siguiente = ConsultaIncidenciasUi.Ruta(f, 3);
        Assert.Equal(16, anterior.Count); Assert.Equal("1", anterior["pagina"]); Assert.Equal("3", siguiente["pagina"]);
        foreach (var par in anterior.Where(x => x.Key != "pagina")) Assert.Equal(par.Value, siguiente[par.Key]);
        Assert.Equal("2026-03-01", siguiente["creacionDesde"]); Assert.Equal("2026-04-30", siguiente["actualizacionHasta"]);
        Assert.Equal("100%_error & texto", siguiente["asunto"]); Assert.Equal("Critica", siguiente["prioridad"]); Assert.Equal("EnProgreso", siguiente["estado"]);
    }

    [Fact]
    public async Task Fase6_HTTP_paneles_Razor_filtros_GET_paginacion_y_permisos()
    {
        var d = await PrepararDatosF6Async();
        var cuentas = new[] { "admin@example.test", "f6responsable@example.test", "f6tecnico@example.test", "f6empleado@example.test" };
        var cookies = new List<string>();
        foreach (var email in cuentas) { var login = await LoginAsync(email); Assert.NotNull(login.Cookie); cookies.Add(login.Cookie!); }
        _app.Urls.Clear(); _app.Urls.Add("http://127.0.0.1:0");
        _app.UseRouting(); _app.UseAuthentication(); _app.UseAuthorization();
        _app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await _app.StartAsync();
        try
        {
            using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
            var url = _app.Urls.Single();
            async Task<HttpResponseMessage> Get(string ruta, string cookie)
            {
                using var peticion = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(url), ruta));
                peticion.Headers.TryAddWithoutValidation("Cookie", cookie); return await cliente.SendAsync(peticion);
            }
            var distintivos = new[] { "Usuarios activos", "Carga de trabajo por técnico", "Mis incidencias activas", "Mis solicitudes" };
            for (var n = 0; n < cookies.Count; n++)
            {
                using var r = await Get("/", cookies[n]); Assert.Equal(HttpStatusCode.OK, r.StatusCode);
                var html = WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()); Assert.Contains(distintivos[n], html);
                Assert.DoesNotContain("NotaInternaPrivadaF6", html); Assert.DoesNotContain("MotivoPrivadoF6", html);
                if (n > 0) Assert.DoesNotContain("Usuarios activos", html);
                if (n >= 2) Assert.DoesNotContain("SolicitudRestringidaF6", html);
                if (n == 3) Assert.DoesNotContain("NombreRestringidoF6", html);
            }
            using (var usuarios = await Get("/Usuarios?vista=tecnicosactivos", cookies[0]))
            {
                Assert.Equal(HttpStatusCode.OK, usuarios.StatusCode); var html = WebUtility.HtmlDecode(await usuarios.Content.ReadAsStringAsync());
                Assert.Contains("3 cuentas en esta vista", html); Assert.DoesNotContain("f6inactivo@example.test", html); Assert.DoesNotContain("f6empleado@example.test", html);
            }
            using (var usuarios = await Get("/Usuarios?vista=activos", cookies[1]))
                Assert.True(usuarios.StatusCode == HttpStatusCode.Forbidden || usuarios.StatusCode == HttpStatusCode.Redirect && usuarios.Headers.Location?.OriginalString.Contains("/Cuenta/AccesoDenegado", StringComparison.Ordinal) == true);
            var consulta = "/Incidencias?vista=propias&asunto=SolicitudF6&grupo=abiertas&tamanoPagina=1&pagina=1&orden=actualizacion";
            using var pagina = await Get(consulta, cookies[3]); Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
            var htmlPagina = await pagina.Content.ReadAsStringAsync(); var decoded = WebUtility.HtmlDecode(htmlPagina);
            Assert.Contains("3 resultados", decoded); Assert.Contains("Página 1 de 3", decoded); Assert.DoesNotContain("SolicitudRestringidaF6", decoded);
            Assert.DoesNotContain("CategoriaRestringidaF6", decoded); Assert.DoesNotContain("NombreRestringidoF6", decoded);
            var etiqueta = Regex.Matches(htmlPagina, "<a\\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().Single(m => m.Value.Contains("rel=\"next\"", StringComparison.OrdinalIgnoreCase)).Value;
            var href = WebUtility.HtmlDecode(Regex.Match(etiqueta, "href=\"([^\"]+)\"", RegexOptions.IgnoreCase).Groups[1].Value);
            Assert.False(string.IsNullOrEmpty(href));
            var pars = QueryHelpers.ParseQuery(new Uri(new Uri(url), href).Query);
            Assert.Equal("propias", pars["vista"].ToString()); Assert.Equal("SolicitudF6", pars["asunto"].ToString()); Assert.Equal("abiertas", pars["grupo"].ToString());
            Assert.Equal("1", pars["tamanoPagina"].ToString()); Assert.Equal("2", pars["pagina"].ToString()); Assert.Equal("actualizacion", pars["orden"].ToString());
            using (var siguiente = await Get(href, cookies[3])) { Assert.Equal(HttpStatusCode.OK, siguiente.StatusCode); Assert.Contains("Página 2 de 3", WebUtility.HtmlDecode(await siguiente.Content.ReadAsStringAsync())); }
            using (var ajena = await Get("/Incidencias?solicitanteId=" + Uri.EscapeDataString(d.Oculto), cookies[3]))
            {
                Assert.Equal(HttpStatusCode.OK, ajena.StatusCode); var html = WebUtility.HtmlDecode(await ajena.Content.ReadAsStringAsync()); Assert.Contains("0 resultados", html); Assert.DoesNotContain("NombreRestringidoF6", html);
            }
            foreach (var ruta in new[] { "/Incidencias?vista=pendientes", "/Incidencias?estado=999", "/Incidencias?pagina=no-numero", "/Incidencias?creacionDesde=2026-12-12&creacionHasta=2026-12-01" })
            { using var invalida = await Get(ruta, cookies[3]); Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode); }
        }
        finally { await _app.StopAsync(); }
    }
}
