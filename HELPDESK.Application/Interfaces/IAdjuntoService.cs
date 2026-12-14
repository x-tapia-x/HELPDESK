using HELPDESK.Application.Models;
namespace HELPDESK.Application.Interfaces;
public interface IAdjuntoService
{
    Task<AdjuntoInfo> SubirAsync(int incidenciaId, string usuarioId, string nombreArchivo, Stream contenido, CancellationToken cancellationToken = default);
    Task<ArchivoDescarga?> DescargarAsync(int incidenciaId, int adjuntoId, string usuarioId);
    Task<List<AdjuntoInfo>> ObtenerPorIncidenciaAsync(int incidenciaId, string usuarioId);
    Task<ResultadoEliminacion> EliminarAsync(int incidenciaId, int adjuntoId, string usuarioId);
}
