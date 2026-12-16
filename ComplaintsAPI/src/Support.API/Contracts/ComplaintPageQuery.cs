using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Contracts;

public sealed class ComplaintPageQuery
{
    [Range(0, int.MaxValue)]
    public int Offset { get; init; }

    [Range(1, 100)]
    public int Limit { get; init; } = 20;
}
