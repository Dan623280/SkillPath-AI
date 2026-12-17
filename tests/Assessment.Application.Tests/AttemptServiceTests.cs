using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Application.Services;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;
using Moq;

namespace Assessment.Application.Tests;

public class AttemptServiceTests
{
    private readonly Mock<IEvaluationRepository> _evaluations = new();
    private readonly Mock<IAttemptRepository> _attempts = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILearningServiceClient> _learning = new();

    private AttemptService Sut() => new(_evaluations.Object, _attempts.Object, _uow.Object, _learning.Object);

    private void SetupAccess(bool allowed) =>
        _learning.Setup(l => l.GetCourseAccessAsync(TestData.CourseId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Access(allowed));

    // ---------- Cálculo automático de notas y topicsToReinforce ----------

    [Fact]
    public async Task Submit_CalculatesScoreAndTopicsToReinforce()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation(passingScore: 60);
        var q = evaluation.Questions.OrderBy(x => x.Order).ToList();
        var attempt = new Attempt
        {
            Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = user.UserId,
            AttemptNumber = 1, Evaluation = evaluation, StartedAt = DateTime.UtcNow
        };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);
        _attempts.Setup(a => a.CountAsync(evaluation.Id, user.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Correcta (Álgebra), incorrecta (Álgebra), sin responder (Geometría)
        var request = new SubmitAttemptRequest(new()
        {
            new(q[0].Id, new() { TestData.Correct(q[0]) }),
            new(q[1].Id, new() { TestData.Wrong(q[1]) })
        });

        var result = await Sut().SubmitAsync(attempt.Id, request, user);

        Assert.Equal(AttemptStatus.Submitted, result.Status);
        Assert.Equal(33.33m, result.Score);
        Assert.Equal(1m, result.EarnedPoints);
        Assert.Equal(3m, result.TotalPoints);
        Assert.False(result.Passed);
        Assert.Equal(new[] { "Álgebra", "Geometría" }, result.TopicsToReinforce);
        Assert.Equal(1, result.AttemptsRemaining);
        Assert.True(result.CanRetry);
        Assert.Equal(3, attempt.Answers.Count);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Submit_AllCorrect_PassesWithNoTopicsToReinforce()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation(passingScore: 60);
        var attempt = new Attempt { Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = user.UserId, AttemptNumber = 1, Evaluation = evaluation };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);

        var request = new SubmitAttemptRequest(evaluation.Questions
            .Select(q => new AnswerRequest(q.Id, new() { TestData.Correct(q) })).ToList());

        var result = await Sut().SubmitAsync(attempt.Id, request, user);

        Assert.Equal(100m, result.Score);
        Assert.True(result.Passed);
        Assert.Empty(result.TopicsToReinforce);
    }

    [Fact]
    public void Grader_RequiresExactSetOfCorrectOptions()
    {
        var e = TestData.PublishedEvaluation();
        var q = e.Questions.First();
        q.Options.Add(new QuestionOption { Id = Guid.NewGuid(), QuestionId = q.Id, Text = "C", IsCorrect = true, Order = 3 });
        var correctIds = q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToList();

        var partial = AttemptGrader.Grade(e, new Dictionary<Guid, List<Guid>> { [q.Id] = new() { correctIds[0] } });
        var full = AttemptGrader.Grade(e, new Dictionary<Guid, List<Guid>> { [q.Id] = correctIds });

        Assert.Equal(0m, partial.EarnedPoints);
        Assert.Equal(1m, full.EarnedPoints);
    }

    [Fact]
    public async Task Submit_RejectsOptionsFromAnotherQuestion()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation();
        var attempt = new Attempt { Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = user.UserId, AttemptNumber = 1, Evaluation = evaluation };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);
        var qs = evaluation.Questions.ToList();

        var request = new SubmitAttemptRequest(new() { new(qs[0].Id, new() { TestData.Correct(qs[1]) }) });

        await Assert.ThrowsAsync<ValidationException>(() => Sut().SubmitAsync(attempt.Id, request, user));
    }

    // ---------- Bloqueo de reintentos al superar MaxAttempts ----------

    [Fact]
    public async Task Start_WhenMaxAttemptsReached_ThrowsConflict_AndDoesNotCreateAttempt()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation(maxAttempts: 2);
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        SetupAccess(true);
        _attempts.Setup(a => a.GetInProgressAsync(evaluation.Id, user.UserId, It.IsAny<CancellationToken>())).ReturnsAsync((Attempt?)null);
        _attempts.Setup(a => a.CountAsync(evaluation.Id, user.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        await Assert.ThrowsAsync<ConflictException>(() => Sut().StartAsync(evaluation.Id, user));

        _attempts.Verify(a => a.AddAsync(It.IsAny<Attempt>(), It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Start_WithAttemptsAvailable_CreatesNextAttempt_WithoutIsCorrect()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation(maxAttempts: 3);
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        SetupAccess(true);
        _attempts.Setup(a => a.CountAsync(evaluation.Id, user.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        Attempt? added = null;
        _attempts.Setup(a => a.AddAsync(It.IsAny<Attempt>(), It.IsAny<CancellationToken>()))
            .Callback<Attempt, CancellationToken>((a, _) => added = a).Returns(Task.CompletedTask);

        var dto = await Sut().StartAsync(evaluation.Id, user);

        Assert.NotNull(added);
        Assert.Equal(user.UserId, added!.UserId);
        Assert.Equal(2, dto.AttemptNumber);
        Assert.Equal(1, dto.AttemptsRemaining);
        Assert.NotNull(dto.Questions);
        Assert.All(dto.Questions!, q => Assert.All(q.Options, o => Assert.Null(o.IsCorrect)));
    }

    [Fact]
    public async Task Start_WhenEvaluationNotPublished_ThrowsConflict()
    {
        var evaluation = TestData.PublishedEvaluation();
        evaluation.Status = EvaluationStatus.Draft;
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);

        await Assert.ThrowsAsync<ConflictException>(() => Sut().StartAsync(evaluation.Id, TestData.Student()));
    }

    // ---------- Bloqueo cuando Learning responde allowed:false ----------

    [Fact]
    public async Task Start_WhenLearningDeniesAccess_ThrowsForbidden_AndDoesNotCreateAttempt()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation();
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        SetupAccess(false);

        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().StartAsync(evaluation.Id, user));

        _attempts.Verify(a => a.AddAsync(It.IsAny<Attempt>(), It.IsAny<CancellationToken>()), Times.Never);
        // Se propaga el token del usuario hacia Learning
        _learning.Verify(l => l.GetCourseAccessAsync(TestData.CourseId, "token-alumno", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Start_WhenLearningIsDown_PropagatesServiceUnavailable()
    {
        var evaluation = TestData.PublishedEvaluation();
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        _learning.Setup(l => l.GetCourseAccessAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException("down"));

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => Sut().StartAsync(evaluation.Id, TestData.Student()));
    }

    // ---------- Aislamiento por usuario ----------

    [Fact]
    public async Task GetById_OfAnotherStudent_ThrowsNotFound()
    {
        var owner = TestData.Student();
        var intruder = TestData.Student();
        var evaluation = TestData.PublishedEvaluation();
        var attempt = new Attempt { Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = owner.UserId, Evaluation = evaluation };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);

        await Assert.ThrowsAsync<NotFoundException>(() => Sut().GetByIdAsync(attempt.Id, intruder));

        var dto = await Sut().GetByIdAsync(attempt.Id, owner);
        Assert.Equal(attempt.Id, dto.Id);
    }

    [Fact]
    public async Task Submit_OfAnotherStudentsAttempt_ThrowsNotFound_AndDoesNotSave()
    {
        var owner = TestData.Student();
        var evaluation = TestData.PublishedEvaluation();
        var attempt = new Attempt { Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = owner.UserId, Evaluation = evaluation };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Sut().SubmitAsync(attempt.Id, new SubmitAttemptRequest(new()), TestData.Student()));

        Assert.Equal(AttemptStatus.InProgress, attempt.Status);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetMine_AlwaysFiltersBySubOfAuthenticatedUser()
    {
        var user = TestData.Student();
        _attempts.Setup(a => a.ListByUserAsync(user.UserId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Attempt> { new() { Id = Guid.NewGuid(), UserId = user.UserId, StartedAt = DateTime.UtcNow } });

        var list = await Sut().GetMineAsync(null, user);

        Assert.Single(list);
        _attempts.Verify(a => a.ListByUserAsync(user.UserId, null, It.IsAny<CancellationToken>()), Times.Once);
        _attempts.Verify(a => a.ListByUserAsync(It.Is<Guid>(g => g != user.UserId), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Submit_Twice_ThrowsConflict()
    {
        var user = TestData.Student();
        var evaluation = TestData.PublishedEvaluation();
        var attempt = new Attempt
        {
            Id = Guid.NewGuid(), EvaluationId = evaluation.Id, UserId = user.UserId,
            Evaluation = evaluation, Status = AttemptStatus.Submitted
        };
        _attempts.Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attempt);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Sut().SubmitAsync(attempt.Id, new SubmitAttemptRequest(new()), user));
    }
}
