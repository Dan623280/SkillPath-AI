using Learning.Application.DTOs;
using Learning.Application.Validators;
using Learning.Domain.Entities;

namespace Learning.Tests.Application;

public sealed class ValidatorTests
{
    [Fact]
    public void CreateCourseRequestValidator_RejectsInvalidTierEmptyFieldsAndTooLongRequirements()
    {
        var validator = new CreateCourseRequestValidator();
        var invalid = new CreateCourseRequestDto(
            Guid.Empty,
            "",
            null,
            "",
            null,
            new string('x', Course.MaxRequirementsLength + 1),
            null,
            "VIP");

        var result = validator.Validate(invalid);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequestDto.CategoryId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequestDto.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequestDto.Requirements));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequestDto.AccessTier));
    }

    [Fact]
    public void CreateAndUpdateResourceValidators_RejectUnsafeUrlsAndEmptyCode()
    {
        var createValidator = new CreateResourceRequestValidator();
        var updateValidator = new UpdateResourceRequestValidator();

        var badLink = createValidator.Validate(new CreateResourceRequestDto("Enlace", "Link", null, "javascript:alert(1)", 1));
        Assert.False(badLink.IsValid);

        var badOptionalUrlOnText = updateValidator.Validate(new UpdateResourceRequestDto("Nota", "Text", "Texto válido", "javascript:alert(1)", 1));
        Assert.False(badOptionalUrlOnText.IsValid);

        var badCode = createValidator.Validate(new CreateResourceRequestDto("Snippet", "Code", "", null, 1));
        Assert.False(badCode.IsValid);

        var validLink = updateValidator.Validate(new UpdateResourceRequestDto("Docs", "Link", null, "https://learn.microsoft.com/", 1));
        Assert.True(validLink.IsValid);
    }

    [Fact]
    public void CatalogReindexRequestValidator_RequiresApprovalId()
    {
        var validator = new CatalogReindexRequestValidator();

        var invalid = validator.Validate(new CatalogReindexRequestDto(""));
        Assert.False(invalid.IsValid);

        var valid = validator.Validate(new CatalogReindexRequestDto("APR-2026-001", "SUP-01"));
        Assert.True(valid.IsValid);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("1")]
    [InlineData("2")]
    public void CourseValidators_RejectNumericEnumStringsForAccessTier(string numericTier)
    {
        var createValidator = new CreateCourseRequestValidator();
        var updateValidator = new UpdateCourseRequestValidator();

        var createResult = createValidator.Validate(new CreateCourseRequestDto(
            Guid.NewGuid(), "Curso", null, "Descripción", "Inicial", null, null, numericTier));
        var updateResult = updateValidator.Validate(new UpdateCourseRequestDto(
            Guid.NewGuid(), "Curso", null, "Descripción", "Inicial", null, null, numericTier));

        Assert.False(createResult.IsValid);
        Assert.Contains(createResult.Errors, e => e.PropertyName == nameof(CreateCourseRequestDto.AccessTier));
        Assert.False(updateResult.IsValid);
        Assert.Contains(updateResult.Errors, e => e.PropertyName == nameof(UpdateCourseRequestDto.AccessTier));
    }

    [Theory]
    [InlineData("999")]
    [InlineData("1")]
    [InlineData("3")]
    public void ResourceValidators_RejectNumericEnumStringsForType(string numericType)
    {
        var createValidator = new CreateResourceRequestValidator();
        var updateValidator = new UpdateResourceRequestValidator();

        var createResult = createValidator.Validate(new CreateResourceRequestDto("Recurso", numericType, "Contenido", "https://example.com", 1));
        var updateResult = updateValidator.Validate(new UpdateResourceRequestDto("Recurso", numericType, "Contenido", "https://example.com", 1));

        Assert.False(createResult.IsValid);
        Assert.Contains(createResult.Errors, e => e.PropertyName == nameof(CreateResourceRequestDto.Type));
        Assert.False(updateResult.IsValid);
        Assert.Contains(updateResult.Errors, e => e.PropertyName == nameof(UpdateResourceRequestDto.Type));
    }
}
