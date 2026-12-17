using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;

namespace Assessment.Application.Services;

public interface IEvaluationService
{
    Task<EvaluationDto> CreateAsync(CreateEvaluationRequest request, UserContext user, CancellationToken ct = default);
    Task<QuestionDto> AddQuestionAsync(Guid evaluationId, CreateQuestionRequest request, UserContext user, CancellationToken ct = default);
    Task<EvaluationDto> UpdateStatusAsync(Guid evaluationId, UpdateEvaluationStatusRequest request, UserContext user, CancellationToken ct = default);
    Task<IReadOnlyList<EvaluationDto>> GetByCourseAsync(Guid courseId, UserContext user, CancellationToken ct = default);
}

public sealed class EvaluationService(
    IEvaluationRepository evaluations,
    IUnitOfWork uow,
    ILearningServiceClient learning) : IEvaluationService
{
    public async Task<EvaluationDto> CreateAsync(CreateEvaluationRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        if (r.CourseId == Guid.Empty) throw new ValidationException("El campo 'courseId' es obligatorio.");
        var title = Guard.Required(r.Title, "title", 200);
        Guard.ScoreRange(r.PassingScore, "passingScore");
        if (r.MaxAttempts < 1) throw new ValidationException("'maxAttempts' debe ser al menos 1.");
        if (r.LessonId.HasValue)
            await Guard.EnsureLessonExistsAsync(learning, r.LessonId.Value, user, ct);

        var now = DateTime.UtcNow;
        var evaluation = new Evaluation
        {
            Id = Guid.NewGuid(),
            CourseId = r.CourseId,
            ModuleId = r.ModuleId,
            LessonId = r.LessonId,
            Title = title,
            Description = r.Description?.Trim(),
            Topic = r.Topic?.Trim(),
            PassingScore = r.PassingScore,
            MaxAttempts = r.MaxAttempts,
            Status = EvaluationStatus.Draft,
            CreatedBy = user.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        await evaluations.AddAsync(evaluation, ct);
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(evaluation, revealCorrect: true);
    }

    public async Task<QuestionDto> AddQuestionAsync(Guid evaluationId, CreateQuestionRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        var evaluation = await evaluations.GetByIdAsync(evaluationId, ct)
            ?? throw new NotFoundException("La evaluación no existe.");
        Guard.RequireOwnerOrAdmin(evaluation.CreatedBy, user);
        if (evaluation.Status != EvaluationStatus.Draft)
            throw new ConflictException("Solo se pueden agregar preguntas a evaluaciones en estado Draft.");

        var text = Guard.Required(r.Text, "text", 2000);
        if (r.Points <= 0) throw new ValidationException("'points' debe ser mayor que 0.");
        var options = r.Options ?? new();
        if (options.Count < 2) throw new ValidationException("La pregunta debe tener al menos 2 opciones.");
        if (!options.Any(o => o.IsCorrect)) throw new ValidationException("La pregunta debe tener al menos una opción correcta.");

        var question = new Question
        {
            Id = Guid.NewGuid(),
            EvaluationId = evaluation.Id,
            Text = text,
            Topic = r.Topic?.Trim(),
            Points = r.Points,
            Order = evaluation.Questions.Count == 0 ? 1 : evaluation.Questions.Max(q => q.Order) + 1
        };
        var order = 1;
        foreach (var o in options)
        {
            question.Options.Add(new QuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionId = question.Id,
                Text = Guard.Required(o.Text, "options.text", 1000),
                IsCorrect = o.IsCorrect,
                Order = order++
            });
        }

        await evaluations.AddQuestionAsync(question, ct);
        evaluation.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(question, revealCorrect: true);
    }

    public async Task<EvaluationDto> UpdateStatusAsync(Guid evaluationId, UpdateEvaluationStatusRequest r, UserContext user, CancellationToken ct = default)
    {
        Guard.RequireStaff(user);
        var evaluation = await evaluations.GetByIdAsync(evaluationId, ct)
            ?? throw new NotFoundException("La evaluación no existe.");
        Guard.RequireOwnerOrAdmin(evaluation.CreatedBy, user);
        if (!Enum.IsDefined(r.Status)) throw new ValidationException("Estado inválido.");

        if (evaluation.Status == r.Status)
            return Mapper.ToDto(evaluation, true);

        var allowed = (evaluation.Status, r.Status) switch
        {
            (EvaluationStatus.Draft, EvaluationStatus.Published) => true,
            (EvaluationStatus.Draft, EvaluationStatus.Archived) => true,
            (EvaluationStatus.Published, EvaluationStatus.Archived) => true,
            _ => false
        };
        if (!allowed)
            throw new ConflictException($"Transición no permitida: {evaluation.Status} -> {r.Status}.");

        if (r.Status == EvaluationStatus.Published)
        {
            if (evaluation.Questions.Count == 0)
                throw new ConflictException("No se puede publicar una evaluación sin preguntas.");
            if (evaluation.Questions.Any(q => !q.Options.Any(o => o.IsCorrect)))
                throw new ConflictException("Todas las preguntas deben tener al menos una opción correcta.");
        }

        evaluation.Status = r.Status;
        evaluation.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Mapper.ToDto(evaluation, true);
    }

    public async Task<IReadOnlyList<EvaluationDto>> GetByCourseAsync(Guid courseId, UserContext user, CancellationToken ct = default)
    {
        if (user.IsStaff)
        {
            var all = await evaluations.ListByCourseAsync(courseId, onlyPublished: false, ct);
            return all.Select(e => Mapper.ToDto(e, true)).ToList();
        }

        await Guard.EnsureCourseAccessAsync(learning, courseId, user, ct);
        var published = await evaluations.ListByCourseAsync(courseId, onlyPublished: true, ct);
        // Alumno: nunca se expone IsCorrect.
        return published.Select(e => Mapper.ToDto(e, false)).ToList();
    }
}
