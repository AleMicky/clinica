using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Validators;

public sealed class RegistrarEmergenciaServicioRequestValidator : AbstractValidator<RegistrarEmergenciaServicioRequest>
{
    public RegistrarEmergenciaServicioRequestValidator()
    {
        RuleFor(x => x.ServicioId).GreaterThan(0).WithMessage("El servicio es obligatorio.");
        RuleFor(x => x.MedicoId).GreaterThan(0).When(x => x.MedicoId.HasValue).WithMessage("El médico no es válido.");
        RuleFor(x => x.Cantidad).GreaterThan(0).WithMessage("La cantidad debe ser mayor que cero.");
        RuleFor(x => x.PrecioUnitario).GreaterThanOrEqualTo(0).WithMessage("El precio no puede ser negativo.");
        RuleFor(x => x.Descuento).GreaterThanOrEqualTo(0).WithMessage("El descuento no puede ser negativo.")
            .Must((x, d) => d <= x.Cantidad * x.PrecioUnitario).WithMessage("El descuento no puede superar el importe.");
        RuleFor(x => x.Observacion).MaximumLength(300).WithMessage("La observación no puede superar los 300 caracteres.");
    }
}

public sealed class RegistrarEmergenciaServiciosLoteRequestValidator : AbstractValidator<RegistrarEmergenciaServiciosLoteRequest>
{
    public RegistrarEmergenciaServiciosLoteRequestValidator()
    {
        RuleFor(x => x.Servicios).NotEmpty().WithMessage("Agregue al menos un servicio.")
            .Must(s => s.Count <= 50).WithMessage("Máximo 50 servicios por registro.");
        RuleForEach(x => x.Servicios).SetValidator(new RegistrarEmergenciaServicioRequestValidator());
    }
}

public sealed class AnularEmergenciaServicioRequestValidator : AbstractValidator<AnularEmergenciaServicioRequest>
{
    public AnularEmergenciaServicioRequestValidator()
    {
        RuleFor(x => x.MotivoAnulacion).NotEmpty().WithMessage("El motivo de anulación es obligatorio.")
            .MaximumLength(300).WithMessage("El motivo no puede superar los 300 caracteres.");
    }
}
