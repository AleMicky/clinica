using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Tests.Seguridad;

public sealed class EnumQueryTests
{
    [Theory]
    [InlineData("enEspera")]
    [InlineData("EnEspera")]
    [InlineData("ENESPERA")]
    [InlineData(" enEspera ")]
    [InlineData("1")]
    public void Acepta_cualquier_capitalizacion_y_el_valor_numerico(string valor) =>
        Assert.Equal(EstadoEmergencia.EnEspera, EnumQuery.Parse<EstadoEmergencia>(valor));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Vacio_significa_sin_filtro(string? valor) =>
        Assert.Null(EnumQuery.Parse<EstadoEmergencia>(valor));

    [Theory]
    [InlineData("inexistente")]
    [InlineData("99")]
    public void Rechaza_valores_que_no_existen(string valor) =>
        Assert.Throws<BusinessException>(() => EnumQuery.Parse<EstadoEmergencia>(valor));
}
