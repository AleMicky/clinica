using Clinica.Api.Modules.Almacenes.Existencia.Dtos;
using FluentValidation;

namespace Clinica.Api.Modules.Almacenes.Existencia.Validators;

public sealed class CreateExistenciaRequestValidator
    : AbstractValidator<CreateExistenciaRequest>
{
    public CreateExistenciaRequestValidator()
    {
        RuleFor(x => x.AlmacenId)
            .GreaterThan(0)
            .WithMessage("El almacén es obligatorio.");

        RuleFor(x => x.ProductoId)
            .GreaterThan(0)
            .WithMessage("El producto es obligatorio.");
    }
}
