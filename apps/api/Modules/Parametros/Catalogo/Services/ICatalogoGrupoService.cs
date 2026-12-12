using Clinica.Api.Modules.Parametros.Catalogo.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Parametros.Catalogo.Services;

public interface ICatalogoGrupoService : ICrudService<CreateCatalogoGrupoRequest, UpdateCatalogoGrupoRequest, CatalogoGrupoResponse>;
