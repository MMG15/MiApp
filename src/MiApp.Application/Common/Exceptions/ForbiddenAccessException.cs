namespace MiApp.Application.Common.Exceptions;

/// <summary>
/// El usuario no tiene permiso sobre el recurso.
/// Se responde con 403.
/// </summary>
public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message) { }
}
