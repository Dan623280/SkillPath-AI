using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Learning.Domain.Common;
using Learning.Domain.Exceptions;

namespace Learning.Domain.ValueObjects;

public sealed partial class Slug : ValueObject
{
    public string Value { get; }

    private Slug(string value)
    {
        Value = value;
    }

    public static Slug Create(string input, string propertyName = nameof(Slug))
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new InvalidDomainValueException(propertyName, "Slug cannot be empty.");

        var normalized = RemoveDiacritics(input.Trim().ToLowerInvariant());
        normalized = NonAlphaNumericRegex().Replace(normalized, "-");
        normalized = ConsecutiveHyphensRegex().Replace(normalized, "-").Trim('-');

        if (normalized.Length < 2 || normalized.Length > 140)
            throw new InvalidDomainValueException(propertyName, "Slug must normalize to between 2 and 140 alphanumeric characters.");

        return new Slug(normalized);
    }

    private static string RemoveDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"[^a-z0-9]+", RegexOptions.Compiled)]
    private static partial Regex NonAlphaNumericRegex();

    [GeneratedRegex(@"-{2,}", RegexOptions.Compiled)]
    private static partial Regex ConsecutiveHyphensRegex();

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
