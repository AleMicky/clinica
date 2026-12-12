using Clinica.Api.Modules.Cajas.Liquidacion.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Validators;

public sealed class CrearLiquidacionRequestValidator : AbstractValidator<CrearLiquidacionRequest>
{
    public CrearLiquidacionRequestValidator()
    {
        RuleFor(x => x.TurnoCajaId).GreaterThan(0).WithMessage("El turno de caja es obligatorio.");
        RuleFor(x => x.Observacion).MaximumLength(500)
            .WithMessage("La observación no puede superar los 500 caracteres.");
    }
}

public sealed class ConfirmarLiquidacionRequestValidator : AbstractValidator<ConfirmarLiquidacionRequest>
{
    public ConfirmarLiquidacionRequestValidator()
    {
        RuleFor(x => x.MontoRecibido).GreaterThanOrEqualTo(0)
            .WithMessage("El monto recibido no puede ser negativo.");
        RuleFor(x => x.Observacion).MaximumLength(500)
            .WithMessage("La observación no puede superar los 500 caracteres.");
    }
}

public sealed class AnularLiquidacionRequestValidator : AbstractValidator<AnularLiquidacionRequest>
{
    public AnularLiquidacionRequestValidator()
    {
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("El motivo de anulación es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
    }
}
