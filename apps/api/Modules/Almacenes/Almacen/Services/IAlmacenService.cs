using Clinica.Api.Modules.Almacenes.Almacen.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Almacenes.Almacen.Services;

public interface IAlmacenService : ICrudService<CreateAlmacenRequest, UpdateAlmacenRequest, AlmacenResponse>;
