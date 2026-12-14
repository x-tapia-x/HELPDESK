using System.Data;
using System.Globalization;
using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Models;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HELPDESK.Infrastructure.Services;

public partial class IncidenciaService
{
    // El snapshot de lectura evita inconsistencias entre los recuentos, las opciones
    // y la página devuelta, incluso si cambia un rol o una participación a la vez.
    // Es diferido: no solicita de entrada un bloqueo de escritura de SQLite.
    private async Task<T> ConsultaConsistenteAsync<T>(Func<Task<T>> consulta)
    {
        if (_context.Database.CurrentTransaction != null) return await consulta();
        await _context.Database.OpenConnectionAsync();
        try
        {
            var conexion = (SqliteConnection)_context.Database.GetDbConnection();
            await using var transaccion = conexion.BeginTransaction(IsolationLevel.Serializable, deferred: true);
            await using var ef = await _context.Database.UseTransactionAsync(transaccion)
                ?? throw new InvalidOperationException("No se pudo asociar la transacción de lectura.");
            var resultado = await consulta();
            await ef.CommitAsync();
            return resultado;
        }
        finally { await _context.Database.CloseConnectionAsync(); }
    }

    private async Task<PerfilIncidencias> PerfilConsultaAsync(string actor)
    {
        await ExigirActivoAsync(actor);
        var roles = await (from ur in _context.UserRoles.AsNoTracking()
                           join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           where ur.UserId == actor
                           select r.NormalizedName).ToListAsync();
        return new(roles.Contains("ADMINISTRADOR"), roles.Contains("RESPONSABLE"), roles.Contains("TECNICO"));
    }

    private IQueryable<ParticipanteIncidencia> TecnicosPrincipalesConsulta() =>
        _context.ParticipantesIncidencia.AsNoTracking().Where(p => p.FechaFin == null && p.Tipo == TipoParticipacion.TecnicoAsignado);

    private IQueryable<Incidencia> PorVista(IQueryable<Incidencia> q, string actor, string vista)
    {
        var p = _context.ParticipantesIncidencia.AsNoTracking().Where(p => p.FechaFin == null && p.UsuarioId == actor);
        return vista switch
        {
            "propias" => q.Where(i => i.SolicitanteId == actor),
            "copia" => q.Where(i => p.Any(x => x.IncidenciaId == i.Id && x.Tipo == TipoParticipacion.PersonaEnCopia)),
            "asignadas" => q.Where(i => p.Any(x => x.IncidenciaId == i.Id && x.Tipo == TipoParticipacion.TecnicoAsignado)),
            "colaboraciones" => q.Where(i => p.Any(x => x.IncidenciaId == i.Id && x.Tipo == TipoParticipacion.TecnicoColaborador)),
            "trabajo" => q.Where(i => p.Any(x => x.IncidenciaId == i.Id && (x.Tipo == TipoParticipacion.TecnicoAsignado || x.Tipo == TipoParticipacion.TecnicoColaborador))),
            "pendientes" => q.Where(i => i.Estado == EstadoIncidencia.Nueva || i.Estado == EstadoIncidencia.PendienteAsignacion),
            "todas" => q,
            _ => throw new OperacionIncidenciaException("Vista de incidencias no válida.")
        };
    }

    private static IQueryable<Incidencia> AbiertasConsulta(IQueryable<Incidencia> q) =>
        q.Where(i => i.Estado != EstadoIncidencia.Resuelta && i.Estado != EstadoIncidencia.Cerrada);

    // Solo la solicitud más reciente, vigente y correspondiente a la resolución actual.
    private IQueryable<int> IdsConfirmacionVigente(DateTime ahora) =>
        from s in _context.SolicitudesConfirmacion.AsNoTracking()
        join i in _context.Incidencias.AsNoTracking() on s.IncidenciaId equals i.Id
        where i.Estado == EstadoIncidencia.Resuelta && i.FechaResolucion.HasValue &&
              s.FechaSolicitud >= i.FechaResolucion.Value && s.Estado == EstadoSolicitudConfirmacion.Pendiente && s.FechaLimite > ahora &&
              !_context.SolicitudesConfirmacion.Any(otra => otra.IncidenciaId == s.IncidenciaId && otra.Id > s.Id)
        select s.IncidenciaId;

    private IQueryable<Incidencia> PorGrupo(IQueryable<Incidencia> q, string? grupo, DateTime ahora)
    {
        var limiteActividad = ahora.AddDays(-7);
        var limiteCierre = ahora.AddDays(-30);
        var pendientes = IdsConfirmacionVigente(ahora);
        return grupo switch
        {
            null or "" => q,
            "abiertas" => AbiertasConsulta(q),
            "altas" => q.Where(i => i.Prioridad == PrioridadIncidencia.Alta || i.Prioridad == PrioridadIncidencia.Critica),
            "confirmacion" => q.Where(i => pendientes.Contains(i.Id)),
            "sinconfirmacion" => q.Where(i => i.Estado == EstadoIncidencia.Resuelta && !pendientes.Contains(i.Id)),
            "sinactividad" => AbiertasConsulta(q).Where(i => i.FechaActualizacion <= limiteActividad),
            "cerradasrecientes" => q.Where(i => i.Estado == EstadoIncidencia.Cerrada && i.FechaCierre >= limiteCierre),
            "atencion" => AbiertasConsulta(q).Where(i => i.Prioridad == PrioridadIncidencia.Alta || i.Prioridad == PrioridadIncidencia.Critica || i.Estado == EstadoIncidencia.EnEspera || i.FechaActualizacion <= limiteActividad),
            _ => throw new OperacionIncidenciaException("Grupo de incidencias no válido.")
        };
    }

    private static string? LimpiarFiltroConsulta(string? texto, int maximo)
    {
        if (texto is null) return null;
        if (texto.Length > maximo || texto.Any(char.IsControl)) throw new OperacionIncidenciaException("Filtro de incidencias no válido.");
        return string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
    }

    private DateTime InicioDiaConsulta(DateOnly dia)
    {
        if (dia.Year < 1900) throw new OperacionIncidenciaException("Fecha fuera del intervalo admitido (1900–9998).");
        try { return TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue), _zona); }
        catch (ArgumentException) { throw new OperacionIncidenciaException("Fecha no válida para la zona horaria configurada."); }
    }

    private void ValidarRangoConsulta(DateOnly? desde, DateOnly? hasta)
    {
        if (desde.HasValue && hasta.HasValue && desde.Value > hasta.Value)
            throw new OperacionIncidenciaException("La fecha inicial no puede ser posterior a la final.");
        if ((desde is DateOnly d && (d.Year is < 1900 or > 9998)) || (hasta is DateOnly h && (h.Year is < 1900 or > 9998)))
            throw new OperacionIncidenciaException("Fecha fuera del intervalo admitido (1900–9998).");
        if (desde.HasValue) _ = InicioDiaConsulta(desde.Value);
        if (hasta.HasValue) _ = InicioDiaConsulta(hasta.Value.AddDays(1));
    }

    private FiltroIncidencias ValidarFiltroConsulta(FiltroIncidencias f, PerfilIncidencias perfil)
    {
        var vista = LimpiarFiltroConsulta(f.Vista, 30) ?? "todas";
        var grupo = LimpiarFiltroConsulta(f.Grupo, 30);
        var orden = LimpiarFiltroConsulta(f.Orden, 30) ?? "actualizacion";
        if (!perfil.Vistas().Any(v => v.Valor == vista) ||
            grupo is not (null or "abiertas" or "altas" or "confirmacion" or "sinconfirmacion" or "sinactividad" or "cerradasrecientes" or "atencion") ||
            orden is not ("actualizacion" or "creacion" or "asignacion") ||
            f.Estado.HasValue && !Enum.IsDefined(f.Estado.Value) || f.Prioridad.HasValue && !Enum.IsDefined(f.Prioridad.Value) ||
            f.CategoriaId is <= 0 || f.Pagina < 1 || f.TamanoPagina is < 1 or > 100)
            throw new OperacionIncidenciaException("Vista, filtros o paginación no válidos.");
        ValidarRangoConsulta(f.CreacionDesde, f.CreacionHasta);
        ValidarRangoConsulta(f.ActualizacionDesde, f.ActualizacionHasta);
        return f with { Vista = vista, Grupo = grupo, Orden = orden,
            Numero = LimpiarFiltroConsulta(f.Numero, 20), Asunto = LimpiarFiltroConsulta(f.Asunto, 150),
            TecnicoId = LimpiarFiltroConsulta(f.TecnicoId, 256), SolicitanteId = LimpiarFiltroConsulta(f.SolicitanteId, 256) };
    }

    // LIKE de SQLite ignora mayúsculas ASCII; los caracteres no ASCII conservan su forma.
    private static string PatronBusqueda(string texto) => "%" + texto.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private IQueryable<Incidencia> AplicarFiltrosConsulta(IQueryable<Incidencia> visibles, string actor, FiltroIncidencias f, DateTime ahora)
    {
        var q = PorGrupo(PorVista(visibles, actor, f.Vista), f.Grupo, ahora);
        if (f.Numero is string numero) { var texto = PatronBusqueda(numero); q = q.Where(i => EF.Functions.Like(i.Numero, texto, "\\")); }
        if (f.Asunto is string asunto) { var texto = PatronBusqueda(asunto); q = q.Where(i => EF.Functions.Like(i.Asunto, texto, "\\")); }
        if (f.Estado is EstadoIncidencia estado) q = q.Where(i => i.Estado == estado);
        if (f.Prioridad is PrioridadIncidencia prioridad) q = q.Where(i => i.Prioridad == prioridad);
        if (f.CategoriaId is int categoria) q = q.Where(i => i.CategoriaId == categoria);
        if (f.SolicitanteId is string solicitante) q = q.Where(i => i.SolicitanteId == solicitante);
        if (f.TecnicoId is string tecnico)
        {
            var principales = TecnicosPrincipalesConsulta();
            q = q.Where(i => principales.Where(p => p.IncidenciaId == i.Id).OrderBy(p => p.Id).Select(p => p.UsuarioId).FirstOrDefault() == tecnico);
        }
        if (f.CreacionDesde is DateOnly cd) { var fecha = InicioDiaConsulta(cd); q = q.Where(i => i.FechaCreacion >= fecha); }
        if (f.CreacionHasta is DateOnly ch) { var fecha = InicioDiaConsulta(ch.AddDays(1)); q = q.Where(i => i.FechaCreacion < fecha); }
        if (f.ActualizacionDesde is DateOnly ad) { var fecha = InicioDiaConsulta(ad); q = q.Where(i => i.FechaActualizacion >= fecha); }
        if (f.ActualizacionHasta is DateOnly ah) { var fecha = InicioDiaConsulta(ah.AddDays(1)); q = q.Where(i => i.FechaActualizacion < fecha); }
        return q;
    }

    private IOrderedQueryable<Incidencia> OrdenConsulta(IQueryable<Incidencia> q, string orden)
    {
        var principales = TecnicosPrincipalesConsulta();
        return orden switch
        {
            "creacion" => q.OrderByDescending(i => i.FechaCreacion).ThenByDescending(i => i.Id),
            "asignacion" => q.OrderByDescending(i => principales.Where(p => p.IncidenciaId == i.Id).OrderBy(p => p.Id).Select(p => (DateTime?)p.FechaIncorporacion).FirstOrDefault()).ThenByDescending(i => i.Id),
            _ => q.OrderByDescending(i => i.FechaActualizacion).ThenByDescending(i => i.Id)
        };
    }

    // Solo se proyecta la página solicitada. Las personas se recuperan en un lote
    // de IDs limitados a la página, nunca mediante una consulta por incidencia.
    private async Task<List<FilaIncidencia>> FilasConsultaAsync(IQueryable<Incidencia> q, string actor, PerfilIncidencias perfil, DateTime ahora)
    {
        var principales = TecnicosPrincipalesConsulta();
        var relaciones = _context.ParticipantesIncidencia.AsNoTracking().Where(p => p.FechaFin == null && p.UsuarioId == actor);
        var pendientes = IdsConfirmacionVigente(ahora);
        var tecnico = perfil.Tecnico;
        var filas = await q.Select(i => new FilaIncidencia
        {
            Id = i.Id, Numero = i.Numero, Asunto = i.Asunto, Estado = i.Estado, Prioridad = i.Prioridad,
            FechaCreacion = i.FechaCreacion, FechaActualizacion = i.FechaActualizacion,
            CategoriaId = i.CategoriaId,
            CategoriaNombre = _context.Categorias.Where(c => c.Id == i.CategoriaId).Select(c => c.Nombre).FirstOrDefault(),
            SolicitanteId = i.SolicitanteId,
            TecnicoId = principales.Where(p => p.IncidenciaId == i.Id).OrderBy(p => p.Id).Select(p => p.UsuarioId).FirstOrDefault(),
            EsSolicitante = i.SolicitanteId == actor,
            EsCopia = relaciones.Any(p => p.IncidenciaId == i.Id && p.Tipo == TipoParticipacion.PersonaEnCopia),
            EsAsignada = tecnico && relaciones.Any(p => p.IncidenciaId == i.Id && p.Tipo == TipoParticipacion.TecnicoAsignado),
            EsColaborador = tecnico && relaciones.Any(p => p.IncidenciaId == i.Id && p.Tipo == TipoParticipacion.TecnicoColaborador),
            ConfirmacionPendiente = pendientes.Contains(i.Id)
        }).ToListAsync();
        var ids = filas.Select(f => f.SolicitanteId).Concat(filas.Select(f => f.TecnicoId).OfType<string>()).Distinct().ToList();
        if (ids.Count == 0) return filas;
        var nombres = await _context.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellidos);
        foreach (var f in filas)
        {
            f.SolicitanteNombre = nombres.GetValueOrDefault(f.SolicitanteId, "Usuario");
            f.TecnicoNombre = f.TecnicoId is string id ? nombres.GetValueOrDefault(id, "Usuario") : null;
        }
        return filas;
    }

    public Task<PaginaIncidencias> ConsultarListadoAsync(string usuarioId, FiltroIncidencias filtro) => ConsultaConsistenteAsync(async () =>
    {
        var perfil = await PerfilConsultaAsync(usuarioId);
        var f = ValidarFiltroConsulta(filtro, perfil);
        var ahora = Ahora;
        var visibles = Visibles(usuarioId);
        var q = AplicarFiltrosConsulta(visibles, usuarioId, f, ahora);
        var total = await q.CountAsync();
        var paginas = Math.Max(1, (int)Math.Ceiling((double)total / f.TamanoPagina));
        f = f with { Pagina = Math.Min(f.Pagina, paginas) };
        var filas = await FilasConsultaAsync(OrdenConsulta(q, f.Orden).Skip((f.Pagina - 1) * f.TamanoPagina).Take(f.TamanoPagina), usuarioId, perfil, ahora);

        // Catálogos restringidos a las incidencias visibles, no a toda la empresa.
        var solicitantes = await _context.Users.AsNoTracking().Where(u => visibles.Any(i => i.SolicitanteId == u.Id))
            .OrderBy(u => u.Apellidos).ThenBy(u => u.Nombre).ThenBy(u => u.Id)
            .Select(u => new OpcionConsulta(u.Id, u.Nombre + " " + u.Apellidos)).ToListAsync();
        var principales = TecnicosPrincipalesConsulta();
        var idsTecnicos = visibles.Select(i => principales.Where(p => p.IncidenciaId == i.Id).OrderBy(p => p.Id).Select(p => p.UsuarioId).FirstOrDefault());
        var tecnicos = await _context.Users.AsNoTracking().Where(u => idsTecnicos.Contains(u.Id))
            .OrderBy(u => u.Apellidos).ThenBy(u => u.Nombre).ThenBy(u => u.Id)
            .Select(u => new OpcionConsulta(u.Id, u.Nombre + " " + u.Apellidos)).ToListAsync();
        var categorias = await _context.Categorias.AsNoTracking().Where(c => visibles.Any(i => i.CategoriaId == c.Id))
            .OrderBy(c => c.Nombre).ThenBy(c => c.Id).Select(c => new { c.Id, c.Nombre }).ToListAsync();
        return new PaginaIncidencias(filas, total, f, perfil, categorias.Select(c => new OpcionConsulta(c.Id.ToString(CultureInfo.InvariantCulture), c.Nombre)).ToList(), tecnicos, solicitantes);
    });

    public Task<PanelIncidencias> ConsultarPanelAsync(string usuarioId) => ConsultaConsistenteAsync(async () =>
    {
        var perfil = await PerfilConsultaAsync(usuarioId);
        var ahora = Ahora;
        var visibles = Visibles(usuarioId);
        var ambito = perfil.VistaPanel;
        var q = PorVista(visibles, usuarioId, ambito);
        var estados = await q.GroupBy(i => i.Estado).Select(g => new ConteoEstado(g.Key, g.Count())).ToListAsync();
        var prioridades = await q.GroupBy(i => i.Prioridad).Select(g => new ConteoPrioridad(g.Key, g.Count())).ToListAsync();
        var mapaEstados = estados.ToDictionary(x => x.Estado, x => x.Total);
        var mapaPrioridades = prioridades.ToDictionary(x => x.Prioridad, x => x.Total);
        int Estado(EstadoIncidencia e) => mapaEstados.GetValueOrDefault(e);
        int Prioridad(PrioridadIncidencia p) => mapaPrioridades.GetValueOrDefault(p);
        var total = estados.Sum(x => x.Total);
        var abiertas = total - Estado(EstadoIncidencia.Resuelta) - Estado(EstadoIncidencia.Cerrada);
        var pendientes = await PorGrupo(q, "confirmacion", ahora).CountAsync();
        var confirmacionesPropias = ambito == "propias" ? pendientes : await PorGrupo(PorVista(visibles, usuarioId, "propias"), "confirmacion", ahora).CountAsync();
        var indicadores = new List<IndicadorIncidencias>();
        void Indicador(string titulo, int n, string? vista = null, EstadoIncidencia? estado = null, string? grupo = null) =>
            indicadores.Add(new(titulo, n, new FiltroIncidencias { Vista = vista ?? ambito, Estado = estado, Grupo = grupo }));

        if (perfil.Administrador) Indicador("Total de incidencias", total);
        if (perfil.Gestor)
        {
            Indicador("Pendientes de asignación", Estado(EstadoIncidencia.Nueva) + Estado(EstadoIncidencia.PendienteAsignacion), "pendientes");
            Indicador("Asignadas · por iniciar", Estado(EstadoIncidencia.Asignada), estado: EstadoIncidencia.Asignada);
        }
        else if (perfil.Tecnico)
        {
            Indicador("Asignadas a mí · por iniciar", await PorVista(visibles, usuarioId, "asignadas").CountAsync(i => i.Estado == EstadoIncidencia.Asignada), "asignadas", EstadoIncidencia.Asignada);
            Indicador("Mis colaboraciones", await PorVista(visibles, usuarioId, "colaboraciones").CountAsync(), "colaboraciones");
        }
        else
        {
            Indicador("Mis solicitudes", total);
            Indicador("En copia", await PorVista(visibles, usuarioId, "copia").CountAsync(), "copia");
        }
        Indicador("Abiertas (sin resolver)", abiertas, grupo: "abiertas");
        Indicador("En progreso", Estado(EstadoIncidencia.EnProgreso), estado: EstadoIncidencia.EnProgreso);
        if (perfil.Gestor || perfil.Tecnico) Indicador("En espera", Estado(EstadoIncidencia.EnEspera), estado: EstadoIncidencia.EnEspera);
        Indicador("Confirmación pendiente", pendientes, grupo: "confirmacion");
        Indicador("Resueltas sin confirmación vigente", Estado(EstadoIncidencia.Resuelta) - pendientes, grupo: "sinconfirmacion");
        if (!perfil.Tecnico || perfil.Gestor) Indicador("Cerradas", Estado(EstadoIncidencia.Cerrada), estado: EstadoIncidencia.Cerrada);
        else Indicador("Cerradas · últimos 30 días", await PorGrupo(q, "cerradasrecientes", ahora).CountAsync(), grupo: "cerradasrecientes");
        Indicador("Prioridad alta o crítica (todos los estados)", Prioridad(PrioridadIncidencia.Alta) + Prioridad(PrioridadIncidencia.Critica), grupo: "altas");
        if (perfil.Gestor) Indicador("Sin actualización de gestión ≥ 7 días", await PorGrupo(q, "sinactividad", ahora).CountAsync(), grupo: "sinactividad");
        if (perfil.Gestor || perfil.Tecnico) Indicador("Requieren atención", await PorGrupo(q, "atencion", ahora).CountAsync(), grupo: "atencion");

        var recientes = await FilasConsultaAsync(OrdenConsulta(perfil.Tecnico && !perfil.Gestor ? AbiertasConsulta(q) : q, "actualizacion").Take(6), usuarioId, perfil, ahora);
        // El empleado recibe solicitudes propias recientes; el panel incluye enlaces a las compartidas.
        List<FilaIncidencia> atencion = perfil.Gestor || perfil.Tecnico ? await FilasConsultaAsync(OrdenConsulta(PorGrupo(q, "atencion", ahora), "actualizacion").Take(6), usuarioId, perfil, ahora) : [];
        List<FilaIncidencia> porAsignar = perfil.Gestor ? await FilasConsultaAsync(OrdenConsulta(PorVista(visibles, usuarioId, "pendientes"), "creacion").Take(6), usuarioId, perfil, ahora) : [];
        List<FilaIncidencia> asignadas = perfil.Tecnico && !perfil.Gestor ? await FilasConsultaAsync(OrdenConsulta(PorVista(visibles, usuarioId, "asignadas"), "asignacion").Take(6), usuarioId, perfil, ahora) : [];

        List<CargaTecnico> cargas = [];
        if (perfil.Gestor)
        {
            // Una sola asignación principal por incidencia, aun ante datos antiguos duplicados.
            // Trabajo abierto = Nueva/Pendiente/Asignada/EnProgreso/EnEspera.
            var principales = TecnicosPrincipalesConsulta();
            var activos = AbiertasConsulta(q);
            var agrupadas = await (from i in activos
                                   join p in principales on i.Id equals p.IncidenciaId
                                   where !principales.Any(x => x.IncidenciaId == p.IncidenciaId && x.Id < p.Id)
                                   group i by p.UsuarioId into g
                                   select new { Id = g.Key, Total = g.Count() }).ToListAsync();
            var ids = agrupadas.Select(x => x.Id).ToList();
            var rolTecnico = UsuariosConRol("TECNICO");
            var personas = await _context.Users.AsNoTracking().Where(u => ids.Contains(u.Id) || u.Activo && rolTecnico.Contains(u.Id))
                .Select(u => new { u.Id, Nombre = u.Nombre + " " + u.Apellidos, u.Activo }).ToListAsync();
            var mapa = agrupadas.ToDictionary(x => x.Id, x => x.Total);
            cargas = personas.Select(u => new CargaTecnico(u.Id, u.Nombre, u.Activo, mapa.GetValueOrDefault(u.Id)))
                .OrderByDescending(x => x.Total).ThenBy(x => x.Nombre).ThenBy(x => x.Id).ToList();
        }

        List<ActividadPanel> actividad = [];
        List<EvolucionDia> evolucion = [];
        int? usuariosActivos = null, tecnicosActivos = null;
        if (perfil.Administrador)
        {
            var rolTecnico = UsuariosConRol("TECNICO");
            usuariosActivos = await _context.Users.AsNoTracking().CountAsync(u => u.Activo);
            tecnicosActivos = await _context.Users.AsNoTracking().CountAsync(u => u.Activo && rolTecnico.Contains(u.Id));
            var cambios = await (from h in _context.HistorialEstados.AsNoTracking() join i in q on h.IncidenciaId equals i.Id
                                 orderby h.FechaCambio descending, h.Id descending
                                 select new { i.Id, i.Numero, h.EstadoNuevo, h.FechaCambio }).Take(8).ToListAsync();
            var asignaciones = await (from h in _context.HistorialAsignaciones.AsNoTracking() join i in q on h.IncidenciaId equals i.Id
                                      orderby h.FechaAsignacion descending, h.Id descending
                                      select new { i.Id, i.Numero, h.TecnicoAnteriorId, h.FechaAsignacion }).Take(8).ToListAsync();
            actividad = cambios.Select(x => new ActividadPanel(x.Id, x.Numero, "Estado: " + NombreEstadoPanel(x.EstadoNuevo), x.FechaCambio))
                .Concat(asignaciones.Select(x => new ActividadPanel(x.Id, x.Numero, x.TecnicoAnteriorId == null ? "Asignación" : "Reasignación", x.FechaAsignacion)))
                .OrderByDescending(x => x.Fecha).ThenByDescending(x => x.IncidenciaId).ThenBy(x => x.Accion).Take(8).ToList();
            var inicio = ahora.Date.AddDays(-13);
            var fin = ahora.Date.AddDays(1);
            // SQLite agrupa por día UTC; las etiquetas indican esta base temporal.
            var creadas = await q.Where(i => i.FechaCreacion >= inicio && i.FechaCreacion < fin)
                .GroupBy(i => i.FechaCreacion.Date).Select(g => new { Dia = g.Key, Total = g.Count() }).ToListAsync();
            var cierres = await (from h in _context.HistorialEstados.AsNoTracking() join i in q on h.IncidenciaId equals i.Id
                                 where h.EstadoNuevo == EstadoIncidencia.Cerrada && h.FechaCambio >= inicio && h.FechaCambio < fin
                                 group h by h.FechaCambio.Date into g select new { Dia = g.Key, Total = g.Count() }).ToListAsync();
            var mapaCreadas = creadas.ToDictionary(x => x.Dia.Date, x => x.Total);
            var mapaCierres = cierres.ToDictionary(x => x.Dia.Date, x => x.Total);
            evolucion = Enumerable.Range(0, 14).Select(n => inicio.AddDays(n)).Select(d => new EvolucionDia(DateOnly.FromDateTime(d), mapaCreadas.GetValueOrDefault(d), mapaCierres.GetValueOrDefault(d))).ToList();
        }
        return new PanelIncidencias
        {
            Perfil = perfil, Indicadores = indicadores,
            Estados = Enum.GetValues<EstadoIncidencia>().Select(e => new ConteoEstado(e, Estado(e))).ToList(),
            Prioridades = Enum.GetValues<PrioridadIncidencia>().Select(p => new ConteoPrioridad(p, Prioridad(p))).ToList(),
            Recientes = recientes, Atencion = atencion, Pendientes = porAsignar, UltimasAsignadas = asignadas,
            Cargas = cargas, Actividad = actividad, Evolucion = evolucion, UsuariosActivos = usuariosActivos, TecnicosActivos = tecnicosActivos,
            ConfirmacionesPropias = confirmacionesPropias
        };
    });

    private static string NombreEstadoPanel(EstadoIncidencia estado) => estado switch
    {
        EstadoIncidencia.PendienteAsignacion => "Pendiente de asignación",
        EstadoIncidencia.EnProgreso => "En progreso",
        EstadoIncidencia.EnEspera => "En espera",
        _ => estado.ToString()
    };
}
