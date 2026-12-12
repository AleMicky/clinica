using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Validators;

public sealed class CamaRequestValidator : AbstractValidator<CamaRequest>
{
    public CamaRequestValidator()
    {
        RuleFor(x => x.Codigo).NotEmpty().WithMessage("El código de la cama es obligatorio.")
            .MaximumLength(20).WithMessage("El código no puede superar los 20 caracteres.");
        RuleFor(x => x.Ubicacion).MaximumLength(100)
            .WithMessage("La ubicación no puede superar los 100 caracteres.");
        RuleFor(x => x.Estado).IsInEnum().WithMessage("El estado de la cama no es válido.");
    }
}

public sealed class IngresarInternacionRequestValidator : AbstractValidator<IngresarInternacionRequest>
{
    public IngresarInternacionRequestValidator()
    {
        RuleFor(x => x.AdmisionId).GreaterThan(0).WithMessage("La admisión es obligatoria.");
        RuleFor(x => x.CamaId).GreaterThan(0).WithMessage("La cama es obligatoria.");
        RuleFor(x => x.MotivoIngreso).NotEmpty().WithMessage("El motivo de ingreso es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
        RuleFor(x => x.Diagnostico).MaximumLength(500)
            .WithMessage("El diagnóstico no puede superar los 500 caracteres.");
    }
}

public sealed class TrasladarInternacionRequestValidator : AbstractValidator<TrasladarInternacionRequest>
{
    public TrasladarInternacionRequestValidator() =>
        RuleFor(x => x.CamaId).GreaterThan(0).WithMessage("La cama es obligatoria.");
}

public sealed class AltaInternacionRequestValidator : AbstractValidator<AltaInternacionRequest>
{
    public AltaInternacionRequestValidator() =>
        RuleFor(x => x.MotivoAlta).NotEmpty().WithMessage("El motivo del alta es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
}

public sealed class NotaEnfermeriaRequestValidator : AbstractValidator<NotaEnfermeriaRequest>
{
    public NotaEnfermeriaRequestValidator()
    {
        RuleFor(x => x.Nota).NotEmpty().WithMessage("La nota es obligatoria.")
            .MaximumLength(1000).WithMessage("La nota no puede superar los 1000 caracteres.");
        RuleFor(x => x.Temperatura).InclusiveBetween(25m, 45m).When(x => x.Temperatura.HasValue)
            .WithMessage("La temperatura debe estar entre 25 y 45 °C.");
        RuleFor(x => x.FrecuenciaCardiaca).InclusiveBetween(10, 300).When(x => x.FrecuenciaCardiaca.HasValue)
            .WithMessage("La frecuencia cardiaca no es válida.");
        RuleFor(x => x.FrecuenciaRespiratoria).InclusiveBetween(1, 100).When(x => x.FrecuenciaRespiratoria.HasValue)
            .WithMessage("La frecuencia respiratoria no es válida.");
        RuleFor(x => x.PresionSistolica).InclusiveBetween(30, 300).When(x => x.PresionSistolica.HasValue)
            .WithMessage("La presión sistólica no es válida.");
        RuleFor(x => x.PresionDiastolica).InclusiveBetween(20, 200).When(x => x.PresionDiastolica.HasValue)
            .WithMessage("La presión diastólica no es válida.");
        RuleFor(x => x.SaturacionOxigeno).InclusiveBetween(0, 100).When(x => x.SaturacionOxigeno.HasValue)
            .WithMessage("La saturación debe estar entre 0 y 100.");
    }
}
