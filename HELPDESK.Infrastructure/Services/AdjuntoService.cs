using System.Data;
using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Application.Models;
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace HELPDESK.Infrastructure.Services;
public sealed class AdjuntoService(ApplicationDbContext context, IIncidenciaService incidencias, AlmacenamientoAdjuntos almacen, TimeProvider reloj, ILogger<AdjuntoService> logger) : IAdjuntoService
{
    private DateTime Ahora => reloj.GetUtcNow().UtcDateTime;
    private async Task ExigirAcceso(int incidenciaId,string usuarioId)
    { if(!await incidencias.PuedeConsultarAsync(incidenciaId,usuarioId))throw new UnauthorizedAccessException(); }
    private async Task VerificarRutaUnicaAsync(int id,string ruta)
    {
        var clave=Path.GetFileName(ruta);var otros=context.Adjuntos.AsNoTracking().Where(a=>a.Id!=id);
        var duplicada=OperatingSystem.IsWindows()?await otros.AnyAsync(a=>a.RutaAlmacenamiento.ToLower()==clave.ToLower()||a.RutaAlmacenamiento.ToLower()==ruta.ToLower()):await otros.AnyAsync(a=>a.RutaAlmacenamiento==clave||a.RutaAlmacenamiento==ruta);
        if(duplicada)throw new OperacionIncidenciaException("El almacenamiento presenta una referencia duplicada. Contacta con administración.");
    }
    private static AdjuntoInfo Info(Adjunto a,bool puedeEliminar)=>new(a.Id,a.IncidenciaId,a.UsuarioId,a.NombreArchivo,a.TipoContenido,a.Tamano,a.FechaSubida,puedeEliminar);
    public async Task<AdjuntoInfo> SubirAsync(int incidenciaId,string usuarioId,string nombreArchivo,Stream contenido,CancellationToken cancellationToken=default)
    {
        await ExigirAcceso(incidenciaId,usuarioId);var(nombre,extension,mime)=ValidacionAdjuntos.Nombre(nombreArchivo);
        var datos=await ValidacionAdjuntos.LeerAsync(contenido,almacen.MaxBytes,cancellationToken);ValidacionAdjuntos.Validar(datos,extension);
        await using var tx=await context.Database.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken);await ExigirAcceso(incidenciaId,usuarioId);
        var clave=Guid.NewGuid().ToString("N");var ruta=almacen.Ruta(clave);bool creado=false,commitIntentado=false;
        try
        {
            almacen.Preparar();await using(var archivo=new FileStream(ruta,FileMode.CreateNew,FileAccess.Write,FileShare.None)){creado=true;await archivo.WriteAsync(datos.AsMemory(),cancellationToken);await archivo.FlushAsync(cancellationToken);archivo.Flush(true);}
            var adjunto=new Adjunto{IncidenciaId=incidenciaId,UsuarioId=usuarioId,NombreArchivo=nombre,RutaAlmacenamiento=clave,TipoContenido=mime,Tamano=datos.LongLength,FechaSubida=Ahora};
            context.Adjuntos.Add(adjunto);await context.SaveChangesAsync(cancellationToken);AuditoriaEventos.Registrar(context,usuarioId,"AdjuntoSubido","Adjunto",adjunto.Id,Ahora);await context.SaveChangesAsync(cancellationToken);
            commitIntentado=true;await tx.CommitAsync(CancellationToken.None);return Info(adjunto,true);
        }
        catch(Exception ex)
        {
            if(!commitIntentado){try{await tx.RollbackAsync(CancellationToken.None);if(creado)File.Delete(ruta);}catch(Exception fallo){logger.LogError(fallo,"No se pudo completar la compensación de subida.");}}
            else logger.LogError(ex,"Resultado del commit incierto; se conserva el fichero para revisión.");
            context.ChangeTracker.Clear();if(ex is IOException or UnauthorizedAccessException)throw new OperacionIncidenciaException("No se pudo guardar el archivo en el almacenamiento.");throw;
        }
    }
    public async Task<List<AdjuntoInfo>> ObtenerPorIncidenciaAsync(int incidenciaId,string usuarioId)
    {
        await using var tx=await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);await ExigirAcceso(incidenciaId,usuarioId);var gestor=await incidencias.PuedeGestionarAsync(usuarioId);
        var archivos=await context.Adjuntos.AsNoTracking().Where(a=>a.IncidenciaId==incidenciaId).OrderByDescending(a=>a.FechaSubida).ThenByDescending(a=>a.Id).ToListAsync();await tx.CommitAsync();return archivos.Select(a=>Info(a,gestor||a.UsuarioId==usuarioId)).ToList();
    }
    public async Task<ArchivoDescarga?> DescargarAsync(int incidenciaId,int adjuntoId,string usuarioId)
    {
        await using var tx=await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);await ExigirAcceso(incidenciaId,usuarioId);
        var adjunto=await context.Adjuntos.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==adjuntoId&&a.IncidenciaId==incidenciaId);if(adjunto==null)return null;
        FileStream? archivo=null;
        try
        {
            var(nombre,_,mime)=ValidacionAdjuntos.Nombre(adjunto.NombreArchivo);almacen.Preparar();var ruta=almacen.Ruta(adjunto.RutaAlmacenamiento);await VerificarRutaUnicaAsync(adjunto.Id,ruta);
            if(!AlmacenamientoAdjuntos.ExisteArchivoSeguro(ruta))return null;
            archivo=new FileStream(ruta,FileMode.Open,FileAccess.Read,FileShare.Read);if(archivo.Length!=adjunto.Tamano)throw new OperacionIncidenciaException("El archivo almacenado no coincide con sus metadatos.");
            AuditoriaEventos.Registrar(context,usuarioId,"AdjuntoDescargado","Adjunto",adjunto.Id,Ahora);await context.SaveChangesAsync();await tx.CommitAsync();
            var resultado=new ArchivoDescarga(archivo,nombre,mime);archivo=null;return resultado;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){throw new OperacionIncidenciaException("El archivo no está disponible en el almacenamiento.");}
        finally{if(archivo!=null)await archivo.DisposeAsync();}
    }
    public async Task<ResultadoEliminacion> EliminarAsync(int incidenciaId,int adjuntoId,string usuarioId)
    {
        await using var tx=await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);await ExigirAcceso(incidenciaId,usuarioId);
        var adjunto=await context.Adjuntos.SingleOrDefaultAsync(a=>a.Id==adjuntoId&&a.IncidenciaId==incidenciaId)??throw new OperacionIncidenciaException("El adjunto no existe en esta incidencia.");
        await context.Entry(adjunto).ReloadAsync();if(adjunto.UsuarioId!=usuarioId&&!await incidencias.PuedeGestionarAsync(usuarioId))throw new UnauthorizedAccessException();
        string ruta,cuarentena;try{almacen.Preparar();ruta=almacen.Ruta(adjunto.RutaAlmacenamiento);cuarentena=ruta+AlmacenamientoAdjuntos.SufijoEliminacion;}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){throw new OperacionIncidenciaException("Almacenamiento no disponible.");}
        bool movido=false,commitIntentado=false,ausente=false;
        try
        {
            await VerificarRutaUnicaAsync(adjunto.Id,ruta);if(AlmacenamientoAdjuntos.ExisteArchivoSeguro(cuarentena))throw new OperacionIncidenciaException("Existe una limpieza pendiente; contacta con administración.");
            ausente=!AlmacenamientoAdjuntos.ExisteArchivoSeguro(ruta);if(!ausente){File.Move(ruta,cuarentena);movido=true;}
            context.Adjuntos.Remove(adjunto);AuditoriaEventos.Registrar(context,usuarioId,"AdjuntoEliminado","Adjunto",adjunto.Id,Ahora,ausente?"ArchivoAusente":"OK|"+Path.GetFileName(ruta));
            await context.SaveChangesAsync();commitIntentado=true;await tx.CommitAsync();
        }
        catch(Exception ex)
        {
            if(!commitIntentado){try{await tx.RollbackAsync();if(movido)File.Move(cuarentena,ruta);}catch(Exception fallo){logger.LogError(fallo,"Eliminación pendiente de reconciliación.");}}
            else logger.LogError(ex,"Resultado del commit de eliminación incierto; se conserva la cuarentena.");
            context.ChangeTracker.Clear();if(ex is IOException or UnauthorizedAccessException)throw new OperacionIncidenciaException("No se pudo eliminar el archivo. No se ha confirmado la eliminación.");throw;
        }
        bool pendiente=false;if(movido){try{File.Delete(cuarentena);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){pendiente=true;logger.LogWarning(ex,"Limpieza física de adjunto pendiente.");}}
        return new ResultadoEliminacion(ausente,pendiente);
    }
    // Restablece metadatos existentes y solo borra sin metadatos si la auditoría prueba el commit de esa clave.
    public async Task ReconciliarEliminacionesAsync()
    {
        almacen.Preparar();await using var tx=await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        foreach(var pendiente in Directory.EnumerateFiles(almacen.Directorio,"*"+AlmacenamientoAdjuntos.SufijoEliminacion))
        {
            try
            {
                var nombre=Path.GetFileName(pendiente);if(!nombre.EndsWith(AlmacenamientoAdjuntos.SufijoEliminacion,StringComparison.Ordinal))continue;
                var clave=nombre[..^AlmacenamientoAdjuntos.SufijoEliminacion.Length];var ruta=almacen.Ruta(clave);if(!AlmacenamientoAdjuntos.ExisteArchivoSeguro(pendiente))continue;
                var referencias=context.Adjuntos.AsNoTracking();var existe=OperatingSystem.IsWindows()?await referencias.AnyAsync(a=>a.RutaAlmacenamiento.ToLower()==clave.ToLower()||a.RutaAlmacenamiento.ToLower()==ruta.ToLower()):await referencias.AnyAsync(a=>a.RutaAlmacenamiento==clave||a.RutaAlmacenamiento==ruta);
                if(existe){if(!AlmacenamientoAdjuntos.ExisteArchivoSeguro(ruta))File.Move(pendiente,ruta);else logger.LogWarning("Conflicto de cuarentena; se conserva para revisión.");}
                else if(await context.RegistrosAuditoria.AsNoTracking().AnyAsync(r=>r.Accion=="AdjuntoEliminado"&&r.ElementoAfectado=="Adjunto"&&r.Detalles=="OK|"+clave))File.Delete(pendiente);
                else logger.LogWarning("Cuarentena sin evidencia de borrado confirmado; se conserva para revisión.");
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){logger.LogWarning(ex,"No se pudo reconciliar un adjunto en cuarentena.");}
        }
        await tx.CommitAsync();
    }
}
