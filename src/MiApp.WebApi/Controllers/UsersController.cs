using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiApp.Application.Features.Usuarios.Commands.CambiarRol;

namespace MiApp.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]        // -> /api/users
[Authorize(Roles = "Admin")]       // solo Admin
public class UsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Cambiar el rol de un usuario (Admin).
    /// Valores posibles: Admin o Customer.
    /// </summary>
    [HttpPut("{id:guid}/role")]
    public async Task<IActionResult> ChangeRole(Guid id, [FromBody] CambiarRolRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new CambiarRolCommand(id, request.Rol), ct));
}

/// <summary>Datos para cambiar el rol.</summary>
public record CambiarRolRequest(string Rol);
