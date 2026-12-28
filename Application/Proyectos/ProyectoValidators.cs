using FluentValidation;

namespace ApiRespaldoDocumental.Application.Proyectos;

public sealed class CreateProyectoRequestValidator : AbstractValidator<CreateProyectoRequest>
{
    public CreateProyectoRequestValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(200);
        RuleFor(x => x.Descripcion).MaximumLength(1000);
        RuleFor(x => x.BlogIds).Must(ids => ids is null || ids.All(id => id > 0) && ids.Distinct().Count() == ids.Count)
            .WithMessage("Los IDs de documentos deben ser positivos y no repetirse.");
    }
}

public sealed class UpdateProyectoRequestValidator : AbstractValidator<UpdateProyectoRequest>
{
    public UpdateProyectoRequestValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(200);
        RuleFor(x => x.Descripcion).MaximumLength(1000);
    }
}

public sealed class AddProyectoDocumentRequestValidator : AbstractValidator<AddProyectoDocumentRequest>
{
    public AddProyectoDocumentRequestValidator() =>
        RuleFor(x => x.BlogId).GreaterThan(0);
}

public sealed class CreateProyectoLinkRequestValidator : AbstractValidator<CreateProyectoLinkRequest>
{
    public CreateProyectoLinkRequestValidator()
    {
        RuleFor(x => x.MaxUsos).GreaterThan(0).When(x => x.MaxUsos.HasValue);
        RuleFor(x => x.ExpiraEn).GreaterThan(DateTimeOffset.UtcNow).When(x => x.ExpiraEn.HasValue);
        RuleFor(x => x.Codigo).MaximumLength(128);
        RuleFor(x => x.Codigo).NotEmpty().When(x => x.Codigo is not null);
        RuleFor(x => x.Codigo)
            .Must(x => x is null || System.Text.Encoding.UTF8.GetByteCount(x) <= 72)
            .WithMessage("El código no puede superar 72 bytes UTF-8.");
    }
}

public sealed class CreateProyectoInvitationRequestValidator : AbstractValidator<CreateProyectoInvitationRequest>
{
    public CreateProyectoInvitationRequestValidator()
    {
        RuleFor(x => x).Must(x => x.UsuarioId.HasValue ^ !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Indica exactamente un UsuarioId o un Email.");
        RuleFor(x => x.UsuarioId).GreaterThan(0).When(x => x.UsuarioId.HasValue);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.ExpiraEn).GreaterThan(DateTimeOffset.UtcNow).When(x => x.ExpiraEn.HasValue);
        RuleFor(x => x.Codigo)
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Las invitaciones por correo requieren un código de acceso.");
        RuleFor(x => x.Codigo).NotEmpty().When(x => x.Codigo is not null);
        RuleFor(x => x.Codigo).MaximumLength(128);
        RuleFor(x => x.Codigo)
            .Must(x => x is null || System.Text.Encoding.UTF8.GetByteCount(x) <= 72)
            .WithMessage("El código no puede superar 72 bytes UTF-8.");
        RuleFor(x => x.MaxUsos).GreaterThan(0).When(x => x.MaxUsos.HasValue)
            .WithMessage("El máximo de lecturas debe ser mayor que cero.");
    }
}
