using Overmind.Core;
using Shouldly;
using Xunit;

namespace Overmind.Core.Tests.Entities;

public class PlanningEpicTests
{
    private static readonly Guid ProjectId = Guid.NewGuid();

    [Fact]
    public void Create_SetsDefaultsAndTrimsName()
    {
        var before = DateTime.UtcNow;

        var epic = PlanningEpic.Create(ProjectId, "  Platform  ", "  shared foundation  ");

        epic.Id.ShouldNotBe(Guid.Empty);
        epic.ProjectId.ShouldBe(ProjectId);
        epic.Name.ShouldBe("Platform");
        epic.Description.ShouldBe("shared foundation");
        epic.Archived.ShouldBeFalse();
        epic.CreatedAt.ShouldBeGreaterThanOrEqualTo(before);
        epic.UpdatedAt.ShouldBe(epic.CreatedAt);
    }

    [Fact]
    public void Create_BlankDescription_StoredAsNull()
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform", "   ");

        epic.Description.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Create_BlankName_Throws(string? name)
    {
        Should.Throw<ArgumentException>(() => PlanningEpic.Create(ProjectId, name!, "desc"));
    }

    [Fact]
    public void Update_RewritesNameDescriptionAndTimestamp()
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform", "old description");
        var createdAt = epic.CreatedAt;

        epic.Update("  Mobile  ", null);

        epic.Name.ShouldBe("Mobile");
        epic.Description.ShouldBeNull();
        epic.CreatedAt.ShouldBe(createdAt);
        epic.UpdatedAt.ShouldBeGreaterThanOrEqualTo(createdAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Update_BlankName_Throws(string? name)
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform", null);

        Should.Throw<ArgumentException>(() => epic.Update(name!, "desc"));
    }

    [Fact]
    public void Archive_FlagsAndTouchesTimestamp_UnarchiveClearsIt()
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform", null);
        var createdAt = epic.CreatedAt;

        epic.Archive();

        epic.Archived.ShouldBeTrue();
        epic.UpdatedAt.ShouldBeGreaterThanOrEqualTo(createdAt);

        epic.Unarchive();

        epic.Archived.ShouldBeFalse();
        epic.UpdatedAt.ShouldBeGreaterThanOrEqualTo(createdAt);
    }
}
