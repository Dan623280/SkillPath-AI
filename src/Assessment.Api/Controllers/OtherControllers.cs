using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Assessment.Api.Controllers;

[Route("api")]
public class ChallengesController(IChallengeService challenges) : ApiControllerBase
{
    /// <summary>HU-20: publica un reto con objetivos, instrucciones y criterios.</summary>
    [HttpPost("challenges")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<ChallengeDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateChallengeRequest request, CancellationToken ct)
    {
        var dto = await challenges.CreateAsync(request, CurrentUser, ct);
        return Created($"/api/challenges/{dto.Id}", dto);
    }

    [HttpGet("courses/{courseId:guid}/challenges")]
    [ProducesResponseType<IReadOnlyList<ChallengeDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByCourse(Guid courseId, CancellationToken ct) =>
        Ok(await challenges.GetByCourseAsync(courseId, CurrentUser, ct));

    /// <summary>HU-20: registra una entrega (contenido y/o URL).</summary>
    [HttpPost("challenges/{id:guid}/submissions")]
    [Authorize(Roles = Roles.Alumno)]
    [ProducesResponseType<SubmissionDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Submit(Guid id, CreateSubmissionRequest request, CancellationToken ct)
    {
        var dto = await challenges.SubmitAsync(id, request, CurrentUser, ct);
        return Created($"/api/submissions/{dto.Id}", dto);
    }

    /// <summary>Entregas de un reto (Profesor/Administrador).</summary>
    [HttpGet("challenges/{id:guid}/submissions")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<IReadOnlyList<SubmissionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubmissions(Guid id, CancellationToken ct) =>
        Ok(await challenges.GetChallengeSubmissionsAsync(id, CurrentUser, ct));

    /// <summary>Entregas propias del usuario autenticado.</summary>
    [HttpGet("submissions/me")]
    [ProducesResponseType<IReadOnlyList<SubmissionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine([FromQuery] Guid? challengeId, CancellationToken ct) =>
        Ok(await challenges.GetMySubmissionsAsync(challengeId, CurrentUser, ct));

    /// <summary>HU-20: evalúa una entrega con los criterios del reto.</summary>
    [HttpPut("submissions/{id:guid}/evaluate")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<SubmissionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Evaluate(Guid id, EvaluateSubmissionRequest request, CancellationToken ct) =>
        Ok(await challenges.EvaluateAsync(id, request, CurrentUser, ct));
}

[Route("api")]
public class UnderstandingChecksController(IUnderstandingCheckService checks) : ApiControllerBase
{
    [HttpPost("understanding-checks")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<UnderstandingCheckDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateUnderstandingCheckRequest request, CancellationToken ct)
    {
        var dto = await checks.CreateAsync(request, CurrentUser, ct);
        return Created($"/api/understanding-checks/{dto.Id}", dto);
    }

    [HttpPost("understanding-checks/{id:guid}/responses")]
    [Authorize(Roles = Roles.Alumno)]
    [ProducesResponseType<UnderstandingResponseDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Respond(Guid id, CreateUnderstandingResponseRequest request, CancellationToken ct)
    {
        var dto = await checks.RespondAsync(id, request, CurrentUser, ct);
        return Created($"/api/understanding-checks/{id}/responses/{dto.Id}", dto);
    }
}

[Route("api/feedback")]
public class FeedbackController(IFeedbackService feedback) : ApiControllerBase
{
    /// <summary>Registra retroalimentación { strengths, improvements, nextSteps } (docente o Tutors con token de staff).</summary>
    [HttpPost]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<FeedbackDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateFeedbackRequest request, CancellationToken ct)
    {
        var dto = await feedback.CreateAsync(request, CurrentUser, ct);
        return Created($"/api/feedback/{dto.Id}", dto);
    }

    [HttpGet("attempts/{attemptId:guid}")]
    [ProducesResponseType<IReadOnlyList<FeedbackDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForAttempt(Guid attemptId, CancellationToken ct) =>
        Ok(await feedback.GetForAttemptAsync(attemptId, CurrentUser, ct));

    [HttpGet("submissions/{submissionId:guid}")]
    [ProducesResponseType<IReadOnlyList<FeedbackDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForSubmission(Guid submissionId, CancellationToken ct) =>
        Ok(await feedback.GetForSubmissionAsync(submissionId, CurrentUser, ct));
}

[Route("api")]
public class ProgressController(IProgressService progress) : ApiControllerBase
{
    /// <summary>
    /// Marca una lección como completada. Idempotente: 201 si se creó, 200 si ya existía.
    /// Valida acceso al curso en Learning.
    /// </summary>
    [HttpPost("progress/lessons/{id:guid}/complete")]
    [Authorize(Roles = Roles.Alumno)]
    [ProducesResponseType<LessonProgressDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<LessonProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteLesson(Guid id, [FromBody] CompleteLessonRequest? request, CancellationToken ct)
    {
        var result = await progress.CompleteLessonAsync(id, request, CurrentUser, ct);
        return result.Created
            ? Created($"/api/progress/lessons/{id}", result.Progress)
            : Ok(result.Progress);
    }

    [HttpGet("progress/me")]
    [ProducesResponseType<MyProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken ct) =>
        Ok(await progress.GetMyProgressAsync(CurrentUser, ct));

    [HttpGet("progress/courses/{courseId:guid}")]
    [ProducesResponseType<CourseProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCourse(Guid courseId, CancellationToken ct) =>
        Ok(await progress.GetCourseProgressAsync(courseId, CurrentUser, ct));

    [HttpPut("modules/{moduleId:guid}/completion-rule")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<CompletionRuleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetRule(Guid moduleId, SetCompletionRuleRequest request, CancellationToken ct) =>
        Ok(await progress.SetCompletionRuleAsync(moduleId, request, CurrentUser, ct));

    [HttpGet("modules/{moduleId:guid}/approval-status")]
    [ProducesResponseType<ApprovalStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApprovalStatus(Guid moduleId, CancellationToken ct) =>
        Ok(await progress.GetApprovalStatusAsync(moduleId, CurrentUser, ct));
}
