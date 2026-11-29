namespace Overmind.Host.Api.Contracts;

public sealed record UpdateClaimSettingsRequest(
    int ClaimStaleThresholdMinutes,
    string? AgentNamingRules,
    string? RescuePolicy = null,
    string? EstimateDisplay = null);

public sealed record ClaimSettingsResponse(
    int ClaimStaleThresholdMinutes,
    string? AgentNamingRules,
    string? RescuePolicy,
    string EstimateDisplay);
