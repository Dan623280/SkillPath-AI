using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public interface IUnderstandingCheckService
{
    Task<UnderstandingCheckDto> CreateAsync(CreateUnderstandingCheckRequest request, UserContext user, CancellationToken ct = default);
    Task<UnderstandingResponseDto> RespondAsync(Guid checkId, CreateUnderstandingResponseRequest request, UserContext user, CancellationToken ct = default);
}

public sealed class UnderstandingCheckService(
    IUnderstandingCheckRepository checks,
    IUnitOfWork uow,
    ILearningServiceClient learning) : IUnderstandingCheckService
{
    public async Task<UnderstandingCheckDto> CreateAsync(CreateUnderstandingCheckRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        if (r.CourseId == Guid.Empty) throw new ValidationException("El campo 'courseId' es obligatorio.");
        var prompt = Guard.Required(r.Prompt, "prompt", 4000);
        if (r.LessonId.HasValue)
            await Guard.EnsureLessonExistsAsync(learning, r.LessonId.Value, user, ct);

        var check = new UnderstandingCheck
        {
            Id = Guid.NewGuid(),
            CourseId = r.CourseId,
            ModuleId = r.ModuleId,
            LessonId = r.LessonId,
            Prompt = prompt,
            CreatedBy = user.UserId,
            CreatedAt = DateTime.UtcNow
        };
        await checks.AddAsync(check, ct);
        await uow.SaveChangesAsync(ct);
        return new UnderstandingCheckDto(check.Id, check.CourseId, check.ModuleId, check.LessonId, check.Prompt, check.CreatedAt);
    }

    public async Task<UnderstandingResponseDto> RespondAsync(Guid checkId, CreateUnderstandingResponseRequest r, UserContext user, CancellationToken ct = default)
    {
        if (!user.IsStudent)
            throw new ForbiddenException("Solo un Alumno puede responder una evaluación de comprensión.");
        var check = await checks.GetByIdAsync(checkId, ct)
            ?? throw new NotFoundException("La evaluación de comprensión no existe.");
        var text = Guard.Required(r.ResponseText, "responseText", 10000);
        if (r.Confidence is < 1 or > 5)
            throw new ValidationException("'confidence' debe estar entre 1 y 5.");

        await Guard.EnsureCourseAccessAsync(learning, check.CourseId, user, ct);

        var response = new UnderstandingCheckResponse
        {
            Id = Guid.NewGuid(),
            UnderstandingCheckId = check.Id,
            UserId = user.UserId,
            ResponseText = text,
            Confidence = r.Confidence,
            SubmittedAt = DateTime.UtcNow
        };
        await checks.AddResponseAsync(response, ct);
        await uow.SaveChangesAsync(ct);
        return new UnderstandingResponseDto(response.Id, response.UnderstandingCheckId, response.ResponseText, response.Confidence, response.SubmittedAt);
    }
}
