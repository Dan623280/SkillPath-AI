using FluentValidation;
using Learning.Application.DTOs;
using Learning.Domain.Entities;
using Learning.Domain.Enums;

namespace Learning.Application.Validators;

public sealed class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequestDto>
{
    public CreateCourseRequestValidator()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("A valid CategoryId is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Course title is required.")
            .MaximumLength(200).WithMessage("Course title cannot exceed 200 characters.");

        RuleFor(x => x.Slug)
            .MaximumLength(140).WithMessage("Course slug cannot exceed 140 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Course description is required.")
            .MaximumLength(2000).WithMessage("Course description cannot exceed 2000 characters.");

        RuleFor(x => x.Level)
            .MaximumLength(50).WithMessage("Course level cannot exceed 50 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Level));

        RuleFor(x => x.Requirements)
            .MaximumLength(Course.MaxRequirementsLength)
            .WithMessage($"Course requirements cannot exceed {Course.MaxRequirementsLength} characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Requirements));

        RuleFor(x => x.Icon)
            .MaximumLength(50).WithMessage("Course icon cannot exceed 50 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Icon));

        RuleFor(x => x.AccessTier)
            .NotEmpty().WithMessage("AccessTier is required ('Gratis' or 'Premium').")
            .IsEnumName(typeof(CourseAccessTier), caseSensitive: false)
            .WithMessage("AccessTier must be either 'Gratis' or 'Premium'.");
    }
}

public sealed class UpdateCourseRequestValidator : AbstractValidator<UpdateCourseRequestDto>
{
    public UpdateCourseRequestValidator()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("A valid CategoryId is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Course title is required.")
            .MaximumLength(200).WithMessage("Course title cannot exceed 200 characters.");

        RuleFor(x => x.Slug)
            .MaximumLength(140).WithMessage("Course slug cannot exceed 140 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Course description is required.")
            .MaximumLength(2000).WithMessage("Course description cannot exceed 2000 characters.");

        RuleFor(x => x.Level)
            .MaximumLength(50).WithMessage("Course level cannot exceed 50 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Level));

        RuleFor(x => x.Requirements)
            .MaximumLength(Course.MaxRequirementsLength)
            .WithMessage($"Course requirements cannot exceed {Course.MaxRequirementsLength} characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Requirements));

        RuleFor(x => x.Icon)
            .MaximumLength(50).WithMessage("Course icon cannot exceed 50 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Icon));

        RuleFor(x => x.AccessTier)
            .NotEmpty().WithMessage("AccessTier is required ('Gratis' or 'Premium').")
            .IsEnumName(typeof(CourseAccessTier), caseSensitive: false)
            .WithMessage("AccessTier must be either 'Gratis' or 'Premium'.");
    }
}

public sealed class CatalogReindexRequestValidator : AbstractValidator<CatalogReindexRequestDto>
{
    public CatalogReindexRequestValidator()
    {
        RuleFor(x => x.ApprovalId)
            .NotEmpty().WithMessage("An explicit administrator ApprovalId is required to execute catalog repair (RB-07).")
            .MaximumLength(100).WithMessage("ApprovalId cannot exceed 100 characters.");

        RuleFor(x => x.TicketId)
            .MaximumLength(100).WithMessage("TicketId cannot exceed 100 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.TicketId));
    }
}
