import { apiGet, apiPost, apiPut } from "@/shared/api/client";
import type { VectorSearchHealth } from "@/shared/api/types";
import type {
  EstimateSizesResponse,
  EstimateSizesUpdate,
  HumanDigestSettingsValues,
  ReindexReport,
  SettingsFormValues,
  SettingsResponse,
  TelegramSettingsValues,
  TestSettingsValues,
  UpdateSettingsResponse,
} from "@/features/settings/types";

export function getSettings(): Promise<SettingsResponse> {
  return apiGet<SettingsResponse>("/settings");
}

export function getEstimateSizes(): Promise<EstimateSizesResponse> {
  return apiGet<EstimateSizesResponse>("/settings/estimate-sizes");
}

// The door replaces the whole table, so a size-only edit still echoes the bucket overlay it read.
export function updateEstimateSizes(values: EstimateSizesUpdate): Promise<EstimateSizesResponse> {
  return apiPut<EstimateSizesResponse>("/settings/estimate-sizes", {
    sizes: values.sizes,
    buckets: values.buckets ?? null,
  });
}

export function updateSettings(values: SettingsFormValues): Promise<UpdateSettingsResponse> {
  return apiPut<UpdateSettingsResponse>("/settings", {
    embeddingProvider: values.embeddingProvider,
    ollamaBaseUrl: values.ollamaBaseUrl || null,
    ollamaModel: values.ollamaModel || null,
    openAiBaseUrl: values.openAiBaseUrl || null,
    openAiApiKey: values.openAiApiKey || null,
    qdrantEndpoint: values.qdrantEndpoint || null,
    planningMaterializationDefault: values.planningMaterializationDefault,
    planningRequireHumanValidationDefault: values.planningRequireHumanValidationDefault,
    planningAgentNamingRulesDefault: values.planningAgentNamingRulesDefault,
    notificationNudgeMode: values.notificationNudgeMode,
    notificationNudgeIntervalMinutes: values.notificationNudgeIntervalMinutes,
    agentBaseUrl: values.agentBaseUrl || null,
    agentModel: values.agentModel || null,
    agentApiKey: values.agentApiKey || null,
    agentPerTurnMaxTokens: values.agentPerTurnMaxTokens,
    agentDailyBudget: values.agentDailyBudget,
    agentRouteMatchThreshold: values.agentRouteMatchThreshold,
    agentInstructions: values.agentInstructions,
    agentDelegateApprovalsDefault: values.agentDelegateApprovalsDefault,
  });
}

export function updateTelegramSettings(values: TelegramSettingsValues): Promise<UpdateSettingsResponse> {
  return apiPut<UpdateSettingsResponse>("/settings", {
    telegramEnabled: values.telegramEnabled,
    telegramBotToken: values.telegramBotToken || null,
    telegramAllowedChatIds: values.telegramAllowedChatIds,
  });
}

export function updateHumanDigestSettings(values: HumanDigestSettingsValues): Promise<UpdateSettingsResponse> {
  return apiPut<UpdateSettingsResponse>("/settings", {
    humanDigestEnabled: values.humanDigestEnabled,
  });
}

export function testSettings(values: TestSettingsValues): Promise<VectorSearchHealth> {
  return apiPost<VectorSearchHealth>("/settings/test", {
    provider: values.provider,
    ollamaBaseUrl: values.ollamaBaseUrl || null,
    ollamaModel: values.ollamaModel || null,
    openAiBaseUrl: values.openAiBaseUrl || null,
    qdrantEndpoint: values.qdrantEndpoint || null,
  });
}

export function reindex(): Promise<ReindexReport> {
  return apiPost<ReindexReport>("/search/reindex");
}
