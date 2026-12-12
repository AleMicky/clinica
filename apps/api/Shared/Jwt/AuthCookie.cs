namespace Clinica.Api.Shared.Jwt;

/// <summary>
/// Cookie HttpOnly que transporta el JWT para el navegador, de modo que ningún script (XSS)
/// pueda leer el token. Los clientes que no son un navegador siguen usando <c>Authorization: Bearer</c>.
/// </summary>
public static class AuthCookie
{
    public const string Name = "clinica_auth";

    /// <summary>
    /// Cabecera que el frontend envía en las peticiones que modifican datos. Al no ser una cabecera
    /// "simple", obliga a una petición CORS previa (preflight) y evita que otro sitio fuerce la
    /// petición con la cookie de la víctima (CSRF).
    /// </summary>
    public const string ClientHeader = "X-Clinica-Client";

    public static void Append(HttpContext context, string token, DateTimeOffset expiresAt)
    {
        context.Response.Cookies.Append(Name, token, Options(context, expiresAt));
    }

    public static void Delete(HttpContext context)
    {
        context.Response.Cookies.Delete(Name, Options(context, null));
    }

    /// <summary>
    /// Devuelve el JWT de la cookie solo si la petición no trae <c>Authorization</c> y, cuando modifica
    /// datos, incluye la cabecera <see cref="ClientHeader"/>.
    /// </summary>
    public static string? TryRead(HttpRequest request)
    {
        if (request.Headers.ContainsKey("Authorization"))
            return null;

        if (!request.Cookies.TryGetValue(Name, out var token) || string.IsNullOrWhiteSpace(token))
            return null;

        var esSegura = HttpMethods.IsGet(request.Method)
                       || HttpMethods.IsHead(request.Method)
                       || HttpMethods.IsOptions(request.Method);

        if (!esSegura && !request.Headers.ContainsKey(ClientHeader))
            return null;

        return token;
    }

    private static CookieOptions Options(HttpContext context, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        // Secure solo viaja por HTTPS; sobre HTTP el navegador descartaría la cookie.
        Secure = context.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        Expires = expiresAt
    };
}
