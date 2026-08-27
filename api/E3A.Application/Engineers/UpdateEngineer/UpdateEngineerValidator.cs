using Core.Validation.Extensions;
using E3A.Application.Exceptions;
using E3A.Domain.Engineers;
using FluentValidation;

namespace E3A.Application.Engineers.UpdateEngineer;

public sealed class UpdateEngineerValidator : AbstractValidator<UpdateEngineerCommand>
{
    public UpdateEngineerValidator()
    {
        RuleFor(x => x.EngineerId).ValidateRequired(ErrorCodes.EngineerIdRequired);

        RuleFor(x => x.DisplayName)
            .ValidateRequired(ErrorCodes.EngineerDisplayNameRequired)
            .ValidateMaxLength(Engineer.DisplayNameMaxLength, ErrorCodes.EngineerDisplayNameTooLong);

        RuleFor(x => x.DisplayName)
            .Must(displayName => displayName.Any(char.IsAsciiLetterOrDigit))
            .WithMessage("{PropertyName} must contain at least one English letter or digit.")
            .WithErrorCode(ErrorCodes.EngineerDisplayNameInvalid)
            .When(x => !string.IsNullOrWhiteSpace(x.DisplayName));

        RuleFor(x => x.Description)
            .ValidateMaxLength(Engineer.DescriptionMaxLength, ErrorCodes.EngineerDescriptionTooLong);

        RuleFor(x => x.Tags)
            .ValidateListMaxItems(Engineer.MaxTags, ErrorCodes.EngineerTooManyTags);

        RuleForEach(x => x.Tags)
            .ValidateRequired(ErrorCodes.EngineerTagRequired)
            .ValidateMaxLength(Engineer.TagMaxLength, ErrorCodes.EngineerTagTooLong);
    }
}
