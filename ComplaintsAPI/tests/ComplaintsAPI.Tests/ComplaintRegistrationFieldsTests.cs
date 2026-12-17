using ComplaintsAPI.Application.Complaints;
using ComplaintsAPI.Domain.Complaints;
using ComplaintsAPI.Infrastructure.Complaints;

namespace ComplaintsAPI.Tests;

public sealed class ComplaintRegistrationFieldsTests
{
    private readonly InMemoryComplaintStore repository = new();
    private readonly Guid authorId = Guid.NewGuid();

    [Fact]
    public async Task RegistersBothFieldsTrimmedAndStartsWithAReceipt()
    {
        var result = await RegisterAsync("  Curso no visible  ", "  Catálogo de cursos  ");
        var complaint = Assert.IsType<Complaint>(result.Complaint);
        Assert.NotEqual(Guid.Empty, complaint.Id);
        Assert.Equal(ComplaintStatuses.Received, complaint.Status);
        Assert.Equal(TimeSpan.Zero, complaint.CreatedAt.Offset);
        var saved = await repository.FindAsync(complaint.Id, authorId, CancellationToken.None);
        Assert.Equal("Curso no visible", saved!.Title);
        Assert.Equal("Catálogo de cursos", saved.AffectedFunctionality);
        Assert.Equal(ComplaintStatuses.Received,
            Assert.Single(await repository.ReadHistoryAsync(complaint.Id, CancellationToken.None)).EventType);
    }

    [Theory]
    [InlineData(true, 0, "title")]
    [InlineData(true, 121, "title")]
    [InlineData(false, 0, "affectedFunctionality")]
    [InlineData(false, 121, "affectedFunctionality")]
    public async Task RejectsInvalidFieldsBeforeSaving(bool isTitle, int length, string field)
    {
        var invalid = length == 0 ? "  " : new string('x', length);
        var result = await RegisterAsync(isTitle ? invalid : "Curso ausente",
            isTitle ? "Catálogo" : invalid);
        Assert.Null(result.Complaint);
        Assert.Contains(field, result.Errors.Keys);
        Assert.Empty(await repository.ListAsync(authorId, 0, 20, null, CancellationToken.None));
    }

    private Task<RegisterComplaintResult> RegisterAsync(string title, string functionality) =>
        new RegisterComplaint(repository).ExecuteAsync(authorId, "Queja", title,
            "El curso publicado no aparece en el catálogo.", functionality, null, CancellationToken.None);
}
