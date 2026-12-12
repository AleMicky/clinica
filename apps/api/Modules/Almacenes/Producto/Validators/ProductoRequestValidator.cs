using Clinica.Api.Modules.Almacenes.Producto.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.Almacenes.Producto.Validators;

public abstract class ProductoRequestValidator<TRequest>
    : AbstractValidator<TRequest>
    where TRequest : ProductoRequest
{
    protected ProductoRequestValidator()
    {
        RuleFor(x => x.Codigo)
            .NotEmpty()
            .WithMessage("El código es obligatorio.")
            .MaximumLength(20)
            .WithMessage("El código no puede superar los 20 caracteres.");

        RuleFor(x => x.Nombre)
            .NotEmpty()
            .WithMessage("El nombre es obligatorio.")
            .MaximumLength(150)
            .WithMessage("El nombre no puede superar los 150 caracteres.");

        RuleFor(x => x.Descripcion)
            .MaximumLength(500)
            .WithMessage("La descripción no puede superar los 500 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Descripcion));

        RuleFor(x => x.CategoriaProductoId)
            .GreaterThan(0)
            .WithMessage("La categoría de producto es obligatoria.");

        RuleFor(x => x.MarcaId)
            .GreaterThan(0)
            .WithMessage("La marca seleccionada no es válida.")
            .When(x => x.MarcaId.HasValue);

        RuleFor(x => x.UnidadMedidaId)
            .GreaterThan(0)
            .WithMessage("La unidad de medida es obligatoria.");

        RuleFor(x => x.ProveedorId)
            .GreaterThan(0)
            .WithMessage("El proveedor seleccionado no es válido.")
            .When(x => x.ProveedorId.HasValue);

        RuleFor(x => x.PrecioVenta)
            .InclusiveBetween(0, 9_999_999_999_999_999m)
            .WithMessage("El precio de venta no puede ser negativo.");

        RuleFor(x => x.PorcentajeVenta)
            .InclusiveBetween(0, 10_000m)
            .WithMessage("El porcentaje de venta debe estar entre 0 y 10000.");

        RuleFor(x => x.StockMinimo)
            .GreaterThanOrEqualTo(0)
            .WithMessage("El stock mínimo no puede ser negativo.");

        RuleFor(x => x.StockMaximo)
            .GreaterThanOrEqualTo(0)
            .WithMessage("El stock máximo no puede ser negativo.")
            .When(x => x.StockMaximo.HasValue);

        RuleFor(x => x)
            .Must(x => !x.StockMaximo.HasValue || x.StockMinimo <= x.StockMaximo.Value)
            .WithMessage("El stock mínimo no puede ser mayor que el stock máximo.");
    }
}

public sealed class CreateProductoRequestValidator
    : ProductoRequestValidator<CreateProductoRequest>;

public sealed class UpdateProductoRequestValidator
    : ProductoRequestValidator<UpdateProductoRequest>;

public sealed class DeleteProductosRequestValidator
    : AbstractValidator<DeleteProductosRequest>
{
    public DeleteProductosRequestValidator()
    {
        RuleFor(x => x.Ids)
            .NotEmpty()
            .WithMessage("Debe proporcionar al menos un ID de producto.")
            .Must(ids => ids != null && ids.Count > 0 && ids.All(id => id > 0))
            .WithMessage("Todos los identificadores de producto deben ser válidos.");
    }
}

