using Clinica.Api.Modules.Parametros.Moneda.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Parametros.Moneda.Services;

public interface ITipoCambioService : ICrudService<CreateTipoCambioRequest, UpdateTipoCambioRequest, TipoCambioResponse>;
