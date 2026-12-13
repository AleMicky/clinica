using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Validators;

public sealed class RegistrarEmergenciaInsumoRequestValidator : AbstractValidator<RegistrarEmergenciaInsumoRequest>
{
    public RegistrarEmergenciaInsumoRequestValidator()
    {
        RuleFor(x => x.AlmacenId).GreaterThan(0).WithMessage("El almacén es obligatorio.");
        RuleFor(x => x.ProductoId).GreaterThan(0).WithMessage("El producto es obligatorio.");
        RuleFor(x => x.Cantidad).GreaterThan(0).WithMessage("La cantidad debe ser mayor que cero.");
        RuleFor(x => x.Observacion).MaximumLength(300).WithMessage("La observación no puede superar los 300 caracteres.");
    }
}

public sealed class AnularEmergenciaInsumoRequestValidator : AbstractValidator<AnularEmergenciaInsumoRequest>
{
    public AnularEmergenciaInsumoRequestValidator()
    {
        RuleFor(x => x.MotivoAnulacion).NotEmpty().WithMessage("El motivo de anulación es obligatorio.")
            .MaximumLength(300).WithMessage("El motivo no puede superar los 300 caracteres.");
    }
}

public sealed class RegistrarEmergenciaInsumosLoteRequestValidator : AbstractValidator<RegistrarEmergenciaInsumosLoteRequest>
{
    public RegistrarEmergenciaInsumosLoteRequestValidator()
    {
        RuleFor(x => x.Insumos).NotEmpty().WithMessage("Agregue al menos un producto.")
            .Must(i => i.Count <= 50).WithMessage("Máximo 50 productos por registro.");
        RuleForEach(x => x.Insumos).SetValidator(new RegistrarEmergenciaInsumoRequestValidator());
    }
}
