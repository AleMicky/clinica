using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Validators;

public sealed class RegistrarEmergenciaRequestValidator : AbstractValidator<RegistrarEmergenciaRequest>
{
    public RegistrarEmergenciaRequestValidator()
    {
        RuleFor(x => x.PacienteId).GreaterThan(0).WithMessage("El paciente es obligatorio.");
        RuleFor(x => x.AdmisionId).GreaterThan(0).When(x => x.AdmisionId.HasValue)
            .WithMessage("La admisión no es válida.");
        RuleFor(x => x.MotivoConsulta).NotEmpty().WithMessage("El motivo de consulta es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar los 500 caracteres.");
        RuleFor(x => x.Prioridad).IsInEnum().WithMessage("La prioridad de triaje no es válida.");
    }
}

public sealed class ActualizarTriajeRequestValidator : AbstractValidator<ActualizarTriajeRequest>
{
    public ActualizarTriajeRequestValidator()
    {
        RuleFor(x => x.Prioridad).IsInEnum().WithMessage("La prioridad de triaje no es válida.");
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
