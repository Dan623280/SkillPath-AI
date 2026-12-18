namespace Learning.Application.DTOs;

public sealed record CategoryResponseDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string? Icon,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);
