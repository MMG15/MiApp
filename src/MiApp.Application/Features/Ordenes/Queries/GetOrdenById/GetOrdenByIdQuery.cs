using MediatR;
using MiApp.Application.Features.Ordenes.Common;

namespace MiApp.Application.Features.Ordenes.Queries.GetOrdenById;

/// <summary>Obtiene una orden por id.</summary>
public record GetOrdenByIdQuery(Guid OrderId, Guid UserId, bool EsAdmin) : IRequest<OrdenDto>;
