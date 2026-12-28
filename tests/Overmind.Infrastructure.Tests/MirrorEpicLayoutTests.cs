using Overmind.Core;
using Overmind.Infrastructure.Planning;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public sealed class MirrorEpicLayoutTests
{
    private static readonly Guid ProjectId = Guid.NewGuid();

    [Fact]
    public void Build_WithoutEpics_RendersFlatLayout()
    {
        var feature = Feature("006-demo");

        var layout = MirrorEpicLayout.Build([], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/006-demo");
        layout.EpicName(feature).ShouldBeNull();
    }

    [Fact]
    public void Build_WithoutFeatures_RendersFlatLayout()
    {
        var layout = MirrorEpicLayout.Build([PlanningEpic.Create(ProjectId, "Platform", null)], []);

        layout.ShouldBeSameAs(MirrorEpicLayout.Flat);
    }

    [Fact]
    public void Build_AssignedFeature_GroupsUnderEpicSlugAndCarriesName()
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform Core", null);
        var feature = Feature("007-alpha");
        feature.SetEpic(epic.Id);

        var layout = MirrorEpicLayout.Build([epic], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/platform-core/007-alpha");
        layout.EpicName(feature).ShouldBe("Platform Core");
    }

    [Fact]
    public void Build_UnassignedFeatureWhileEpicsExist_GroupsUnderUnassigned()
    {
        var epic = PlanningEpic.Create(ProjectId, "Platform", null);
        var feature = Feature("008-beta");

        var layout = MirrorEpicLayout.Build([epic], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/unassigned/008-beta");
        layout.EpicName(feature).ShouldBeNull();
    }

    [Fact]
    public void Build_FeatureOfArchivedEpic_LandsInUnassignedAndKeepsTheName()
    {
        var epic = PlanningEpic.Create(ProjectId, "Vault", null);
        epic.Archive();
        var feature = Feature("009-gamma");
        feature.SetEpic(epic.Id);

        var layout = MirrorEpicLayout.Build([epic], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/unassigned/009-gamma");
        layout.EpicName(feature).ShouldBe("Vault");
    }

    [Fact]
    public void Build_IdenticalEpicNames_SuffixEveryCollidingGroupWithTheEpicId()
    {
        var first = PlanningEpic.Create(ProjectId, "Auth Flow", null);
        var second = PlanningEpic.Create(ProjectId, "auth-flow", null);
        var firstFeature = Feature("010-a");
        firstFeature.SetEpic(first.Id);
        var secondFeature = Feature("011-b");
        secondFeature.SetEpic(second.Id);

        var layout = MirrorEpicLayout.Build([first, second], [firstFeature, secondFeature]);

        var firstDirectory = layout.FeatureDirectory(firstFeature);
        var secondDirectory = layout.FeatureDirectory(secondFeature);
        firstDirectory.ShouldBe($"BACKLOG/auth-flow-{first.Id.ToString("N")[..8]}/010-a");
        secondDirectory.ShouldBe($"BACKLOG/auth-flow-{second.Id.ToString("N")[..8]}/011-b");
    }

    [Fact]
    public void Build_EpicNamedUnassigned_YieldsTheGroupDirectoryToUnassignedFeatures()
    {
        var epic = PlanningEpic.Create(ProjectId, "unassigned", null);
        var epicFeature = Feature("012-c");
        epicFeature.SetEpic(epic.Id);
        var freeFeature = Feature("013-d");

        var layout = MirrorEpicLayout.Build([epic], [epicFeature, freeFeature]);

        layout.FeatureDirectory(epicFeature).ShouldBe($"BACKLOG/unassigned-{epic.Id.ToString("N")[..8]}/012-c");
        layout.FeatureDirectory(freeFeature).ShouldBe("BACKLOG/unassigned/013-d");
    }

    [Fact]
    public void Build_UnsluggableEpicName_FallsBackToEpicDirectory()
    {
        var epic = PlanningEpic.Create(ProjectId, "!!!", null);
        var feature = Feature("014-e");
        feature.SetEpic(epic.Id);

        var layout = MirrorEpicLayout.Build([epic], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/epic/014-e");
    }

    [Fact]
    public void Build_DanglingEpicReference_TreatsFeatureAsUnassigned()
    {
        var feature = Feature("015-f");
        feature.SetEpic(Guid.NewGuid());

        var layout = MirrorEpicLayout.Build([PlanningEpic.Create(ProjectId, "Platform", null)], [feature]);

        layout.FeatureDirectory(feature).ShouldBe("BACKLOG/unassigned/015-f");
        layout.EpicName(feature).ShouldBeNull();
    }

    private static PlanningFeature Feature(string slug) =>
        PlanningFeature.Create(ProjectId, slug, slug, "body");
}
