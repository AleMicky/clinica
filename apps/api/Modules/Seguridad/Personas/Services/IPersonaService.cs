using Clinica.Api.Modules.Seguridad.Personas.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Seguridad.Personas.Services;

public interface IPersonaService
{
    Task<PagedResult<PersonaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<PersonaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PersonaResponse> CrearAsync(
        CreatePersonaRequest request,
        CancellationToken cancellationToken = default);

    Task<PersonaResponse> ActualizarAsync(
        int id,
        UpdatePersonaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task InactivarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task ActivarAsync(
        int id,
        CancellationToken cancellationToken = default);
}
