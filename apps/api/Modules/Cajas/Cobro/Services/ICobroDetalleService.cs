using Clinica.Api.Modules.Cajas.Cobro.Dtos;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

public interface ICobroDetalleService
{
    Task ValidarAsync(
        IReadOnlyCollection<CobroDetalleRequest> detalles,
        CancellationToken cancellationToken = default);

    Task ValidarMetodosPagoAsync(
        IReadOnlyCollection<CobroDetalleRequest> detalles,
        CancellationToken cancellationToken = default);

    Task ValidarMonedasAsync(
        IReadOnlyCollection<CobroDetalleRequest> detalles,
        CancellationToken cancellationToken = default);

    Task ValidarCuentasBancariasAsync(
        IReadOnlyCollection<CobroDetalleRequest> detalles,
        CancellationToken cancellationToken = default);
}
