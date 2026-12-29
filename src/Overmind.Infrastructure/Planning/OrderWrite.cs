using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

// One epic-order write as it arrives from a door: a member sets that order, an explicit null
// clears it back to the fallback, and an absent write leaves the order untouched. The wire
// resolves its absent-key vs explicit-null binding into this intent before the service sees it —
// the same shape EpicWrite uses, because both bind identically under System.Text.Json web defaults.
public sealed record OrderWrite(int? EpicOrder);
