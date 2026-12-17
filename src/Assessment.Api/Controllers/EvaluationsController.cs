using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Assessment.Api.Controllers;

[Route("api")]
public class EvaluationsController(IEvaluationService evaluations, IAttemptService attempts) : ApiControllerBase
{
    /// <summary>HU-17: crea una evaluación en estado Draft.</summary>
    [HttpPost("evaluations")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<EvaluationDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateEvaluationRequest request, CancellationToken ct)
    {
        var dto = await evaluations.CreateAsync(request, CurrentUser, ct);
        return Created($"/api/evaluations/{dto.Id}", dto);
    }

    /// <summary>HU-17: cambia el estado (Draft, Published, Archived).</summary>
    [HttpPut("evaluations/{id:guid}/status")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<EvaluationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(Guid id, UpdateEvaluationStatusRequest request, CancellationToken ct) =>
        Ok(await evaluations.UpdateStatusAsync(id, request, CurrentUser, ct));

    /// <summary>HU-17: agrega una pregunta con sus opciones.</summary>
    [HttpPost("evaluations/{id:guid}/questions")]
    [Authorize(Roles = StaffRoles)]
    [ProducesResponseType<QuestionDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddQuestion(Guid id, CreateQuestionRequest request, CancellationToken ct)
    {
        var dto = await evaluations.AddQuestionAsync(id, request, CurrentUser, ct);
        return Created($"/api/evaluations/{id}/questions/{dto.Id}", dto);
    }

    /// <summary>Lista evaluaciones de un curso (Alumno: solo publicadas y sin IsCorrect).</summary>
    [HttpGet("courses/{courseId:guid}/evaluations")]
    [ProducesResponseType<IReadOnlyList<EvaluationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByCourse(Guid courseId, CancellationToken ct) =>
        Ok(await evaluations.GetByCourseAsync(courseId, CurrentUser, ct));

    /// <summary>HU-18: inicia (o retoma) un intento. Valida acceso al curso en Learning y MaxAttempts.</summary>
    [HttpPost("evaluations/{id:guid}/attempts")]
    [Authorize(Roles = Roles.Alumno)]
    [ProducesResponseType<AttemptDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> StartAttempt(Guid id, CancellationToken ct)
    {
        var dto = await attempts.StartAsync(id, CurrentUser, ct);
        return Created($"/api/attempts/{dto.Id}", dto);
    }
}

[Route("api/attempts")]
public class AttemptsController(IAttemptService attempts) : ApiControllerBase
{
    /// <summary>HU-18: envía respuestas y obtiene resultado automático.</summary>
    [HttpPost("{attemptId:guid}/submit")]
    [Authorize(Roles = Roles.Alumno)]
    [ProducesResponseType<AttemptDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(Guid attemptId, SubmitAttemptRequest request, CancellationToken ct) =>
        Ok(await attempts.SubmitAsync(attemptId, request, CurrentUser, ct));

    /// <summary>HU-19: historial de intentos propios.</summary>
    [HttpGet("me")]
    [ProducesResponseType<IReadOnlyList<AttemptSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine([FromQuery] Guid? evaluationId, CancellationToken ct) =>
        Ok(await attempts.GetMineAsync(evaluationId, CurrentUser, ct));

    /// <summary>HU-19: resultado detallado de un intento propio (404 si pertenece a otro usuario).</summary>
    [HttpGet("{attemptId:guid}")]
    [ProducesResponseType<AttemptDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid attemptId, CancellationToken ct) =>
        Ok(await attempts.GetByIdAsync(attemptId, CurrentUser, ct));
}
