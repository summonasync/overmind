namespace Overmind.Host.Api.Contracts;

public sealed record SettingsResponse(
    string EmbeddingProvider,
    string OllamaBaseUrl,
    string OllamaModel,
    string OpenAiBaseUrl,
    string QdrantEndpoint,
    bool OpenAiApiKeyConfigured,
    string PlanningMaterializationDefault,
    string PlanningRequireHumanValidationDefault,
    string PlanningAgentNamingRulesDefault,
    string PlanningMaterializationSync,
    string NotificationNudgeMode,
    int NotificationNudgeIntervalMinutes,
    bool HumanDigestEnabled,
    string AgentBaseUrl,
    string AgentModel,
    bool AgentApiKeyConfigured,
    string AgentAlias,
    int AgentPerTurnMaxTokens,
    int AgentDailyBudget,
    double AgentRouteMatchThreshold,
    string AgentGrimoireBaseUrl,
    string AgentGrimoireTome,
    int AgentGrimoireCompactionHours,
    string AgentInstructions,
    string AgentDelegateApprovalsDefault,
    bool TelegramEnabled,
    bool TelegramBotTokenConfigured,
    long[] TelegramAllowedChatIds);

public sealed record UpdateSettingsResponse(
    string EmbeddingProvider,
    string OllamaBaseUrl,
    string OllamaModel,
    string OpenAiBaseUrl,
    string QdrantEndpoint,
    bool OpenAiApiKeyConfigured,
    string PlanningMaterializationDefault,
    string PlanningRequireHumanValidationDefault,
    string PlanningAgentNamingRulesDefault,
    string PlanningMaterializationSync,
    string NotificationNudgeMode,
    int NotificationNudgeIntervalMinutes,
    bool HumanDigestEnabled,
    string AgentBaseUrl,
    string AgentModel,
    bool AgentApiKeyConfigured,
    string AgentAlias,
    int AgentPerTurnMaxTokens,
    int AgentDailyBudget,
    double AgentRouteMatchThreshold,
    string AgentGrimoireBaseUrl,
    string AgentGrimoireTome,
    int AgentGrimoireCompactionHours,
    string AgentInstructions,
    string AgentDelegateApprovalsDefault,
    bool ReindexRecommended,
    bool TelegramEnabled,
    bool TelegramBotTokenConfigured,
    long[] TelegramAllowedChatIds);

public sealed record UpdateSettingsRequest(
    string? EmbeddingProvider,
    string? OllamaBaseUrl,
    string? OllamaModel,
    string? OpenAiBaseUrl,
    string? OpenAiApiKey,
    string? QdrantEndpoint,
    string? PlanningMaterializationDefault,
    string? PlanningRequireHumanValidationDefault,
    string? PlanningAgentNamingRulesDefault,
    string? PlanningMaterializationSync,
    string? NotificationNudgeMode,
    int? NotificationNudgeIntervalMinutes,
    bool? HumanDigestEnabled,
    string? AgentBaseUrl,
    string? AgentModel,
    string? AgentApiKey,
    string? AgentAlias,
    int? AgentPerTurnMaxTokens,
    int? AgentDailyBudget,
    double? AgentRouteMatchThreshold,
    string? AgentGrimoireBaseUrl,
    string? AgentGrimoireTome,
    int? AgentGrimoireCompactionHours,
    string? AgentInstructions,
    string? AgentDelegateApprovalsDefault,
    bool? TelegramEnabled,
    string? TelegramBotToken,
    long[]? TelegramAllowedChatIds);

public sealed record TestSettingsRequest(
    string? Provider,
    string? OllamaBaseUrl,
    string? OllamaModel,
    string? OpenAiBaseUrl,
    string? QdrantEndpoint);

public sealed record UsagePricingEntry(
    decimal Input,
    decimal Output,
    decimal CacheRead,
    decimal CacheWrite);

public sealed record UpdateUsagePricingRequest(IReadOnlyDictionary<string, UsagePricingEntry> Pricing);

public sealed record UsagePricingResponse(IReadOnlyDictionary<string, UsagePricingEntry> Pricing);

public sealed record EstimateSizeBandEntry(
    double Min,
    double? Typical,
    double Max);

// A PUT replaces the whole table: sizes must cover the full vocabulary, buckets are the optional
// augur cell overlay. The response echoes what the resolver will actually load on the next read.
public sealed record UpdateEstimateSizesRequest(
    IReadOnlyDictionary<string, EstimateSizeBandEntry> Sizes,
    IReadOnlyDictionary<string, Dictionary<string, double>>? Buckets = null);

public sealed record EstimateSizesResponse(
    IReadOnlyDictionary<string, EstimateSizeBandEntry> Sizes,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Buckets);
