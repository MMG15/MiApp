namespace MiApp.Application.Common.Exceptions;

/// <summary>
/// Un servicio externo no está disponible.
/// Se responde con 503.
/// </summary>
public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException) { }
}
