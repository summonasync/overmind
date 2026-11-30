using Shouldly;
using Xunit;

namespace Overmind.Core.Tests.Entities;

public class EstimateChangeNoteTests
{
    [Theory]
    [InlineData("no estimate", "8h · S · crud", "Rex (claude)", "estimate set: 8h · S · crud by Rex (claude)")]
    [InlineData("8h · S · crud", "16h · M · crud", "Rex (claude)", "estimate updated: 8h · S · crud → 16h · M · crud by Rex (claude)")]
    [InlineData("40h · M · integration", "no estimate", "human (ui)", "estimate cleared (was 40h · M · integration) by human (ui)")]
    [InlineData("M", "M", "Rex (claude)", "estimate updated: M → M by Rex (claude)")]
    public void For_Shapes_RecordsOldToNewWithTheAuthor(string from, string to, string estimatedBy, string expected)
    {
        var note = EstimateChangeNote.For(from, to, estimatedBy);

        note.ShouldBe(expected);
        note.ShouldNotContain("\n");
    }
}
