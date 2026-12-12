namespace Clinica.Api.Modules.Recepcion.Admision.Services;

public interface IAdmisionPdfService
{
    Task<byte[]> GenerarAsync(
        int admisionId,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName)> GenerarConNombreAsync(
        int admisionId,
        CancellationToken cancellationToken = default);
}
