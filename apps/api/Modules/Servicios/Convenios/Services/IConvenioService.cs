using Clinica.Api.Modules.Servicios.Convenios.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Servicios.Convenios.Services;

public interface IConvenioService : ICrudService<CreateConvenioRequest, UpdateConvenioRequest, ConvenioResponse>;
