using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>
/// Sustituye al CorrelativoService real, que usa SQL relacional (no soportado por la base en memoria).
/// Genera números consecutivos por código y gestión.
/// </summary>
public sealed class FakeCorrelativoService : ICorrelativoService
{
    private readonly Dictionary<(string Codigo, int Gestion), int> _ultimos = new();

    public Task<CorrelativoResponse> GenerarAsync(
        GenerarCorrelativoRequest request,
        CancellationToken cancellationToken = default)
    {
        var gestion = request.Gestion ?? DateTime.Now.Year;
        var key = (request.Codigo, gestion);
        var numero = _ultimos.GetValueOrDefault(key, 0) + 1;
        _ultimos[key] = numero;

        var longitud = request.Longitud is > 0 ? request.Longitud.Value : 6;

        return Task.FromResult(new CorrelativoResponse
        {
            Codigo = request.Codigo,
            Gestion = gestion,
            UltimoNumero = numero,
            Prefijo = request.Prefijo,
            Longitud = longitud,
            NumeroFormateado = $"{request.Prefijo}-{numero.ToString().PadLeft(longitud, '0')}"
        });
    }

    public Task<List<CorrelativoResponse>> ListarAsync(string? codigo, int? gestion, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CorrelativoResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CorrelativoResponse> CrearAsync(CreateCorrelativoRequest request, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CorrelativoResponse> ActualizarAsync(int id, UpdateCorrelativoRequest request, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
