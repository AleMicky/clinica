using Clinica.Api.Modules.RecursosHumanos.TipoArea.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.RecursosHumanos.TipoArea.Services;

public interface ITipoAreaService : ICrudService<CreateTipoAreaRequest, UpdateTipoAreaRequest, TipoAreaResponse>;
