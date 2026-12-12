using Clinica.Api.Modules.RecursosHumanos.Cargo.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.RecursosHumanos.Cargo.Services;

public interface ICargoService : ICrudService<CreateCargoRequest, UpdateCargoRequest, CargoResponse>
{
    Task<byte[]> ExportarExcelAsync(
        string? search,
        CancellationToken cancellationToken = default);
}
