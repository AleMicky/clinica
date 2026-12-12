using System.Security.Claims;
using Clinica.Api.Shared.Jwt;
using Microsoft.AspNetCore.Authorization;

using Clinica.Api.Shared.Extensions;

namespace Clinica.Api.Modules.Seguridad.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/auth")
            .WithTags("Auth");

        group.MapPost("/login", Login)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingExtensions.LoginPolicy);

        group.MapGet("/me", Me)
            .RequireAuthorization();

        group.MapPost("/change-password", ChangePassword)
            .RequireAuthorization();

        group.MapPost("/logout", Logout)
            .RequireAuthorization();

        group.MapPost("/refresh", Refresh)
            .RequireAuthorization();

        return app;
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        HttpContext context,
        IAuthService service)
    {
        var response = await service.LoginAsync(request);

        AuthCookie.Append(context, response.AccessToken, response.ExpiresAt);

        return Results.Ok(response);
    }

    private static async Task<IResult> Me(
        ClaimsPrincipal user,
        IAuthService service)
    {
        return Results.Ok(
            await service.MeAsync(user));
    }

    private static async Task<IResult> ChangePassword(
        ClaimsPrincipal user,
        ChangePasswordRequest request,
        IAuthService service)
    {
        await service.ChangePasswordAsync(
            user,
            request);

        return Results.NoContent();
    }

    private static async Task<IResult> Logout(
        HttpContext context,
        IAuthService service)
    {
        AuthCookie.Delete(context);

        return Results.Ok(
            await service.LogoutAsync());
    }

    private static async Task<IResult> Refresh(
        ClaimsPrincipal user,
        RefreshTokenRequest request,
        HttpContext context,
        IAuthService service)
    {
        var response = await service.RefreshAsync(user, request);

        AuthCookie.Append(context, response.AccessToken, response.ExpiresAt);

        return Results.Ok(response);
    }
}