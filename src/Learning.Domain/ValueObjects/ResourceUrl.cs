using Learning.Domain.Common;
using Learning.Domain.Exceptions;

namespace Learning.Domain.ValueObjects;

public sealed class ResourceUrl : ValueObject
{
    public string Value { get; }

    private ResourceUrl(string value)
    {
        Value = value;
    }

    public static ResourceUrl Create(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            throw new InvalidDomainValueException(nameof(ResourceUrl), "Resource URL cannot be empty.");

        var trimmed = rawUrl.Trim();
        if (trimmed.Length > 1000)
            throw new InvalidDomainValueException(nameof(ResourceUrl), "Resource URL cannot exceed 1000 characters.");

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidDomainValueException(nameof(ResourceUrl), "Resource URL must be a valid absolute HTTP or HTTPS URL.");
        }

        return new ResourceUrl(uri.AbsoluteUri);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
