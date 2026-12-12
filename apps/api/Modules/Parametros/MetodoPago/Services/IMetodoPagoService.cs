using Clinica.Api.Modules.Parametros.MetodoPago.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Parametros.MetodoPago.Services;

public interface IMetodoPagoService : ICrudService<CreateMetodoPagoRequest, UpdateMetodoPagoRequest, MetodoPagoResponse>;
