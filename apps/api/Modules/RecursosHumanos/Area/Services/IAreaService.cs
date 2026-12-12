using Clinica.Api.Modules.RecursosHumanos.Area.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.RecursosHumanos.Area.Services;

public interface IAreaService : ICrudService<CreateAreaRequest, UpdateAreaRequest, AreaResponse>
{
    Task<AreaArbolResponse> ObtenerArbolAsync(
        CancellationToken cancellationToken);

    Task<List<AreaArbolResponse>> ObtenerSubareasAsync(
        int id,
        CancellationToken cancellationToken);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        CancellationToken cancellationToken = default);
}
