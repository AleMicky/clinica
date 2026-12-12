using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Dtos;
using Clinica.Api.Shared.Crud;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Services;

public interface IAsignacionEmpleadoService : ICrudService<CreateAsignacionEmpleadoRequest, UpdateAsignacionEmpleadoRequest, AsignacionEmpleadoResponse>
{
    Task<PagedResult<AsignacionEmpleadoResponse>> ListarAsync(
        int? empleadoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);
}
