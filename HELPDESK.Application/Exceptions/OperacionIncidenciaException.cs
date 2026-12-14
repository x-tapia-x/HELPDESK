namespace HELPDESK.Application.Exceptions;

/// <summary>Rechazo esperado por una regla de negocio, con mensaje apto para la interfaz.</summary>
public sealed class OperacionIncidenciaException(string mensaje) : InvalidOperationException(mensaje) { }
