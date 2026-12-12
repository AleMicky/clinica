using System.Security.Claims;

namespace Clinica.Api.Modules.Seguridad.Auth;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request);

    Task<MeResponse> MeAsync(ClaimsPrincipal principal);

    Task ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request);

    Task<LogoutResponse> LogoutAsync();

    Task<RefreshTokenResponse> RefreshAsync(
        ClaimsPrincipal principal,
        RefreshTokenRequest request);
}
