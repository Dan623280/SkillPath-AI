using Assessment.Application.Common;
using Assessment.Application.Interfaces;
using Assessment.Domain.Entities;
using Assessment.Domain.Enums;

namespace Assessment.Application.Tests;

internal static class TestData
{
    public static readonly Guid CourseId = Guid.NewGuid();

    public static UserContext Student(Guid? id = null) => new(id ?? Guid.NewGuid(), Roles.Alumno, "token-alumno");
    public static UserContext Teacher(Guid? id = null) => new(id ?? Guid.NewGuid(), Roles.Profesor, "token-profesor");
    public static UserContext Admin(Guid? id = null) => new(id ?? Guid.NewGuid(), Roles.Administrador, "token-admin");

    /// <summary>
    /// Evaluación publicada de 3 preguntas (1 punto c/u): Álgebra, Álgebra y Geometría.
    /// Cada pregunta: opción A correcta, opción B incorrecta.
    /// </summary>
    public static Evaluation PublishedEvaluation(decimal passingScore = 60, int maxAttempts = 2)
    {
        var e = new Evaluation
        {
            Id = Guid.NewGuid(),
            CourseId = CourseId,
            Title = "Evaluación demo",
            PassingScore = passingScore,
            MaxAttempts = maxAttempts,
            Status = EvaluationStatus.Published,
            CreatedBy = Guid.NewGuid()
        };
        AddQuestion(e, "Álgebra", 1);
        AddQuestion(e, "Álgebra", 2);
        AddQuestion(e, "Geometría", 3);
        return e;
    }

    public static Question AddQuestion(Evaluation e, string topic, int order)
    {
        var q = new Question { Id = Guid.NewGuid(), EvaluationId = e.Id, Text = $"Pregunta {order}", Topic = topic, Points = 1, Order = order };
        q.Options.Add(new QuestionOption { Id = Guid.NewGuid(), QuestionId = q.Id, Text = "A", IsCorrect = true, Order = 1 });
        q.Options.Add(new QuestionOption { Id = Guid.NewGuid(), QuestionId = q.Id, Text = "B", IsCorrect = false, Order = 2 });
        e.Questions.Add(q);
        return q;
    }

    public static Guid Correct(Question q) => q.Options.Single(o => o.IsCorrect).Id;
    public static Guid Wrong(Question q) => q.Options.Single(o => !o.IsCorrect).Id;

    public static CourseAccessDto Access(bool allowed) => new(CourseId, allowed, allowed);
}
