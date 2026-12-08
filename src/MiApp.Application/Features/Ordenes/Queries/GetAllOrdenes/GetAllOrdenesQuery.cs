using MediatR;
using MiApp.Application.Features.Ordenes.Common;

namespace MiApp.Application.Features.Ordenes.Queries.GetAllOrdenes;

/// <summary>Lista todas las órdenes.</summary>
public record GetAllOrdenesQuery() : IRequest<IReadOnlyList<OrdenDto>>;
