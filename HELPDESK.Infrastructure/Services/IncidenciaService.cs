using System.Data;
using System.Globalization;
using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HELPDESK.Infrastructure.Services;

public partial class IncidenciaService : IIncidenciaService
{
    private readonly ApplicationDbContext _context;
    private readonly TimeProvider _reloj;
    private readonly TimeZoneInfo _zona;

    public IncidenciaService(ApplicationDbContext context, TimeProvider? reloj = null, TimeZoneInfo? zona = null)
    {
        _context = context;
        _reloj = reloj ?? TimeProvider.System;
        _zona = zona ?? TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
    }

    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    // El proveedor SQLite usa una transacción no diferida para Serializable.
    // Se adquiere el bloqueo de escritura antes de leer número, estado, roles o participantes.
    // Esto serializa las mutaciones incluso entre distintas instancias de la aplicación.
    private Task<IDbContextTransaction> BloquearAsync() =>
        _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

    private Task<bool> ActivoAsync(string id) =>
        _context.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Activo);

    private IQueryable<string> UsuariosConRol(params string[] roles) =>
        from ur in _context.UserRoles
        join r in _context.Roles on ur.RoleId equals r.Id
        where roles.Contains(r.NormalizedName!)
        select ur.UserId;

    private Task<bool> TieneRolAsync(string id, params string[] roles) =>
        UsuariosConRol(roles).AnyAsync(usuarioId => usuarioId == id);

    public async Task<bool> PuedeGestionarAsync(string usuarioId) =>
        await ActivoAsync(usuarioId) &&
        await TieneRolAsync(usuarioId, "ADMINISTRADOR", "RESPONSABLE");

    private async Task ExigirActivoAsync(string id)
    {
        if (!await ActivoAsync(id))
            throw new UnauthorizedAccessException();
    }

    private async Task ExigirGestorAsync(string id)
    {
        if (!await PuedeGestionarAsync(id))
            throw new UnauthorizedAccessException();
    }

    // Una sola regla de visibilidad para listado, detalle y comprobación puntual.
    // Se consultan roles persistidos, no los roles remitidos por el navegador.
    private IQueryable<Incidencia> Visibles(string id)
    {
        var gestores = UsuariosConRol("ADMINISTRADOR", "RESPONSABLE");
        var tecnicos = UsuariosConRol("TECNICO");
        return _context.Incidencias.AsNoTracking().Where(i =>
            _context.Users.Any(u => u.Id == id && u.Activo) &&
            (gestores.Contains(id) || i.SolicitanteId == id ||
             _context.ParticipantesIncidencia.Any(p =>
                 p.IncidenciaId == i.Id && p.UsuarioId == id && p.FechaFin == null &&
                 (p.Tipo == TipoParticipacion.PersonaEnCopia ||
                  (tecnicos.Contains(id) &&
                   (p.Tipo == TipoParticipacion.TecnicoAsignado ||
                    p.Tipo == TipoParticipacion.TecnicoColaborador))))));
    }

    public async Task<List<Incidencia>> ObtenerVisiblesAsync(string usuarioId)
    {
        await ExigirActivoAsync(usuarioId);
        return await Visibles(usuarioId)
            .OrderByDescending(i => i.FechaCreacion).ThenByDescending(i => i.Id).ToListAsync();
    }

    public async Task<List<int>> ObtenerIdsVisiblesAsync(string usuarioId)
    {
        await ExigirActivoAsync(usuarioId);
        return await Visibles(usuarioId).Select(i => i.Id).ToListAsync();
    }

    public Task<Incidencia?> ObtenerPorIdAsync(int id, string usuarioId) =>
        Visibles(usuarioId).SingleOrDefaultAsync(i => i.Id == id);

    public Task<bool> PuedeConsultarAsync(int id, string usuarioId) =>
        Visibles(usuarioId).AnyAsync(i => i.Id == id);

    private async Task ExigirConsultaAsync(int id, string usuarioId)
    {
        if (!await PuedeConsultarAsync(id, usuarioId))
            throw new UnauthorizedAccessException();
    }

    private async Task<Incidencia> CargarAsync(int id)
    {
        var incidencia = await _context.Incidencias.SingleOrDefaultAsync(i => i.Id == id)
            ?? throw new OperacionIncidenciaException("Incidencia no encontrada.");
        // El contexto puede reutilizarse en pruebas o servicios compuestos.
        await _context.Entry(incidencia).ReloadAsync();
        return incidencia;
    }

    private static void ValidarMotivo(string? motivo)
    {
        if (motivo?.Length > 1000)
            throw new OperacionIncidenciaException("El motivo no puede superar 1000 caracteres.");
    }

    private void RegistrarEstado(Incidencia incidencia, EstadoIncidencia? anterior,
        string actor, string? motivo, DateTime ahora)
    {
        _context.HistorialEstados.Add(new HistorialEstado
        {
            IncidenciaId = incidencia.Id,
            EstadoAnterior = anterior,
            EstadoNuevo = incidencia.Estado,
            UsuarioId = actor,
            Motivo = motivo,
            FechaCambio = ahora
        });
    }

    public async Task<Incidencia> CrearAsync(string asunto, string descripcion, string solicitanteId)
    {
        if (string.IsNullOrWhiteSpace(asunto) || asunto.Length > 150 ||
            string.IsNullOrWhiteSpace(descripcion) || descripcion.Length > 4000)
            throw new OperacionIncidenciaException("Asunto o descripción inválidos.");

        await using var tx = await BloquearAsync();
        await ExigirActivoAsync(solicitanteId);

        var ahora = Ahora;
        var dia = TimeZoneInfo.ConvertTimeFromUtc(ahora, _zona);
        var prefijo = "INF-" + dia.ToString("yyMMdd", CultureInfo.InvariantCulture) + "-";
        var numeros = await _context.Incidencias
            .Where(i => i.Numero.StartsWith(prefijo)).Select(i => i.Numero).ToListAsync();
        // No se usa Count: un hueco histórico no debe causar una colisión.
        var secuencia = numeros.Select(n =>
            int.TryParse(n[prefijo.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var v)
                ? v : 0).DefaultIfEmpty().Max();
        // D3 representa un mínimo de tres cifras. El campo existente admite hasta 20 caracteres.
        if (secuencia >= 999_999_999)
            throw new OperacionIncidenciaException("Se ha agotado la numeración diaria disponible.");

        var incidencia = new Incidencia
        {
            Numero = prefijo + (secuencia + 1).ToString("D3", CultureInfo.InvariantCulture),
            Asunto = asunto.Trim(),
            Descripcion = descripcion.Trim(),
            SolicitanteId = solicitanteId,
            Estado = EstadoIncidencia.Nueva,
            Prioridad = PrioridadIncidencia.Normal,
            FechaCreacion = ahora,
            FechaActualizacion = ahora
        };
        _context.Incidencias.Add(incidencia);
        await _context.SaveChangesAsync(); // El ID se genera antes del historial.
        RegistrarEstado(incidencia, null, solicitanteId, "Creación", ahora);
        AuditoriaEventos.Registrar(_context, solicitanteId, "IncidenciaCreada", "Incidencia", incidencia.Id, ahora);
        await AvisarAsync(incidencia, solicitanteId, "Nueva incidencia", "Se ha registrado una incidencia.", true);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
        return incidencia;
    }

    private IQueryable<ParticipanteIncidencia> ParticipacionesActivas(int id) =>
        _context.ParticipantesIncidencia.Where(p => p.IncidenciaId == id && p.FechaFin == null);

    private IQueryable<ParticipanteIncidencia> PrincipalesActivos(int id) =>
        ParticipacionesActivas(id).Where(p => p.Tipo == TipoParticipacion.TecnicoAsignado);

    public async Task<string?> ObtenerTecnicoAsignadoIdAsync(int incidenciaId, string usuarioId)
    {
        await ExigirConsultaAsync(incidenciaId, usuarioId);
        var visibles = Visibles(usuarioId).Select(i => i.Id);
        return await PrincipalesActivos(incidenciaId).Where(p => visibles.Contains(p.IncidenciaId))
            .Select(p => p.UsuarioId).FirstOrDefaultAsync();
    }

    private static void ExigirEditable(Incidencia incidencia)
    {
        if (incidencia.Estado is EstadoIncidencia.Resuelta or EstadoIncidencia.Cerrada)
            throw new OperacionIncidenciaException("Reabre la incidencia antes de modificar su asignación o participantes.");
    }

    public async Task AsignarTecnicoAsync(int incidenciaId, string tecnicoId, string responsableId, string? motivo)
    {
        ValidarMotivo(motivo);
        await using var tx = await BloquearAsync();
        await ExigirGestorAsync(responsableId);
        if (!await ActivoAsync(tecnicoId) || !await TieneRolAsync(tecnicoId, "TECNICO"))
            throw new OperacionIncidenciaException("Técnico inválido o inactivo.");

        var incidencia = await CargarAsync(incidenciaId);
        ExigirEditable(incidencia);
        var actuales = await PrincipalesActivos(incidenciaId).ToListAsync();
        if (actuales.Count > 1)
            throw new OperacionIncidenciaException("Existen asignaciones principales duplicadas. Contacta con administración.");
        var anterior = actuales.SingleOrDefault();
        if (anterior?.UsuarioId == tecnicoId)
        {
            await tx.CommitAsync();
            return;
        }

        var ahora = Ahora;
        if (anterior != null)
            anterior.FechaFin = ahora;

        // Si el nuevo principal era colaborador, finalizamos esa participación.
        var colaboradores = await ParticipacionesActivas(incidenciaId)
            .Where(p => p.UsuarioId == tecnicoId && p.Tipo == TipoParticipacion.TecnicoColaborador).ToListAsync();
        foreach (var colaborador in colaboradores)
        {
            colaborador.FechaFin = ahora;
            RegistrarParticipacion(colaborador, responsableId, true, ahora);
        }

        _context.ParticipantesIncidencia.Add(new ParticipanteIncidencia
        {
            IncidenciaId = incidenciaId, UsuarioId = tecnicoId,
            Tipo = TipoParticipacion.TecnicoAsignado, FechaIncorporacion = ahora
        });
        _context.HistorialAsignaciones.Add(new HistorialAsignacion
        {
            IncidenciaId = incidenciaId, TecnicoAnteriorId = anterior?.UsuarioId,
            TecnicoNuevoId = tecnicoId, ResponsableId = responsableId,
            Motivo = motivo, FechaAsignacion = ahora
        });

        // Solo una asignación inicial cambia el estado de trabajo.
        var estadoAnterior = incidencia.Estado;
        if (estadoAnterior is EstadoIncidencia.Nueva or EstadoIncidencia.PendienteAsignacion)
        {
            incidencia.Estado = EstadoIncidencia.Asignada;
            RegistrarEstado(incidencia, estadoAnterior, responsableId, motivo, ahora);
            AuditoriaEventos.Registrar(_context, responsableId, "EstadoIncidenciaCambiado", "Incidencia", incidenciaId, ahora);
        }
        incidencia.FechaActualizacion = ahora;
        AuditoriaEventos.Registrar(_context, responsableId, anterior == null ? "TecnicoAsignado" : "TecnicoReasignado", "Incidencia", incidenciaId, ahora);
        await _context.SaveChangesAsync();
        await AvisarAsync(incidencia, responsableId, anterior == null ? "Asignación de incidencia" : "Reasignación de incidencia", "Se ha actualizado la asignación.", false, tecnicoId, incluirParticipantes: estadoAnterior != incidencia.Estado, incluirActor: tecnicoId == responsableId);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task<bool> TecnicoParticipanteAsync(int id, string actor) =>
        await TieneRolAsync(actor, "TECNICO") &&
        await ParticipacionesActivas(id).AnyAsync(p => p.UsuarioId == actor &&
            (p.Tipo == TipoParticipacion.TecnicoAsignado || p.Tipo == TipoParticipacion.TecnicoColaborador));

    public async Task<bool> PuedeVerNotasInternasAsync(int id, string usuarioId) =>
        await PuedeConsultarAsync(id, usuarioId) &&
        (await PuedeGestionarAsync(usuarioId) || await TecnicoParticipanteAsync(id, usuarioId));

    private void RegistrarParticipacion(ParticipanteIncidencia p, string actor, bool finalizar, DateTime ahora)
    {
        _context.RegistrosAuditoria.Add(new RegistroAuditoria
        {
            UsuarioId = actor, Accion = finalizar ? "ParticipacionFinalizada" : "ParticipacionIncorporada",
            ElementoAfectado = "ParticipacionIncidencia", IdentificadorElemento = p.Id.ToString(CultureInfo.InvariantCulture),
            Detalles = p.IncidenciaId.ToString(CultureInfo.InvariantCulture), FechaAccion = ahora
        });
    }

    public async Task<List<RegistroAuditoria>> HistorialParticipacionesAsync(int id, string usuarioId)
    {
        await ExigirConsultaAsync(id, usuarioId);
        var clave = id.ToString(CultureInfo.InvariantCulture);
        var visibles = Visibles(usuarioId);
        return await _context.RegistrosAuditoria.AsNoTracking().Where(r =>
            r.ElementoAfectado == "ParticipacionIncidencia" && r.Detalles == clave &&
            (r.Accion == "ParticipacionIncorporada" || r.Accion == "ParticipacionFinalizada") &&
            visibles.Any(i => i.Id == id)).OrderBy(r => r.FechaAccion).ThenBy(r => r.Id).ToListAsync();
    }

    // La misma función decide las opciones de la interfaz y las transiciones aceptadas.
    private async Task<List<EstadoIncidencia>> CalcularTransicionesAsync(Incidencia incidencia, string actor)
    {
        var permitidas = new List<EstadoIncidencia>();
        if (!await ActivoAsync(actor)) return permitidas;
        var gestor = await PuedeGestionarAsync(actor);
        var tecnico = await TecnicoParticipanteAsync(incidencia.Id, actor);
        var principal = await PrincipalesActivos(incidencia.Id).AnyAsync();

        if (gestor && incidencia.Estado == EstadoIncidencia.Nueva)
            permitidas.Add(EstadoIncidencia.PendienteAsignacion);

        if ((gestor || tecnico) && principal)
        {
            if (incidencia.Estado is EstadoIncidencia.Asignada or EstadoIncidencia.EnEspera)
                permitidas.Add(EstadoIncidencia.EnProgreso);
            if (incidencia.Estado == EstadoIncidencia.EnProgreso)
            {
                permitidas.Add(EstadoIncidencia.EnEspera);
                permitidas.Add(EstadoIncidencia.Resuelta);
            }
        }
        if (incidencia.Estado == EstadoIncidencia.Resuelta && incidencia.SolicitanteId == actor)
        {
            permitidas.Add(EstadoIncidencia.Cerrada);
            if (principal) permitidas.Add(EstadoIncidencia.EnProgreso);
        }
        if (incidencia.Estado == EstadoIncidencia.Cerrada && gestor && principal)
            permitidas.Add(EstadoIncidencia.EnProgreso);
        return permitidas;
    }

    public async Task<List<EstadoIncidencia>> TransicionesAsync(int id, string usuarioId)
    {
        var incidencia = await ObtenerPorIdAsync(id, usuarioId) ?? throw new UnauthorizedAccessException();
        var transiciones = await CalcularTransicionesAsync(incidencia, usuarioId);
        if (incidencia.Estado == EstadoIncidencia.Resuelta && (await ConfirmacionActualAsync(id, usuarioId))?.Estado != EstadoSolicitudConfirmacion.Pendiente)
            transiciones.Clear();
        return transiciones;
    }

    public async Task CambiarEstadoAsync(int incidenciaId, EstadoIncidencia nuevoEstado, string usuarioId, string? motivo, int? solicitudId = null)
    {
        ValidarMotivo(motivo);
        await using var tx = await BloquearAsync();
        await ExigirConsultaAsync(incidenciaId, usuarioId);
        var incidencia = await CargarAsync(incidenciaId);
        var anterior = incidencia.Estado;
        var gestor = await PuedeGestionarAsync(usuarioId);
        var tecnico = await TecnicoParticipanteAsync(incidenciaId, usuarioId);
        var esRespuestaSolicitante = anterior == EstadoIncidencia.Resuelta &&
            (nuevoEstado is EstadoIncidencia.Cerrada or EstadoIncidencia.EnProgreso);

        // Distinguir falta de autorización de una transición inválida para el rol.
        if ((esRespuestaSolicitante && incidencia.SolicitanteId != usuarioId) ||
            (anterior == EstadoIncidencia.Cerrada && !gestor) ||
            (!esRespuestaSolicitante && !gestor && !tecnico) ||
            (nuevoEstado == EstadoIncidencia.PendienteAsignacion && !gestor) ||
            (nuevoEstado == EstadoIncidencia.Cerrada && incidencia.SolicitanteId != usuarioId))
            throw new UnauthorizedAccessException();

        if (!(await CalcularTransicionesAsync(incidencia, usuarioId)).Contains(nuevoEstado))
            throw new OperacionIncidenciaException("Transición no permitida para este usuario y estado.");

        var exigeMotivo = (nuevoEstado is EstadoIncidencia.Resuelta or EstadoIncidencia.EnEspera) ||
            anterior == EstadoIncidencia.Cerrada ||
            (anterior == EstadoIncidencia.Resuelta && nuevoEstado == EstadoIncidencia.EnProgreso);
        if (exigeMotivo && string.IsNullOrWhiteSpace(motivo))
            throw new OperacionIncidenciaException("Indica un motivo o explicación de la solución.");

        if (solicitudId.HasValue && !esRespuestaSolicitante) throw new OperacionIncidenciaException("La solicitud ya no está vigente.");
        var ahora = Ahora;
        if (esRespuestaSolicitante)
        {
            var solicitud = await _context.SolicitudesConfirmacion.SingleOrDefaultAsync(x => x.Id == solicitudId && x.IncidenciaId == incidenciaId);
            if (solicitud != null) await _context.Entry(solicitud).ReloadAsync();
            if (solicitud == null || solicitud.Estado != EstadoSolicitudConfirmacion.Pendiente ||
                !incidencia.FechaResolucion.HasValue || solicitud.FechaSolicitud < incidencia.FechaResolucion.Value ||
                await _context.SolicitudesConfirmacion.AnyAsync(x => x.IncidenciaId == incidenciaId && x.Id > solicitud.Id))
                throw new OperacionIncidenciaException("La solicitud ya no está vigente.");
            if (solicitud.FechaLimite <= ahora)
            {
                solicitud.Estado = EstadoSolicitudConfirmacion.Vencida;
                await _context.SaveChangesAsync(); await tx.CommitAsync();
                throw new OperacionIncidenciaException("El plazo ha vencido. Solicita una renovación.");
            }
            solicitud.Estado = nuevoEstado == EstadoIncidencia.Cerrada ? EstadoSolicitudConfirmacion.Confirmada : EstadoSolicitudConfirmacion.NoConfirmada;
            solicitud.FechaRespuesta = ahora;
            AuditoriaEventos.Registrar(_context, usuarioId, nuevoEstado == EstadoIncidencia.Cerrada ? "ConfirmacionAceptada" : "ConfirmacionRechazada", "SolicitudConfirmacion", solicitud.Id, ahora);
        }
        if (nuevoEstado == EstadoIncidencia.Resuelta)
        {
            if (await _context.SolicitudesConfirmacion.AnyAsync(x => x.IncidenciaId == incidenciaId && x.Estado == EstadoSolicitudConfirmacion.Pendiente))
                throw new OperacionIncidenciaException("Existe una solicitud pendiente incompatible.");
            NuevaSolicitud(incidenciaId, usuarioId, ahora);
        }
        incidencia.Estado = nuevoEstado;
        incidencia.FechaActualizacion = ahora;
        if (nuevoEstado == EstadoIncidencia.Resuelta) incidencia.FechaResolucion = ahora;
        if (nuevoEstado == EstadoIncidencia.Cerrada) incidencia.FechaCierre = ahora;
        if (nuevoEstado == EstadoIncidencia.EnProgreso)
        {
            incidencia.FechaResolucion = null;
            incidencia.FechaCierre = null;
        }
        RegistrarEstado(incidencia, anterior, usuarioId, motivo, ahora);
        AuditoriaEventos.Registrar(_context, usuarioId, nuevoEstado == EstadoIncidencia.Resuelta ? "IncidenciaResuelta" : anterior == EstadoIncidencia.Cerrada ? "IncidenciaReabierta" : "EstadoIncidenciaCambiado", "Incidencia", incidenciaId, ahora);
        if (nuevoEstado == EstadoIncidencia.Resuelta)
        {
            await AvisarAsync(incidencia, usuarioId, "Confirmación pendiente", "Revisa la solución y responde en siete días.", false, incidencia.SolicitanteId, incluirActor: true, tipo: TipoNotificacion.Importante);
            await AvisarAsync(incidencia, usuarioId, "Estado actualizado", "La incidencia está resuelta.", false, incluirParticipantes: true, excluir: incidencia.SolicitanteId);
        }
        else if (esRespuestaSolicitante)
        {
            var confirmada = nuevoEstado == EstadoIncidencia.Cerrada;
            await AvisarAsync(incidencia, usuarioId, confirmada ? "Resolución confirmada" : "Resolución rechazada",
                confirmada ? "El solicitante ha confirmado la solución." : "El solicitante indica que el problema continúa.", true, incluirParticipantes: true);
        }
        else
        {
            var texto = nuevoEstado switch
            {
                EstadoIncidencia.PendienteAsignacion => "Pendiente de asignación",
                EstadoIncidencia.EnProgreso => "En progreso",
                EstadoIncidencia.EnEspera => "En espera",
                _ => nuevoEstado.ToString()
            };
            await AvisarAsync(incidencia, usuarioId, "Estado actualizado", $"Estado: {texto}.", false, incluirParticipantes: true);
        }
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private void NuevaSolicitud(int id, string actor, DateTime ahora) =>
        _context.SolicitudesConfirmacion.Add(new SolicitudConfirmacion { IncidenciaId = id,
            SolicitadaPorId = actor, FechaSolicitud = ahora, FechaLimite = ahora.AddDays(7) });

    public async Task<SolicitudConfirmacion?> ConfirmacionActualAsync(int id, string actor)
    {
        await ExigirConsultaAsync(id, actor);
        var visibles = Visibles(actor);
        var solicitud = await _context.SolicitudesConfirmacion.AsNoTracking().Where(x => x.IncidenciaId == id && visibles.Any(i => i.Id == id))
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        if (solicitud != null && solicitud.Estado == EstadoSolicitudConfirmacion.Pendiente && solicitud.FechaLimite <= Ahora)
            solicitud.Estado = EstadoSolicitudConfirmacion.Vencida; // Proyección; se persiste al intentar responder o renovar.
        return solicitud;
    }

    public async Task RenovarConfirmacionAsync(int id, string actor)
    {
        await using var tx = await BloquearAsync();
        await ExigirGestorAsync(actor);
        var incidencia = await CargarAsync(id);
        if (incidencia.Estado != EstadoIncidencia.Resuelta || !incidencia.FechaResolucion.HasValue) throw new OperacionIncidenciaException("La incidencia no tiene una resolución registrada.");
        var pendientes = await _context.SolicitudesConfirmacion.Where(x => x.IncidenciaId == id && x.Estado == EstadoSolicitudConfirmacion.Pendiente).ToListAsync();
        var ahora = Ahora;
        if (pendientes.Any(x => x.FechaLimite > ahora)) throw new OperacionIncidenciaException("Ya existe una solicitud vigente.");
        foreach (var anterior in pendientes) anterior.Estado = EstadoSolicitudConfirmacion.Vencida;
        NuevaSolicitud(id, actor, ahora);
        AuditoriaEventos.Registrar(_context, actor, "ConfirmacionRenovada", "Incidencia", id, ahora);
        await AvisarAsync(incidencia, actor, "Confirmación renovada", "Dispones de siete días para revisar la solución.", false, incidencia.SolicitanteId, incluirActor: true, tipo: TipoNotificacion.Importante);
        await _context.SaveChangesAsync(); await tx.CommitAsync();
    }

    private async Task AvisarAsync(Incidencia incidencia, string actor, string titulo, string mensaje,
        bool gestores, string? destinatario = null, bool incluirParticipantes = false, bool incluirActor = false, string? excluir = null, TipoNotificacion tipo = TipoNotificacion.Informativa)
    {
        var ids = new HashSet<string>();
        if (gestores) ids.UnionWith(await UsuariosConRol("RESPONSABLE", "ADMINISTRADOR").ToListAsync());
        if (destinatario != null) ids.Add(destinatario);
        if (incluirParticipantes)
        {
            ids.Add(incidencia.SolicitanteId);
            ids.UnionWith(await ParticipacionesActivas(incidencia.Id).Select(x => x.UsuarioId).ToListAsync());
        }
        foreach (var id in ids.Where(x => (incluirActor || x != actor) && x != excluir))
            if (await PuedeConsultarAsync(incidencia.Id, id))
                _context.Notificaciones.Add(new Notificacion { UsuarioId = id, IncidenciaId = incidencia.Id,
                    Titulo = titulo, Mensaje = $"{incidencia.Numero} · {mensaje}", Tipo = tipo, FechaCreacion = Ahora });
    }

    public async Task<List<HistorialEstado>> HistorialEstadosAsync(int id, string usuarioId)
    {
        await ExigirConsultaAsync(id, usuarioId);
        var visibles = Visibles(usuarioId).Select(i => i.Id);
        return await _context.HistorialEstados.AsNoTracking().Where(h => h.IncidenciaId == id && visibles.Contains(h.IncidenciaId))
            .OrderBy(h => h.FechaCambio).ThenBy(h => h.Id).ToListAsync();
    }

    public async Task<List<HistorialAsignacion>> HistorialAsignacionesAsync(int id, string usuarioId)
    {
        await ExigirConsultaAsync(id, usuarioId);
        var visibles = Visibles(usuarioId).Select(i => i.Id);
        return await _context.HistorialAsignaciones.AsNoTracking().Where(h => h.IncidenciaId == id && visibles.Contains(h.IncidenciaId))
            .OrderBy(h => h.FechaAsignacion).ThenBy(h => h.Id).ToListAsync();
    }

    public async Task<List<ParticipanteIncidencia>> ParticipantesAsync(int id, string usuarioId)
    {
        await ExigirConsultaAsync(id, usuarioId);
        var visibles = Visibles(usuarioId).Select(i => i.Id);
        return await _context.ParticipantesIncidencia.AsNoTracking().Where(p => p.IncidenciaId == id && visibles.Contains(p.IncidenciaId))
            .OrderBy(p => p.FechaIncorporacion).ThenBy(p => p.Id).ToListAsync();
    }

    public async Task GestionarParticipanteAsync(int id, string participanteId, TipoParticipacion tipo,
        bool finalizar, string actorId)
    {
        await using var tx = await BloquearAsync();
        await ExigirGestorAsync(actorId);
        var incidencia = await CargarAsync(id);
        ExigirEditable(incidencia);
        if (tipo is not (TipoParticipacion.PersonaEnCopia or TipoParticipacion.TecnicoColaborador))
            throw new OperacionIncidenciaException("Tipo de participación inválido.");

        var existentes = await ParticipacionesActivas(id)
            .Where(p => p.UsuarioId == participanteId && p.Tipo == tipo).ToListAsync();
        var ahora = Ahora;
        if (finalizar)
        {
            if (existentes.Count == 0) { await tx.CommitAsync(); return; }
            foreach (var participante in existentes)
            {
                participante.FechaFin = ahora;
                RegistrarParticipacion(participante, actorId, true, ahora);
            }
        }
        else
        {
            if (!await ActivoAsync(participanteId) ||
                (tipo == TipoParticipacion.TecnicoColaborador && !await TieneRolAsync(participanteId, "TECNICO")))
                throw new OperacionIncidenciaException("Participante no válido o inactivo.");
            if (tipo == TipoParticipacion.TecnicoColaborador &&
                await PrincipalesActivos(id).AnyAsync(p => p.UsuarioId == participanteId))
                throw new OperacionIncidenciaException("El usuario ya es técnico principal.");
            if (existentes.Count > 0) { await tx.CommitAsync(); return; }
            var nuevo = new ParticipanteIncidencia
            {
                IncidenciaId = id, UsuarioId = participanteId, Tipo = tipo, FechaIncorporacion = ahora
            };
            _context.ParticipantesIncidencia.Add(nuevo);
            await _context.SaveChangesAsync(); // ID real; aún dentro de la misma transacción.
            RegistrarParticipacion(nuevo, actorId, false, ahora);
            await AvisarAsync(incidencia, actorId, "Nueva participación", "Se te ha incorporado a una incidencia.", false, participanteId, incluirActor: true);
        }
        incidencia.FechaActualizacion = ahora;
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
