using System.Reflection;
using System.Security.Claims;
using Clinica.Api.Data.Seed;
using Clinica.Api.Modules;
using Clinica.Api.Modules.Seguridad.OpcionMenu.Entity;
using Clinica.Api.Modules.Seguridad.Roles.Entity;
using Clinica.Api.Shared.Authorization;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Extensions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Clinica.Api.Tests.Seguridad;

public sealed class AutorizacionMenuTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static ClaimsPrincipal Usuario(int id, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id.ToString()) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private async Task<bool> EvaluarAsync(ClaimsPrincipal user, params string[] codigos)
    {
        var requisito = new MenuAccessRequirement(codigos);
        var contexto = new AuthorizationHandlerContext([requisito], user, null);
        var handler = new MenuAccessHandler(_app.Db);

        await handler.HandleAsync(contexto);

        return contexto.HasSucceeded;
    }

    /// <summary>Crea un rol con la opción de menú dada y lo asigna al usuario.</summary>
    private async Task AsignarAsync(int userId, string rol, string codigoOpcion, bool asignacionActiva = true)
    {
        var db = _app.Db;

        var role = new Rol { Name = rol, NormalizedName = rol.ToUpper() };
        db.Roles.Add(role);

        var opcion = await db.OpcionesMenu.FirstOrDefaultAsync(o => o.Codigo == codigoOpcion)
                     ?? db.OpcionesMenu.Add(new OpcionMenu { Codigo = codigoOpcion, Nombre = codigoOpcion }).Entity;

        await db.SaveChangesAsync();

        db.UserRoles.Add(new IdentityUserRole<int> { UserId = userId, RoleId = role.Id });
        db.RolesOpcionesMenu.Add(new RolOpcionMenu
        {
            RolId = role.Id,
            OpcionMenuId = opcion.Id,
            Activo = asignacionActiva
        });

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task El_administrador_accede_sin_tener_opciones_asignadas()
    {
        Assert.True(await EvaluarAsync(Usuario(1, RolNombres.Administrador), MenuCodes.Cobros));
    }

    [Fact]
    public async Task Un_rol_con_la_opcion_asignada_accede()
    {
        await AsignarAsync(10, "CAJERO", MenuCodes.Cobros);

        Assert.True(await EvaluarAsync(Usuario(10, "CAJERO"), MenuCodes.Cobros));
    }

    [Fact]
    public async Task Basta_una_de_las_opciones_exigidas()
    {
        await AsignarAsync(11, "CAJERO", MenuCodes.MiTurnoCaja);

        Assert.True(await EvaluarAsync(Usuario(11, "CAJERO"), MenuCodes.Cobros, MenuCodes.MiTurnoCaja));
    }

    [Fact]
    public async Task Un_rol_sin_la_opcion_es_rechazado()
    {
        await AsignarAsync(12, "FARMACEUTICO", MenuCodes.FarmaciaDispensaciones);

        Assert.False(await EvaluarAsync(Usuario(12, "FARMACEUTICO"), MenuCodes.Cobros));
    }

    [Fact]
    public async Task Una_asignacion_inactiva_no_concede_acceso()
    {
        await AsignarAsync(13, "CAJERO", MenuCodes.Cobros, asignacionActiva: false);

        Assert.False(await EvaluarAsync(Usuario(13, "CAJERO"), MenuCodes.Cobros));
    }

    [Fact]
    public async Task Una_opcion_de_menu_inactiva_no_concede_acceso()
    {
        await AsignarAsync(14, "CAJERO", MenuCodes.Cobros);
        var opcion = await _app.Db.OpcionesMenu.SingleAsync(o => o.Codigo == MenuCodes.Cobros);
        opcion.Activo = false;
        await _app.Db.SaveChangesAsync();

        Assert.False(await EvaluarAsync(Usuario(14, "CAJERO"), MenuCodes.Cobros));
    }

    [Fact]
    public async Task Un_usuario_sin_roles_o_sin_identificador_es_rechazado()
    {
        Assert.False(await EvaluarAsync(Usuario(99), MenuCodes.Cobros));
        Assert.False(await EvaluarAsync(new ClaimsPrincipal(new ClaimsIdentity([], "test")), MenuCodes.Cobros));
    }

    [Fact]
    public async Task El_proveedor_de_politicas_construye_las_politicas_de_menu_bajo_demanda()
    {
        var proveedor = new MenuAccessPolicyProvider(Options.Create(new AuthorizationOptions()));
        var nombre = MenuAccessPolicies.NameFor([MenuCodes.Ventas, MenuCodes.Cobros]);

        var politica = await proveedor.GetPolicyAsync(nombre);

        Assert.NotNull(politica);
        var requisito = Assert.Single(politica.Requirements.OfType<MenuAccessRequirement>());
        Assert.Equal([MenuCodes.Cobros, MenuCodes.Ventas], requisito.Codigos.Order());
    }

    [Fact]
    public async Task Todos_los_codigos_de_MenuCodes_existen_en_el_menu_sembrado()
    {
        await OpcionMenuSeed.SeedAsync(_app.Services);

        var existentes = (await _app.Db.OpcionesMenu.Select(o => o.Codigo).ToListAsync()).ToHashSet();

        var usados = typeof(MenuCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .SelectMany(f => f.GetValue(null) switch
            {
                string codigo => [codigo],
                string[] codigos => codigos,
                _ => Array.Empty<string>()
            })
            .Distinct();

        var faltantes = usados.Where(c => !existentes.Contains(c)).ToList();
        Assert.True(faltantes.Count == 0, "Códigos inexistentes en el menú: " + string.Join(", ", faltantes));
    }

    [Fact]
    public async Task Los_roles_de_caja_central_tesoreria_enfermeria_y_emergencias_se_siembran_con_su_menu()
    {
        foreach (var nombre in RolNombres.Sembrados)
            _app.Db.Roles.Add(new Rol { Name = nombre, NormalizedName = nombre.ToUpper(), Descripcion = nombre });
        await _app.Db.SaveChangesAsync();
        await OpcionMenuSeed.SeedAsync(_app.Services);
        await RolOpcionMenuSeed.SeedAsync(_app.Services);

        async Task<HashSet<string>> MenuDe(string rol) =>
            (await _app.Db.Set<RolOpcionMenu>()
                .Where(x => x.Rol.Name == rol)
                .Select(x => x.OpcionMenu.Codigo)
                .ToListAsync()).ToHashSet();

        var tesoreria = await MenuDe(RolNombres.Tesoreria);
        Assert.Contains(MenuCodes.Liquidaciones, tesoreria);
        Assert.DoesNotContain(MenuCodes.Cobros, tesoreria);

        Assert.Contains(MenuCodes.Cobros, await MenuDe(RolNombres.CajaCentral));

        var quirofano = await MenuDe(RolNombres.EnfermeriaQuirofano);
        Assert.Contains(MenuCodes.QuirofanoCirugias, quirofano);
        Assert.Contains(MenuCodes.ConsumosInternos, quirofano);

        var internacion = await MenuDe(RolNombres.EnfermeriaInternacion);
        Assert.Contains(MenuCodes.Internacion, internacion);
        Assert.Contains(MenuCodes.Camas, internacion);
        Assert.Contains(MenuCodes.Emergencias, await MenuDe(RolNombres.Emergencias));
    }

    /// <summary>
    /// Barrera de regresión: ningún endpoint nuevo puede quedar solo con "autenticado" si escribe datos,
    /// ni accesible de forma anónima salvo el login.
    /// </summary>
    [Fact]
    public void Todo_endpoint_de_escritura_exige_opcion_de_menu_o_administrador()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRouting();
        builder.Services.AddAuthorization();
        builder.Services.AddShared();
        builder.Services.AddModules();
        var app = builder.Build();
        app.MapModules();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();

        Assert.NotEmpty(endpoints);

        // Datos propios del usuario: basta con estar autenticado.
        string[] propios = ["/api/v1/auth/", "/api/v1/notificaciones", "/api/v1/menu"];

        var anonimos = endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText)
            .ToList();
        Assert.Equal(["/api/v1/auth/login"], anonimos);

        var login = endpoints.Single(e => e.RoutePattern.RawText == "/api/v1/auth/login");
        Assert.NotNull(login.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>());

        var sinProteger = new List<string>();

        foreach (var e in endpoints)
        {
            var ruta = e.RoutePattern.RawText ?? "";
            var metodos = e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
            var esLectura = metodos.All(m => HttpMethods.IsGet(m) || HttpMethods.IsHead(m));
            var politicas = e.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToList();

            if (anonimos.Contains(ruta) || propios.Any(ruta.StartsWith))
                continue;

            Assert.NotEmpty(e.Metadata.GetOrderedMetadata<IAuthorizeData>());

            var gobernado = politicas.Any(p =>
                p == Policies.Administrador || (p?.StartsWith(MenuAccessPolicies.Prefix) ?? false));

            if (!esLectura && !gobernado)
                sinProteger.Add($"{string.Join(",", metodos)} {ruta}");
        }

        Assert.Empty(sinProteger);
    }

    /// <summary>Devolver dinero mueve la caja: un rol solo de reportes puede ver las devoluciones, no crearlas ni anularlas.</summary>
    [Fact]
    public void Las_devoluciones_de_cobro_solo_se_escriben_con_la_opcion_de_cobros()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRouting();
        builder.Services.AddAuthorization();
        builder.Services.AddShared();
        builder.Services.AddModules();
        var app = builder.Build();
        app.MapModules();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => (e.RoutePattern.RawText ?? "").StartsWith("/api/v1/devoluciones-cobro"))
            .ToList();

        string? PoliticaDe(RouteEndpoint e) =>
            e.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).LastOrDefault();

        var escrituraEsperada = MenuAccessPolicies.NameFor([MenuCodes.Cobros]);
        var lecturaEsperada = MenuAccessPolicies.NameFor([MenuCodes.Cobros, MenuCodes.ReportesCobros]);

        var escrituras = endpoints.Where(e =>
            !(e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []).All(m => HttpMethods.IsGet(m)));
        var lecturas = endpoints.Except(escrituras);

        Assert.NotEmpty(escrituras);
        Assert.NotEmpty(lecturas);
        Assert.All(escrituras, e => Assert.Equal(escrituraEsperada, PoliticaDe(e)));
        Assert.All(lecturas, e => Assert.Equal(lecturaEsperada, PoliticaDe(e)));
    }
}
