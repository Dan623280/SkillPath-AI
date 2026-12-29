using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Application.Services;
using Assessment.Domain.Entities;
using Assessment.Domain.Repositories;
using Moq;

namespace Assessment.Application.Tests;

public class ProgressServiceTests
{
    private readonly Mock<IProgressRepository> _progress = new();
    private readonly Mock<IEvaluationRepository> _evaluations = new();
    private readonly Mock<IAttemptRepository> _attempts = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILearningServiceClient> _learning = new();

    private ProgressService Sut() => new(_progress.Object, _evaluations.Object, _attempts.Object, _uow.Object, _learning.Object);

    private void SetupLearning(Guid lessonId, bool allowed)
    {
        _learning.Setup(l => l.GetLessonAsync(lessonId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LessonInfoDto(lessonId, TestData.CourseId, null));
        _learning.Setup(l => l.GetCourseAccessAsync(TestData.CourseId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Access(allowed));
    }

    // ---------- Idempotencia ----------

    [Fact]
    public async Task CompleteLesson_Twice_IsIdempotent_CreatedThenExisting()
    {
        var user = TestData.Student();
        var lessonId = Guid.NewGuid();
        SetupLearning(lessonId, allowed: true);

        LessonProgress? stored = null;
        _progress.Setup(p => p.GetLessonProgressAsync(user.UserId, lessonId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => stored);
        _progress.Setup(p => p.TryAddLessonProgressAsync(It.IsAny<LessonProgress>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LessonProgress p, CancellationToken _) => { stored = p; return true; });

        var first = await Sut().CompleteLessonAsync(lessonId, null, user);
        var second = await Sut().CompleteLessonAsync(lessonId, null, user);

        Assert.True(first.Created);                 // 201
        Assert.False(second.Created);               // 200
        Assert.Equal(first.Progress.Id, second.Progress.Id);
        Assert.Equal(first.Progress.CompletedAt, second.Progress.CompletedAt);
        _progress.Verify(p => p.TryAddLessonProgressAsync(It.IsAny<LessonProgress>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLesson_WhenConcurrentInsertWinsRace_ReturnsExisting()
    {
        var user = TestData.Student();
        var lessonId = Guid.NewGuid();
        SetupLearning(lessonId, allowed: true);
        var winner = new LessonProgress
        {
            Id = Guid.NewGuid(), UserId = user.UserId, CourseId = TestData.CourseId,
            LessonId = lessonId, CompletedAt = DateTime.UtcNow
        };
        _progress.SetupSequence(p => p.GetLessonProgressAsync(user.UserId, lessonId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LessonProgress?)null)
            .ReturnsAsync(winner);
        _progress.Setup(p => p.TryAddLessonProgressAsync(It.IsAny<LessonProgress>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false); // violación del índice único (user_id, lesson_id)

        var result = await Sut().CompleteLessonAsync(lessonId, null, user);

        Assert.False(result.Created);
        Assert.Equal(winner.Id, result.Progress.Id);
    }

    // ---------- Bloqueo con allowed:false ----------

    [Fact]
    public async Task CompleteLesson_WhenLearningDeniesAccess_ThrowsForbidden_AndStoresNothing()
    {
        var user = TestData.Student();
        var lessonId = Guid.NewGuid();
        SetupLearning(lessonId, allowed: false);

        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().CompleteLessonAsync(lessonId, null, user));

        _progress.Verify(p => p.TryAddLessonProgressAsync(It.IsAny<LessonProgress>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLesson_WhenLessonDoesNotExist_ThrowsNotFound()
    {
        _learning.Setup(l => l.GetLessonAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LessonInfoDto?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Sut().CompleteLessonAsync(Guid.NewGuid(), null, TestData.Student()));
    }

    [Fact]
    public async Task CompleteLesson_UsesSubOfAuthenticatedUser()
    {
        var user = TestData.Student();
        var lessonId = Guid.NewGuid();
        SetupLearning(lessonId, true);
        LessonProgress? added = null;
        _progress.Setup(p => p.TryAddLessonProgressAsync(It.IsAny<LessonProgress>(), It.IsAny<CancellationToken>()))
            .Callback<LessonProgress, CancellationToken>((p, _) => added = p).ReturnsAsync(true);

        await Sut().CompleteLessonAsync(lessonId, null, user);

        Assert.Equal(user.UserId, added!.UserId);
        Assert.Equal(TestData.CourseId, added.CourseId);
    }

    // ---------- Aprobación de módulo ----------

    [Fact]
    public async Task ApprovalStatus_NotApproved_WhenLessonsOrScoresMissing()
    {
        var user = TestData.Student();
        var moduleId = Guid.NewGuid();
        var lesson1 = Guid.NewGuid();
        var lesson2 = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var rule = new ModuleCompletionRule
        {
            Id = Guid.NewGuid(), ModuleId = moduleId, CourseId = TestData.CourseId,
            RequiredLessonIds = new() { lesson1, lesson2 }, RequiredEvaluationIds = new() { evaluationId }, MinimumScore = 70
        };
        _progress.Setup(p => p.GetRuleByModuleAsync(moduleId, It.IsAny<CancellationToken>())).ReturnsAsync(rule);
        _progress.Setup(p => p.ListLessonProgressAsync(user.UserId, TestData.CourseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LessonProgress> { new() { LessonId = lesson1 } });
        _attempts.Setup(a => a.GetBestScoresAsync(user.UserId, It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, decimal> { [evaluationId] = 65m });

        var status = await Sut().GetApprovalStatusAsync(moduleId, user);

        Assert.False(status.Approved);
        Assert.Equal(new[] { lesson2 }, status.PendingLessonIds);
        Assert.False(status.Evaluations.Single().Met);
        _progress.Verify(p => p.AddCompletionAsync(It.IsAny<ModuleCompletion>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApprovalStatus_Approved_RegistersCompletionOnce()
    {
        var user = TestData.Student();
        var moduleId = Guid.NewGuid();
        var lesson = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var rule = new ModuleCompletionRule
        {
            Id = Guid.NewGuid(), ModuleId = moduleId, CourseId = TestData.CourseId,
            RequiredLessonIds = new() { lesson }, RequiredEvaluationIds = new() { evaluationId }, MinimumScore = 70
        };
        _progress.Setup(p => p.GetRuleByModuleAsync(moduleId, It.IsAny<CancellationToken>())).ReturnsAsync(rule);
        _progress.Setup(p => p.ListLessonProgressAsync(user.UserId, TestData.CourseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LessonProgress> { new() { LessonId = lesson } });
        _attempts.Setup(a => a.GetBestScoresAsync(user.UserId, It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, decimal> { [evaluationId] = 90m });

        var status = await Sut().GetApprovalStatusAsync(moduleId, user);

        Assert.True(status.Approved);
        _progress.Verify(p => p.AddCompletionAsync(
            It.Is<ModuleCompletion>(c => c.UserId == user.UserId && c.ModuleId == moduleId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SetCompletionRule_ByStudent_ThrowsForbidden()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().SetCompletionRuleAsync(
            Guid.NewGuid(), new SetCompletionRuleRequest(TestData.CourseId, new() { Guid.NewGuid() }, null, 60), TestData.Student()));
    }
}
