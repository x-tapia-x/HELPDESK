
using HELPDESK.Domain.Enums;
using HELPDESK.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HELPDESK.Web.ViewModels;

public class DetalleIncidenciaViewModel
{
    public SolicitudConfirmacion? Confirmacion { get; set; }
    public bool PuedeRenovarConfirmacion { get; set; }
    public List<Comentario> Comentarios { get; set; } = new();
    public bool PuedeNotasInternas { get; set; }
    public List<RegistroAuditoria> AuditoriaParticipaciones { get; set; } = new();
    public record Evento(DateTime Fecha, string Titulo, string? Actor, string? Motivo);
    private static string EstadoTexto(EstadoIncidencia estado) => estado switch
    {
        EstadoIncidencia.PendienteAsignacion => "Pendiente de asignación",
        EstadoIncidencia.EnProgreso => "En progreso",
        EstadoIncidencia.EnEspera => "En espera",
        _ => estado.ToString()
    };
    public IEnumerable<Evento> Actividad()
    {
        var estados = HistorialEstados.Select(h => new Evento(h.FechaCambio,
            $"{(h.EstadoAnterior.HasValue ? EstadoTexto(h.EstadoAnterior.Value) : "Creación")} → {EstadoTexto(h.EstadoNuevo)}", h.UsuarioId, h.Motivo));
        var asignaciones = HistorialAsignaciones.Select(h => new Evento(h.FechaAsignacion,
            $"Asignación: {Nombre(h.TecnicoAnteriorId)} → {Nombre(h.TecnicoNuevoId)}", h.ResponsableId, h.Motivo));
        var participaciones = new List<Evento>();
        foreach (var p in Participantes.Where(p => p.Tipo != TipoParticipacion.TecnicoAsignado))
        {
            string? Actor(string accion) => AuditoriaParticipaciones.FirstOrDefault(a => a.Accion == accion &&
                a.IdentificadorElemento == p.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))?.UsuarioId;
            var tipo = p.Tipo == TipoParticipacion.PersonaEnCopia ? "persona en copia" : "técnico colaborador";
            participaciones.Add(new Evento(p.FechaIncorporacion, $"Incorporación: {Nombre(p.UsuarioId)} ({tipo})", Actor("ParticipacionIncorporada"), null));
            if (p.FechaFin is DateTime fin)
                participaciones.Add(new Evento(fin, $"Finalización: {Nombre(p.UsuarioId)} ({tipo})", Actor("ParticipacionFinalizada"), null));
        }
        return estados.Concat(asignaciones).Concat(participaciones).OrderBy(e => e.Fecha);
    }
    public string SolicitanteNombre { get; set; } = string.Empty;
    public bool PuedeGestionar { get; set; }
    public List<EstadoIncidencia> Transiciones { get; set; } = new();
    public List<HistorialEstado> HistorialEstados { get; set; } = new();
    public List<HistorialAsignacion> HistorialAsignaciones { get; set; } = new();
    public List<ParticipanteIncidencia> Participantes { get; set; } = new();
    public List<SelectListItem> UsuariosDisponibles { get; set; } = new();
    public Dictionary<string, string> Nombres { get; set; } = new();
    public string Nombre(string? id) => id == null ? "—" : Nombres.GetValueOrDefault(id, "Usuario");
    public string EtiquetaTransicion(EstadoIncidencia destino) => (Estado, destino) switch
    {
        (EstadoIncidencia.Resuelta, EstadoIncidencia.Cerrada) => "Confirmar resolución y cerrar",
        (EstadoIncidencia.Resuelta, EstadoIncidencia.EnProgreso) => "Rechazar resolución (volver a En progreso)",
        (EstadoIncidencia.Cerrada, EstadoIncidencia.EnProgreso) => "Reabrir incidencia",
        (_, EstadoIncidencia.PendienteAsignacion) => "Marcar pendiente de asignación",
        (_, EstadoIncidencia.EnProgreso) => "Pasar a En progreso",
        (_, EstadoIncidencia.EnEspera) => "Poner en espera",
        (_, EstadoIncidencia.Resuelta) => "Resolver incidencia",
        _ => destino.ToString()
    };
    public int Id { get; set; }

    public string Numero { get; set; } = string.Empty;

    public string Asunto { get; set; } = string.Empty;

    public string Descripcion { get; set; } = string.Empty;

    public int? CategoriaId { get; set; }

    public EstadoIncidencia Estado { get; set; }

    public PrioridadIncidencia Prioridad { get; set; }

    public DateTime FechaCreacion { get; set; }

    public DateTime FechaActualizacion { get; set; }

    public DateTime? FechaResolucion { get; set; }

    public DateTime? FechaCierre { get; set; }

    public string? TecnicoAsignadoNombre { get; set; }

    public string? TecnicoAsignadoEmail { get; set; }
}

