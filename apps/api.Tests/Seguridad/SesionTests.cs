using Clinica.Api.Modules.Seguridad.Auth;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Extensions;
using Clinica.Api.Shared.Jwt;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Clinica.Api.Tests.Seguridad;

public sealed class SesionTests : IDisposable
{
    private const string Clave = "Correcta1";

    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<Usuario> CrearUsuarioAsync(string nombre = "cajero1", bool bloqueoHabilitado = true)
    {
        var persona = new Persona
        {
            Nombres = "Ana",
            ApellidoPaterno = "Pérez",
            TipoDocumento = "CI",
            NumeroDocumento = "1234567"
        };
        _app.Db.Add(persona);
        await _app.Db.SaveChangesAsync();

        var usuario = new Usuario
        {
            UserName = nombre,
            Email = $"{nombre}@clinica.test",
            PersonaId = persona.Id,
            Activo = true,
            LockoutEnabled = bloqueoHabilitado
        };

        var resultado = await _app.Get<UserManager<Usuario>>().CreateAsync(usuario, Clave);
        Assert.True(resultado.Succeeded, string.Join(", ", resultado.Errors.Select(e => e.Description)));

        // CreateAsync respeta AllowedForNewUsers; se fuerza el valor de partida del escenario.
        usuario.LockoutEnabled = bloqueoHabilitado;
        await _app.Get<UserManager<Usuario>>().UpdateAsync(usuario);

        return usuario;
    }

    private IAuthService Auth() => new AuthService(
        _app.Get<UserManager<Usuario>>(),
        _app.Get<SignInManager<Usuario>>(),
        new FakeJwtService(),
        Options.Create(new JwtOptions { ExpirationInMinutes = 60 }));

    private static Task<LoginResponse> Login(IAuthService auth, string clave) =>
        auth.LoginAsync(new LoginRequest("cajero1", clave));

    [Fact]
    public async Task Un_login_correcto_devuelve_token_con_la_expiracion_configurada()
    {
        await CrearUsuarioAsync();

        var antes = DateTime.UtcNow;
        var respuesta = await Login(Auth(), Clave);

        Assert.Equal("token-de-prueba", respuesta.AccessToken);
        Assert.InRange(respuesta.ExpiresAt, antes.AddMinutes(59), antes.AddMinutes(61));
    }

    [Fact]
    public async Task Tras_cinco_intentos_fallidos_la_cuenta_se_bloquea_incluso_con_la_clave_correcta()
    {
        await CrearUsuarioAsync();
        var auth = Auth();

        for (var i = 0; i < 4; i++)
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => Login(auth, "incorrecta"));
            Assert.Contains("incorrectos", error.Message);
        }

        // El quinto fallo dispara el bloqueo
        var quinto = await Assert.ThrowsAsync<BusinessException>(() => Login(auth, "incorrecta"));
        Assert.Contains("bloqueó", quinto.Message);

        var bloqueado = await Assert.ThrowsAsync<BusinessException>(() => Login(auth, Clave));
        Assert.Contains("bloqueó", bloqueado.Message);
    }

    [Fact]
    public async Task Un_login_correcto_reinicia_el_contador_de_fallos()
    {
        await CrearUsuarioAsync();
        var auth = Auth();

        for (var i = 0; i < 4; i++)
            await Assert.ThrowsAsync<BusinessException>(() => Login(auth, "incorrecta"));

        await Login(auth, Clave);

        for (var i = 0; i < 4; i++)
            await Assert.ThrowsAsync<BusinessException>(() => Login(auth, "incorrecta"));

        // 4 + login correcto + 4: nunca llegó a 5 seguidos, así que la clave correcta sigue valiendo
        Assert.NotNull(await Login(auth, Clave));
    }

    [Fact]
    public async Task Los_usuarios_con_el_bloqueo_desactivado_lo_recuperan_al_iniciar_sesion()
    {
        await CrearUsuarioAsync(bloqueoHabilitado: false);
        var auth = Auth();

        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<BusinessException>(() => Login(auth, "incorrecta"));

        var bloqueado = await Assert.ThrowsAsync<BusinessException>(() => Login(auth, Clave));
        Assert.Contains("bloqueó", bloqueado.Message);
    }

    [Fact]
    public void Un_usuario_inexistente_recibe_el_mismo_mensaje_que_una_clave_incorrecta()
    {
        var error = Assert.ThrowsAsync<BusinessException>(() =>
            Auth().LoginAsync(new LoginRequest("nadie", Clave))).Result;

        Assert.Equal("Usuario o contraseña incorrectos.", error.Message);
    }

    private sealed class FakeJwtService : IJwtService
    {
        public Task<string> GenerateTokenAsync(Usuario usuario) => Task.FromResult("token-de-prueba");
    }
}

public sealed class CookieDeSesionTests
{
    private static HttpRequest Peticion(string metodo, string? cookie, string? authorization = null, bool conCabeceraCliente = false)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = metodo;

        if (cookie is not null)
            context.Request.Headers.Cookie = $"{AuthCookie.Name}={cookie}";

        if (authorization is not null)
            context.Request.Headers.Authorization = authorization;

        if (conCabeceraCliente)
            context.Request.Headers[AuthCookie.ClientHeader] = "web";

        return context.Request;
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public void Las_lecturas_aceptan_la_cookie_sin_cabecera_de_cliente(string metodo)
    {
        Assert.Equal("jwt", AuthCookie.TryRead(Peticion(metodo, "jwt")));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public void Las_escrituras_exigen_la_cabecera_de_cliente_contra_CSRF(string metodo)
    {
        Assert.Null(AuthCookie.TryRead(Peticion(metodo, "jwt")));
        Assert.Equal("jwt", AuthCookie.TryRead(Peticion(metodo, "jwt", conCabeceraCliente: true)));
    }

    [Fact]
    public void Sin_cookie_o_con_Authorization_no_se_usa_la_cookie()
    {
        Assert.Null(AuthCookie.TryRead(Peticion("GET", null)));
        Assert.Null(AuthCookie.TryRead(Peticion("GET", "jwt", authorization: "Bearer otro")));
    }

    [Fact]
    public void La_cookie_es_HttpOnly_y_Secure_solo_con_HTTPS()
    {
        var http = new DefaultHttpContext();
        AuthCookie.Append(http, "jwt", DateTimeOffset.UtcNow.AddHours(1));
        var cookieHttp = http.Response.Headers.SetCookie.ToString();

        Assert.Contains("httponly", cookieHttp, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookieHttp, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secure", cookieHttp.Replace("samesite", ""), StringComparison.OrdinalIgnoreCase);

        var https = new DefaultHttpContext();
        https.Request.Scheme = "https";
        AuthCookie.Append(https, "jwt", DateTimeOffset.UtcNow.AddHours(1));

        Assert.Contains("secure", https.Response.Headers.SetCookie.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("")]
    public void Cors_rechaza_comodines_y_listas_vacias_porque_la_sesion_va_en_cookie(string origen)
    {
        Assert.Throws<InvalidOperationException>(() =>
            CorsExtensions.ValidateOrigins(origen.Length == 0 ? [] : [origen]));
    }

    [Fact]
    public void Cors_acepta_origenes_explicitos()
    {
        CorsExtensions.ValidateOrigins(["http://localhost:3000"]);
    }
}
