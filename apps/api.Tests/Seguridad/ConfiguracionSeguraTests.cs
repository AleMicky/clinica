using System.Text.Json;
using Clinica.Api.Shared.Jwt;

namespace Clinica.Api.Tests.Seguridad;

public sealed class JwtOptionsValidatorTests
{
    private static JwtOptions Opciones(string secretKey, string issuer = "Clinica.Api", string audience = "Clinica.Web") => new()
    {
        SecretKey = secretKey,
        Issuer = issuer,
        Audience = audience
    };

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Una_clave_vacia_impide_arrancar_e_indica_como_configurarla(string clave)
    {
        var error = Assert.Throws<InvalidOperationException>(() => JwtOptionsValidator.Validate(Opciones(clave)));

        Assert.Contains("user-secrets", error.Message);
        Assert.Contains("Jwt__SecretKey", error.Message);
    }

    [Fact]
    public void Una_clave_corta_es_rechazada()
    {
        Assert.Throws<InvalidOperationException>(() =>
            JwtOptionsValidator.Validate(Opciones(new string('a', 31))));
    }

    [Fact]
    public void Una_clave_de_32_bytes_o_mas_es_aceptada()
    {
        var opciones = Opciones(new string('a', 32));

        Assert.Same(opciones, JwtOptionsValidator.Validate(opciones));
    }

    [Fact]
    public void Issuer_y_audience_son_obligatorios()
    {
        var clave = new string('a', 48);

        Assert.Throws<InvalidOperationException>(() => JwtOptionsValidator.Validate(Opciones(clave, issuer: "")));
        Assert.Throws<InvalidOperationException>(() => JwtOptionsValidator.Validate(Opciones(clave, audience: " ")));
    }
}

/// <summary>Evita que vuelvan a versionarse secretos en la configuración de la API.</summary>
public sealed class ArchivosDeConfiguracionTests
{
    private static string DirectorioApi()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidato = Path.Combine(dir.FullName, "api", "appsettings.json");
            if (File.Exists(candidato))
                return Path.GetDirectoryName(candidato)!;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró apps/api/appsettings.json.");
    }

    public static IEnumerable<object[]> Archivos() =>
        Directory.GetFiles(DirectorioApi(), "appsettings*.json").Select(f => new object[] { Path.GetFileName(f) });

    [Theory]
    [MemberData(nameof(Archivos))]
    public void Los_appsettings_versionados_no_contienen_secretos(string archivo)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(DirectorioApi(), archivo)));

        var secretos = new List<string>();
        Revisar(json.RootElement, "", secretos);

        Assert.True(secretos.Count == 0,
            $"{archivo} contiene secretos que deben ir en user-secrets o variables de entorno: {string.Join(", ", secretos)}");
    }

    private static void Revisar(JsonElement element, string ruta, List<string> secretos)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var propiedad in element.EnumerateObject())
                    Revisar(propiedad.Value, ruta.Length == 0 ? propiedad.Name : $"{ruta}:{propiedad.Name}", secretos);
                break;

            case JsonValueKind.String:
                var valor = element.GetString() ?? string.Empty;
                var nombre = ruta.Split(':').Last();
                var esClave = nombre.Contains("SecretKey", StringComparison.OrdinalIgnoreCase)
                              || nombre.Contains("Password", StringComparison.OrdinalIgnoreCase);
                var esConexion = ruta.StartsWith("ConnectionStrings", StringComparison.OrdinalIgnoreCase)
                                 && valor.Contains("Password=", StringComparison.OrdinalIgnoreCase);

                if ((esClave && valor.Length > 0) || esConexion)
                    secretos.Add(ruta);
                break;
        }
    }
}
