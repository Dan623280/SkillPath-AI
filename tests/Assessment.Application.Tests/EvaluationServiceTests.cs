using Assessment.Application.Dtos;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Assessment.Application.Services;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;
using Moq;

namespace Assessment.Application.Tests;

public class EvaluationServiceTests
{
    private readonly Mock<IEvaluationRepository> _evaluations = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILearningServiceClient> _learning = new();

    private EvaluationService Sut() => new(_evaluations.Object, _uow.Object, _learning.Object);

    [Fact]
    public async Task Create_ByStudent_ThrowsForbidden()
    {
        var request = new CreateEvaluationRequest(TestData.CourseId, null, null, "Quiz", null, null, 60, 2);
        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().CreateAsync(request, TestData.Student()));
    }

    [Fact]
    public async Task Create_ByTeacher_CreatesDraftOwnedByTeacher()
    {
        var teacher = TestData.Teacher();
        var request = new CreateEvaluationRequest(TestData.CourseId, null, null, "Quiz", null, "Álgebra", 60, 2);

        var dto = await Sut().CreateAsync(request, teacher);

        Assert.Equal(EvaluationStatus.Draft, dto.Status);
        _evaluations.Verify(e => e.AddAsync(It.Is<Evaluation>(x => x.CreatedBy == teacher.UserId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(101, 1)]
    [InlineData(60, 0)]
    public async Task Create_WithInvalidScoring_ThrowsValidation(decimal passing, int maxAttempts)
    {
        var request = new CreateEvaluationRequest(TestData.CourseId, null, null, "Quiz", null, null, passing, maxAttempts);
        await Assert.ThrowsAsync<ValidationException>(() => Sut().CreateAsync(request, TestData.Teacher()));
    }

    [Fact]
    public async Task Create_WithUnknownLesson_ThrowsNotFound()
    {
        var lessonId = Guid.NewGuid();
        _learning.Setup(l => l.GetLessonAsync(lessonId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LessonInfoDto?)null);
        var request = new CreateEvaluationRequest(TestData.CourseId, null, lessonId, "Quiz", null, null, 60, 2);

        await Assert.ThrowsAsync<NotFoundException>(() => Sut().CreateAsync(request, TestData.Teacher()));
    }

    [Fact]
    public async Task Publish_WithoutQuestions_ThrowsConflict()
    {
        var teacher = TestData.Teacher();
        var evaluation = new Evaluation { Id = Guid.NewGuid(), CourseId = TestData.CourseId, CreatedBy = teacher.UserId, Status = EvaluationStatus.Draft };
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Sut().UpdateStatusAsync(evaluation.Id, new UpdateEvaluationStatusRequest(EvaluationStatus.Published), teacher));
    }

    [Fact]
    public async Task Publish_ByAnotherTeacher_ThrowsForbidden_ButAdminCan()
    {
        var evaluation = TestData.PublishedEvaluation();
        evaluation.Status = EvaluationStatus.Draft;
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        var request = new UpdateEvaluationStatusRequest(EvaluationStatus.Published);

        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().UpdateStatusAsync(evaluation.Id, request, TestData.Teacher()));
        var dto = await Sut().UpdateStatusAsync(evaluation.Id, request, TestData.Admin());

        Assert.Equal(EvaluationStatus.Published, dto.Status);
    }

    [Fact]
    public async Task AddQuestion_ToPublishedEvaluation_ThrowsConflict()
    {
        var teacher = TestData.Teacher();
        var evaluation = TestData.PublishedEvaluation();
        evaluation.CreatedBy = teacher.UserId;
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        var request = new CreateQuestionRequest("¿?", null, 1, new() { new("a", true), new("b", false) });

        await Assert.ThrowsAsync<ConflictException>(() => Sut().AddQuestionAsync(evaluation.Id, request, teacher));
    }

    [Fact]
    public async Task AddQuestion_WithoutCorrectOption_ThrowsValidation()
    {
        var teacher = TestData.Teacher();
        var evaluation = new Evaluation { Id = Guid.NewGuid(), CreatedBy = teacher.UserId, Status = EvaluationStatus.Draft };
        _evaluations.Setup(e => e.GetByIdAsync(evaluation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(evaluation);
        var request = new CreateQuestionRequest("¿?", null, 1, new() { new("a", false), new("b", false) });

        await Assert.ThrowsAsync<ValidationException>(() => Sut().AddQuestionAsync(evaluation.Id, request, teacher));
    }

    [Fact]
    public async Task GetByCourse_ForStudent_HidesIsCorrect_AndRequiresAccess()
    {
        var evaluation = TestData.PublishedEvaluation();
        _learning.Setup(l => l.GetCourseAccessAsync(TestData.CourseId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Access(true));
        _evaluations.Setup(e => e.ListByCourseAsync(TestData.CourseId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Evaluation> { evaluation });

        var list = await Sut().GetByCourseAsync(TestData.CourseId, TestData.Student());

        Assert.All(list.SelectMany(e => e.Questions).SelectMany(q => q.Options), o => Assert.Null(o.IsCorrect));
    }

    [Fact]
    public async Task GetByCourse_ForTeacher_ShowsIsCorrect_AndAllStatuses()
    {
        var evaluation = TestData.PublishedEvaluation();
        _evaluations.Setup(e => e.ListByCourseAsync(TestData.CourseId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Evaluation> { evaluation });

        var list = await Sut().GetByCourseAsync(TestData.CourseId, TestData.Teacher());

        Assert.Contains(list.SelectMany(e => e.Questions).SelectMany(q => q.Options), o => o.IsCorrect == true);
        _learning.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetByCourse_ForStudentWithoutAccess_ThrowsForbidden()
    {
        _learning.Setup(l => l.GetCourseAccessAsync(TestData.CourseId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Access(false));

        await Assert.ThrowsAsync<ForbiddenException>(() => Sut().GetByCourseAsync(TestData.CourseId, TestData.Student()));
    }
}
