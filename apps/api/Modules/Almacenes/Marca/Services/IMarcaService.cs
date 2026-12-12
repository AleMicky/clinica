using Clinica.Api.Modules.Almacenes.Marca.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Almacenes.Marca.Services;

public interface IMarcaService : ICrudService<CreateMarcaRequest, UpdateMarcaRequest, MarcaResponse>
{
    Task<int> EliminarMultiplesAsync(
        IEnumerable<int> ids,
        CancellationToken cancellationToken = default);
}
