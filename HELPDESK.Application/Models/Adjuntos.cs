namespace HELPDESK.Application.Models;
public sealed record AdjuntoInfo(int Id, int IncidenciaId, string UsuarioId, string NombreArchivo, string TipoContenido, long Tamano, DateTime FechaSubida, bool PuedeEliminar);
public sealed record ArchivoDescarga(Stream Contenido, string NombreArchivo, string TipoContenido);
public sealed record ResultadoEliminacion(bool ArchivoAusente, bool LimpiezaPendiente);
