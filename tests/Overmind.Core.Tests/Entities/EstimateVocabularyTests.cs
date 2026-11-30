using Shouldly;
using Xunit;

namespace Overmind.Core.Tests.Entities;

public class EstimateVocabularyTests
{
    [Theory]
    [InlineData("xs", "XS")]
    [InlineData(" XS ", "XS")]
    [InlineData("S", "S")]
    [InlineData("m", "M")]
    [InlineData(" XL ", "XL")]
    [InlineData("xL", "XL")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizeSize_ClosedSet_CanonicalToUpperCase(string? input, string? expected) =>
        EstimateVocabulary.NormalizeSize(input).ShouldBe(expected);

    [Theory]
    [InlineData("XXL")]
    [InlineData("XXXL")]
    [InlineData("xxl")]
    [InlineData("Large")]
    [InlineData("medium")]
    [InlineData("S/M")]
    [InlineData("XSS")]
    public void NormalizeSize_UnknownValue_RefusesNamingTheAllowedSet(string input)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.NormalizeSize(input));

        ex.Kind.ShouldBe(PlanningFailureKind.InvalidInput);
        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimateSize);
        ex.Message.ShouldContain("XS, S, M, L, XL");
    }

    [Theory]
    [InlineData("XXL")]
    [InlineData("xxxl")]
    public void NormalizeSize_AboveXl_RefusesTheSplitRuleInsteadOfInventingASize(string input)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.NormalizeSize(input));

        ex.Fix!.ShouldContain("split into several rows");
        ex.Fix!.ShouldContain("no XXL");
    }

    [Theory]
    [InlineData("crud")]
    [InlineData("CRUD")]
    [InlineData(" ui-std ", "ui-std")]
    [InlineData("UI-CUSTOM", "ui-custom")]
    [InlineData("integration")]
    [InlineData("Domain", "domain")]
    [InlineData("migration")]
    [InlineData("INFRA", "infra")]
    [InlineData("security")]
    [InlineData("ba-workshop")]
    [InlineData("ba-docs")]
    [InlineData("qa-design")]
    [InlineData("qa-auto")]
    [InlineData("qa-manual")]
    [InlineData("qa-regression")]
    [InlineData("pm")]
    public void NormalizeBucket_AugurKeys_AcceptedCaseInsensitively(string input, string? expected = null) =>
        EstimateVocabulary.NormalizeBucket(input).ShouldBe(expected ?? input.ToLowerInvariant());

    [Theory]
    [InlineData("ui_std")]
    [InlineData("backend")]
    [InlineData("devops")]
    [InlineData("qa")]
    [InlineData("ba")]
    [InlineData("ui std")]
    public void NormalizeBucket_UnknownKey_RefusesNamingTheAllowedSet(string input)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.NormalizeBucket(input));

        ex.Kind.ShouldBe(PlanningFailureKind.InvalidInput);
        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimateBucket);
        ex.Message.ShouldContain("crud, ui-std, ui-custom, integration, domain, migration, infra, security, " +
                                 "ba-workshop, ba-docs, qa-design, qa-auto, qa-manual, qa-regression, pm");
        ex.Fix.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.5)]
    [InlineData(8.0)]
    [InlineData(8.5)]
    [InlineData(100000.0)]
    public void ValidateHours_InsideTheRange_PassesThroughUnchanged(double? hours) =>
        EstimateVocabulary.ValidateHours(hours).ShouldBe(hours);

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(100000.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ValidateHours_OutsideTheRange_Refuses(double hours)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.ValidateHours(hours));

        ex.Kind.ShouldBe(PlanningFailureKind.InvalidInput);
        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimateHours);
        ex.Message.ShouldContain("more than 0 and at most 100000");
    }

    [Theory]
    [InlineData(8.25)]
    [InlineData(40.12)]
    [InlineData(0.333)]
    public void ValidateHours_FalsePrecision_RefusesAsNotAMeasurement(double hours)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.ValidateHours(hours));

        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimateHours);
        ex.Message.ShouldContain("an estimate is not a measurement");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeEstimatedBy_BlankAuthor_RefusesBecauseProvenanceIsNotOptional(string? estimatedBy)
    {
        var ex = Should.Throw<PlanningException>(() => EstimateVocabulary.NormalizeEstimatedBy(estimatedBy));

        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimatedBy);
        ex.Message.ShouldContain("author is required");
    }

    [Fact]
    public void NormalizeEstimatedBy_PaddedAuthor_TrimmedToStorageShape() =>
        EstimateVocabulary.NormalizeEstimatedBy("  Rex (claude)  ").ShouldBe("Rex (claude)");

    [Fact]
    public void NormalizeEstimatedBy_AboveCap_RefusesNamingTheCap()
    {
        var ex = Should.Throw<PlanningException>(
            () => EstimateVocabulary.NormalizeEstimatedBy(new string('a', EstimateVocabulary.MaxEstimatedByLength + 1)));

        ex.Code.ShouldBe(PlanningFailureCode.InvalidEstimatedBy);
        ex.Message.ShouldContain($"{EstimateVocabulary.MaxEstimatedByLength} character cap");
    }

    [Theory]
    [InlineData(null, null, null, "no estimate")]
    [InlineData(40.0, null, null, "40h")]
    [InlineData(null, "M", null, "M")]
    [InlineData(null, null, "crud", "crud")]
    [InlineData(8.0, "S", "crud", "8h · S · crud")]
    [InlineData(8.5, "XL", "qa-regression", "8.5h · XL · qa-regression")]
    [InlineData(2.0, "XS", "pm", "2h · XS · pm")]
    public void Summarize_Combinations_RendersOneDeterministicLabel(
        double? hours, string? size, string? bucket, string expected) =>
        EstimateVocabulary.Summarize(hours, size, bucket).ShouldBe(expected);

    [Fact]
    public void SizeAndBucketSets_AreClosedAndMatchAugurVocabulary()
    {
        EstimateVocabulary.Sizes.ShouldBe(["XS", "S", "M", "L", "XL"]);
        EstimateVocabulary.Buckets.ShouldBe(
            [
                "crud", "ui-std", "ui-custom", "integration", "domain", "migration", "infra", "security",
                "ba-workshop", "ba-docs", "qa-design", "qa-auto", "qa-manual", "qa-regression", "pm"
            ]);
        EstimateVocabulary.Sizes.ShouldNotContain("XXL");
    }

    [Fact]
    public void IsEmpty_OnlyAllThreeAbsent_IsTheUnestimatedShape()
    {
        EstimateVocabulary.IsEmpty(null, null, null).ShouldBeTrue();
        EstimateVocabulary.IsEmpty(8, null, null).ShouldBeFalse();
        EstimateVocabulary.IsEmpty(null, "S", null).ShouldBeFalse();
        EstimateVocabulary.IsEmpty(null, null, "pm").ShouldBeFalse();
    }
}
