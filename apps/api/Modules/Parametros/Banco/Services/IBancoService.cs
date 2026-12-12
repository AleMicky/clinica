using Clinica.Api.Modules.Parametros.Banco.Dtos;
using Clinica.Api.Shared.Crud;

namespace Clinica.Api.Modules.Parametros.Banco.Services;

public interface IBancoService : ICrudService<CreateBancoRequest, UpdateBancoRequest, BancoResponse>;
