using Clinica.Api.Modules.Almacenes.Producto.Dtos;
using Clinica.Api.Modules.Almacenes.Producto.Mappers;
using Clinica.Api.Modules.Almacenes.Producto.Validators;

namespace Clinica.Api.Tests.Almacenes;

public sealed class ProductoPrecioVentaTests
{
    private static CreateProductoRequest Request(decimal precio, decimal porcentaje) => new()
    {
        Codigo = "PROD-01",
        Nombre = "Paracetamol 500 mg",
        CategoriaProductoId = 1,
        UnidadMedidaId = 1,
        PrecioVenta = precio,
        PorcentajeVenta = porcentaje
    };

    [Fact]
    public void Mapper_lleva_precio_y_porcentaje_de_la_peticion_a_la_entidad_y_a_la_respuesta()
    {
        var entity = ProductoMapper.ToEntity(Request(17m, 70m));

        Assert.Equal(17m, entity.PrecioVenta);
        Assert.Equal(70m, entity.PorcentajeVenta);

        var response = ProductoMapper.ToResponse(entity);
        Assert.Equal(17m, response.PrecioVenta);
        Assert.Equal(70m, response.PorcentajeVenta);
    }

    [Fact]
    public void Validador_acepta_precio_y_porcentaje_validos()
    {
        var result = new CreateProductoRequestValidator().Validate(Request(17m, 70m));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -5)]
    [InlineData(0, 10_001)]
    public void Validador_rechaza_precio_o_porcentaje_fuera_de_rango(decimal precio, decimal porcentaje)
    {
        var result = new CreateProductoRequestValidator().Validate(Request(precio, porcentaje));

        Assert.False(result.IsValid);
    }
}
