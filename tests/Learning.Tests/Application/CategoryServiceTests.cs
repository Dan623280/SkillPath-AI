using Learning.Application.Services;
using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Moq;

namespace Learning.Tests.Application;

public sealed class CategoryServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 18, 14, 0, 0, DateTimeKind.Utc);
    private readonly Mock<ICategoryRepository> _categoryRepo = new();

    [Fact]
    public async Task GetActiveCategories_ReturnsMappedDtos()
    {
        var service = new CategoryService(_categoryRepo.Object);
        var cat = Category.Create("Programación", "programacion", "Cursos de código", "</>", NowUtc);
        _categoryRepo.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync([cat]);

        var result = await service.GetActiveCategoriesAsync();

        Assert.Single(result);
        Assert.Equal("programacion", result[0].Slug);
    }
}
