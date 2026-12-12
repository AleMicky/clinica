using Clinica.Api.Modules.RecursosHumanos.Especialidad.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.RecursosHumanos.Especialidad.Services;

public interface IEspecialidadService : ICrudService<CreateEspecialidadRequest, UpdateEspecialidadRequest, EspecialidadResponse>
{
    Task<byte[]> ExportarExcelAsync(
        string? search,
        CancellationToken cancellationToken = default);
}
