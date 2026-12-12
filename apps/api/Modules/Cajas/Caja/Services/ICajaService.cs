using Clinica.Api.Modules.Cajas.Caja.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Cajas.Caja.Services;

public interface ICajaService : ICrudService<CreateCajaRequest, UpdateCajaRequest, CajaResponse>
{
    Task DesactivarAsync( int id, CancellationToken cancellationToken = default);
}
