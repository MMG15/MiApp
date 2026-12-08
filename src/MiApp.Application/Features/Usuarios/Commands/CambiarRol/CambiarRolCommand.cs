using MediatR;

namespace MiApp.Application.Features.Usuarios.Commands.CambiarRol;

/// <summary>Cambia el rol de un usuario.</summary>
public record CambiarRolCommand(Guid UserId, string Rol) : IRequest<CambiarRolResponse>;

public record CambiarRolResponse(Guid Id, string Email, string Rol);
