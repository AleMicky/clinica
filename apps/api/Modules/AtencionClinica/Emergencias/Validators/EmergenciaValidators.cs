using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Validators;

public sealed class SignosVitalesRequestValidator : AbstractValidator<SignosVitalesRequest>
{
    public SignosVitalesRequestValidator()
    {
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

public sealed class RegistrarEmergenciaRequestValidator : AbstractValidator<RegistrarEmergenciaRequest>
{
    public RegistrarEmergenciaRequestValidator()
    {
        RuleFor(x => x.AdmisionId).GreaterThan(0).WithMessage("La admisión es obligatoria.");
        RuleFor(x => x.MotivoConsulta).NotEmpty().WithMessage("El motivo de consulta es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
        RuleFor(x => x.Prioridad).IsInEnum().WithMessage("La prioridad de triaje no es válida.");
        RuleFor(x => x.Signos!).SetValidator(new SignosVitalesRequestValidator()).When(x => x.Signos is not null);
    }
}

public sealed class ActualizarTriajeRequestValidator : AbstractValidator<ActualizarTriajeRequest>
{
    public ActualizarTriajeRequestValidator()
    {
        RuleFor(x => x.Prioridad).IsInEnum().WithMessage("La prioridad de triaje no es válida.");
        RuleFor(x => x.Signos!).SetValidator(new SignosVitalesRequestValidator()).When(x => x.Signos is not null);
    }
}

public sealed class CerrarEmergenciaRequestValidator : AbstractValidator<CerrarEmergenciaRequest>
{
    public CerrarEmergenciaRequestValidator()
    {
        RuleFor(x => x.Estado).IsInEnum().WithMessage("El estado final no es válido.");
        RuleFor(x => x.Conducta).NotEmpty().WithMessage("La conducta es obligatoria.")
            .MaximumLength(500).WithMessage("La conducta no puede superar los 500 caracteres.");
        RuleFor(x => x.CamaId).NotNull().GreaterThan(0)
            .When(x => x.Estado == Entity.EstadoEmergencia.Internado)
            .WithMessage("Seleccione la cama para internar al paciente.");
    }
}
