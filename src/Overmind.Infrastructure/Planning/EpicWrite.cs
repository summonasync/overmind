using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

// One membership write as it arrives from a door: a member assigns that epic, an explicit null
// clears, and an absent write leaves the membership untouched. The wire resolves its absent-key
// vs explicit-null binding into this intent before the service sees it — the same shape
// EstimateWrite uses, because both bind identically under System.Text.Json web defaults.
public sealed record EpicWrite(Guid? EpicId);
