namespace Overmind.Infrastructure.Planning;

public sealed record EpicRollupCounts(
    int Draft,
    int Ready,
    int InProgress,
    int Review,
    int Done,
    int AwaitingHuman)
{
    public static readonly EpicRollupCounts Empty = new(0, 0, 0, 0, 0, 0);

    public static EpicRollupCounts operator +(
        EpicRollupCounts left, EpicRollupCounts right) =>
        new(
            left.Draft + right.Draft,
            left.Ready + right.Ready,
            left.InProgress + right.InProgress,
            left.Review + right.Review,
            left.Done + right.Done,
            left.AwaitingHuman + right.AwaitingHuman);
}
