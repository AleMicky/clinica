using Clinica.Api.Modules.Parametros.UnidadesMedida.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Parametros.UnidadesMedida.Services;

public interface IUnidadesMedidaService : ICrudService<CreateUnidadesMedidaRequest, UpdateUnidadesMedidaRequest, UnidadesMedidaResponse>;
