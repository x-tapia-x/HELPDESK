using HELPDESK.Application.Models;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;

namespace HELPDESK.Application.Interfaces;

public interface IIncidenciaService
{
    Task<Incidencia> CrearAsync(string asunto, string descripcion, string solicitanteId);

    // Las consultas de aplicación siempre reciben la identidad del actor.
    Task<PaginaIncidencias> ConsultarListadoAsync(string usuarioId, FiltroIncidencias filtro);
    Task<PanelIncidencias> ConsultarPanelAsync(string usuarioId);
    Task<List<Incidencia>> ObtenerVisiblesAsync(string usuarioId);
    Task<List<int>> ObtenerIdsVisiblesAsync(string usuarioId);
    Task<Incidencia?> ObtenerPorIdAsync(int id, string usuarioId);
    Task<bool> PuedeConsultarAsync(int id, string usuarioId);
    Task<bool> PuedeVerNotasInternasAsync(int id, string usuarioId);
    Task<List<RegistroAuditoria>> HistorialParticipacionesAsync(int id, string usuarioId);
    Task<bool> PuedeGestionarAsync(string usuarioId);
    Task<string?> ObtenerTecnicoAsignadoIdAsync(int incidenciaId, string usuarioId);

    Task AsignarTecnicoAsync(int incidenciaId, string tecnicoId, string responsableId, string? motivo);
    Task<List<EstadoIncidencia>> TransicionesAsync(int id, string usuarioId);
    Task CambiarEstadoAsync(int incidenciaId, EstadoIncidencia nuevoEstado, string usuarioId, string? motivo, int? solicitudId = null);
    Task<SolicitudConfirmacion?> ConfirmacionActualAsync(int id, string actor);
    Task RenovarConfirmacionAsync(int id, string actor);
    Task<List<HistorialEstado>> HistorialEstadosAsync(int id, string usuarioId);
    Task<List<HistorialAsignacion>> HistorialAsignacionesAsync(int id, string usuarioId);
    Task<List<ParticipanteIncidencia>> ParticipantesAsync(int id, string usuarioId);
    Task GestionarParticipanteAsync(int id, string participanteId, TipoParticipacion tipo, bool finalizar, string actorId);
}
