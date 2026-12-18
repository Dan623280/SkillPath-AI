using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Tests.Domain;

public sealed class ValueObjectTests
{
    [Theory]
    [InlineData("Lógica de Programación y Algoritmos", "logica-de-programacion-y-algoritmos")]
    [InlineData("  C# & .NET 10   Clean Architecture! ", "c-net-10-clean-architecture")]
    [InlineData("Ingeniería de Prompts (IA)", "ingenieria-de-prompts-ia")]
    public void Slug_Create_NormalizesDiacriticsAndPunctuation(string raw, string expected)
    {
        var slug = Slug.Create(raw);
        Assert.Equal(expected, slug.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    [InlineData("!!!")]
    public void Slug_Create_InvalidInput_ThrowsInvalidDomainValueException(string raw)
    {
        Assert.Throws<InvalidDomainValueException>(() => Slug.Create(raw));
    }

    [Fact]
    public void Slug_StructuralEquality_WorksByValue()
    {
        var a = Slug.Create("Programación");
        var b = Slug.Create("programacion");

        Assert.Equal(a, b);
        Assert.True(a == b);
    }

    [Theory]
    [InlineData("https://learn.microsoft.com/dotnet/")]
    [InlineData("http://localhost:5003/swagger")]
    public void ResourceUrl_Create_AcceptsValidHttpAndHttpsUrls(string url)
    {
        var vo = ResourceUrl.Create(url);
        Assert.StartsWith("http", vo.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file.txt")]
    [InlineData("/relative/path")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    public void ResourceUrl_Create_RejectsInvalidOrUnsafeSchemes(string raw)
    {
        Assert.Throws<InvalidDomainValueException>(() => ResourceUrl.Create(raw));
    }

    [Fact]
    public void ModuleMethodologyTemplate_CompleteTemplate_ReportsZeroMissingFields()
    {
        var template = ModuleMethodologyTemplate.Create(
            "Objetivo",
            "Teoría",
            "Guía de dudas",
            "Explicación propia",
            "Reto práctico",
            "Rúbrica",
            "Retroalimentación",
            "Criterio de avance");

        Assert.True(template.IsComplete());
        Assert.Empty(template.GetMissingRequiredFields());
    }

    [Fact]
    public void ModuleMethodologyTemplate_MissingFields_ListsExactMissingProperties()
    {
        var template = ModuleMethodologyTemplate.Create(
            "Objetivo",
            "Teoría",
            "",
            "Explicación propia",
            null,
            "Rúbrica",
            "Retroalimentación",
            "");

        Assert.False(template.IsComplete());
        var missing = template.GetMissingRequiredFields();
        Assert.Contains(nameof(ModuleMethodologyTemplate.DoubtsGuidance), missing);
        Assert.Contains(nameof(ModuleMethodologyTemplate.ChallengeStatement), missing);
        Assert.Contains(nameof(ModuleMethodologyTemplate.AdvancementCriteria), missing);
        Assert.Equal(3, missing.Count);
    }
}
