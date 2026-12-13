using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Validators;

public sealed class CargoInsumoDetalleRequestValidator : AbstractValidator<CargoInsumoDetalleRequest>
{
    public CargoInsumoDetalleRequestValidator()
    {
        RuleFor(x => x.ProductoId).GreaterThan(0).WithMessage("Seleccione el producto.");
        RuleFor(x => x.Cantidad).GreaterThan(0).WithMessage("La cantidad debe ser mayor a cero.");
        RuleFor(x => x.PrecioUnitario!.Value).GreaterThanOrEqualTo(0)
            .When(x => x.PrecioUnitario.HasValue)
            .WithMessage("El precio no puede ser negativo.");
    }
}

public sealed class RegistrarCargoInsumoRequestValidator : AbstractValidator<RegistrarCargoInsumoRequest>
{
    public RegistrarCargoInsumoRequestValidator()
    {
        RuleFor(x => x.Detalles).NotEmpty().WithMessage("Agregue al menos un insumo.");
        RuleForEach(x => x.Detalles).SetValidator(new CargoInsumoDetalleRequestValidator());
    }
}

public sealed class AnularCargoInsumoRequestValidator : AbstractValidator<AnularCargoInsumoRequest>
{
    public AnularCargoInsumoRequestValidator()
    {
        RuleFor(x => x.MotivoAnulacion).NotEmpty().WithMessage("El motivo de anulación es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
    }
}
