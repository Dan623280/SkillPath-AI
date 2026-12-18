using FluentValidation;
using Learning.Application.DTOs;
using Learning.Domain.Entities;
using Learning.Domain.Enums;

namespace Learning.Application.Validators;

public sealed class ModuleMethodologyValidator : AbstractValidator<ModuleMethodologyDto>
{
    public ModuleMethodologyValidator()
    {
        RuleFor(x => x.LearningObjective).MaximumLength(1000);
        RuleFor(x => x.TheorySummary).MaximumLength(4000);
        RuleFor(x => x.DoubtsGuidance).MaximumLength(2000);
        RuleFor(x => x.SelfExplanationPrompt).MaximumLength(2000);
        RuleFor(x => x.ChallengeStatement).MaximumLength(3000);
        RuleFor(x => x.EvaluationRubric).MaximumLength(3000);
        RuleFor(x => x.FeedbackGuidelines).MaximumLength(2000);
        RuleFor(x => x.AdvancementCriteria).MaximumLength(1000);
    }
}

public sealed class CreateModuleRequestValidator : AbstractValidator<CreateModuleRequestDto>
{
    public CreateModuleRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Module title is required.")
            .MaximumLength(200).WithMessage("Module title cannot exceed 200 characters.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Module description is required.")
            .MaximumLength(2000).WithMessage("Module description cannot exceed 2000 characters.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Module.MaxOrderIndex)
            .WithMessage($"Module order index must be between 1 and {Module.MaxOrderIndex}.");

        RuleFor(x => x.Methodology)
            .NotNull().WithMessage("Module methodology template is required.")
            .SetValidator(new ModuleMethodologyValidator());
    }
}

public sealed class UpdateModuleRequestValidator : AbstractValidator<UpdateModuleRequestDto>
{
    public UpdateModuleRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Module title is required.")
            .MaximumLength(200).WithMessage("Module title cannot exceed 200 characters.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Module description is required.")
            .MaximumLength(2000).WithMessage("Module description cannot exceed 2000 characters.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Module.MaxOrderIndex)
            .WithMessage($"Module order index must be between 1 and {Module.MaxOrderIndex}.");

        RuleFor(x => x.Methodology)
            .NotNull().WithMessage("Module methodology template is required.")
            .SetValidator(new ModuleMethodologyValidator());
    }
}

public sealed class CreateLessonRequestValidator : AbstractValidator<CreateLessonRequestDto>
{
    public CreateLessonRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Lesson title is required.")
            .MaximumLength(200).WithMessage("Lesson title cannot exceed 200 characters.");

        RuleFor(x => x.LearningObjective)
            .NotEmpty().WithMessage("Lesson learning objective is required.")
            .MaximumLength(1000).WithMessage("Lesson learning objective cannot exceed 1000 characters.");

        RuleFor(x => x.TheoryContent)
            .NotEmpty().WithMessage("Lesson theory content is required.")
            .MaximumLength(20000).WithMessage("Lesson theory content cannot exceed 20000 characters.");

        RuleFor(x => x.CodeExample)
            .MaximumLength(10000).WithMessage("Code example cannot exceed 10000 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.CodeExample));

        RuleFor(x => x.CodeLanguage)
            .MaximumLength(40).WithMessage("Code language cannot exceed 40 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.CodeLanguage));

        RuleFor(x => x.EstimatedMinutes)
            .InclusiveBetween(1, 600).WithMessage("Estimated minutes must be between 1 and 600.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Lesson.MaxOrderIndex)
            .WithMessage($"Lesson order index must be between 1 and {Lesson.MaxOrderIndex}.");
    }
}

public sealed class UpdateLessonRequestValidator : AbstractValidator<UpdateLessonRequestDto>
{
    public UpdateLessonRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Lesson title is required.")
            .MaximumLength(200).WithMessage("Lesson title cannot exceed 200 characters.");

        RuleFor(x => x.LearningObjective)
            .NotEmpty().WithMessage("Lesson learning objective is required.")
            .MaximumLength(1000).WithMessage("Lesson learning objective cannot exceed 1000 characters.");

        RuleFor(x => x.TheoryContent)
            .NotEmpty().WithMessage("Lesson theory content is required.")
            .MaximumLength(20000).WithMessage("Lesson theory content cannot exceed 20000 characters.");

        RuleFor(x => x.CodeExample)
            .MaximumLength(10000).WithMessage("Code example cannot exceed 10000 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.CodeExample));

        RuleFor(x => x.CodeLanguage)
            .MaximumLength(40).WithMessage("Code language cannot exceed 40 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.CodeLanguage));

        RuleFor(x => x.EstimatedMinutes)
            .InclusiveBetween(1, 600).WithMessage("Estimated minutes must be between 1 and 600.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Lesson.MaxOrderIndex)
            .WithMessage($"Lesson order index must be between 1 and {Lesson.MaxOrderIndex}.");
    }
}

public sealed class CreateResourceRequestValidator : AbstractValidator<CreateResourceRequestDto>
{
    public CreateResourceRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Resource title is required.")
            .MaximumLength(200).WithMessage("Resource title cannot exceed 200 characters.");

        RuleFor(x => x.Type)
            .NotEmpty().WithMessage("Resource type is required ('Text', 'Code', or 'Link').")
            .IsEnumName(typeof(ResourceType), caseSensitive: false)
            .WithMessage("Resource type must be 'Text', 'Code', or 'Link'.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Resource.MaxOrderIndex)
            .WithMessage($"Resource order index must be between 1 and {Resource.MaxOrderIndex}.");

        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("URL is required for Link resources.")
            .When(x => string.Equals(x.Type, nameof(ResourceType.Link), StringComparison.OrdinalIgnoreCase));

        RuleFor(x => x.Url)
            .MaximumLength(1000).WithMessage("Resource URL cannot exceed 1000 characters.")
            .Must(IsValidHttpUrl).WithMessage("URL must be a valid absolute HTTP or HTTPS URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.Url));

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Content is required for Text or Code resources.")
            .MaximumLength(15000).WithMessage("Resource content cannot exceed 15000 characters.")
            .When(x => string.Equals(x.Type, nameof(ResourceType.Text), StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x.Type, nameof(ResourceType.Code), StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsValidHttpUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public sealed class UpdateResourceRequestValidator : AbstractValidator<UpdateResourceRequestDto>
{
    public UpdateResourceRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Resource title is required.")
            .MaximumLength(200).WithMessage("Resource title cannot exceed 200 characters.");

        RuleFor(x => x.Type)
            .NotEmpty().WithMessage("Resource type is required ('Text', 'Code', or 'Link').")
            .IsEnumName(typeof(ResourceType), caseSensitive: false)
            .WithMessage("Resource type must be 'Text', 'Code', or 'Link'.");

        RuleFor(x => x.OrderIndex)
            .InclusiveBetween(1, Resource.MaxOrderIndex)
            .WithMessage($"Resource order index must be between 1 and {Resource.MaxOrderIndex}.");

        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("URL is required for Link resources.")
            .When(x => string.Equals(x.Type, nameof(ResourceType.Link), StringComparison.OrdinalIgnoreCase));

        RuleFor(x => x.Url)
            .MaximumLength(1000).WithMessage("Resource URL cannot exceed 1000 characters.")
            .Must(CreateResourceRequestValidator.IsValidHttpUrl).WithMessage("URL must be a valid absolute HTTP or HTTPS URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.Url));

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Content is required for Text or Code resources.")
            .MaximumLength(15000).WithMessage("Resource content cannot exceed 15000 characters.")
            .When(x => string.Equals(x.Type, nameof(ResourceType.Text), StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x.Type, nameof(ResourceType.Code), StringComparison.OrdinalIgnoreCase));
    }
}
