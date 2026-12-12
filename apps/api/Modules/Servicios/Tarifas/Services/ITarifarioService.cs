using Clinica.Api.Modules.Servicios.Tarifas.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Servicios.Tarifas.Services;

public interface ITarifarioService : ICrudService<CreateTarifarioRequest, UpdateTarifarioRequest, TarifarioResponse>;
