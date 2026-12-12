using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Farmacia.Dispensacion.Services;

public interface IDispensacionService
{
    Task<DispensacionResponse> CrearAsync(
        CreateDispensacionRequest request,
        CancellationToken cancellationToken = default);

    Task<DispensacionResponse> ActualizarAsync(
        int id,
        CreateDispensacionRequest request,
        CancellationToken cancellationToken = default);

    Task<DispensacionResponse> RegistrarCobroAsync(
        int id,
        RegistrarCobroDispensacionRequest request,
        CancellationToken cancellationToken = default);

    Task<DispensacionResponse> EntregarMedicamentosAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<DispensacionResponse> AnularAsync(
        int id,
        AnularDispensacionRequest request,
        CancellationToken cancellationToken = default);
}
