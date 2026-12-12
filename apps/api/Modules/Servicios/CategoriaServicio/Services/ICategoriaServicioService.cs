using Clinica.Api.Modules.Servicios.CategoriaServicio.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Servicios.CategoriaServicio.Services;

public interface ICategoriaServicioService : ICrudService<CreateCategoriaServicioRequest, UpdateCategoriaServicioRequest, CategoriaServicioResponse>;
