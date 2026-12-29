import { apiDelete, apiGet, apiPatch, apiPost, apiPut } from "@/shared/api/client";
import { epicAssignmentBody } from "@/features/planning/lib/roadmap-optimistic";
import type {
  CreatePlanningArtifactValues,
  CreatePlanningEpicValues,
  EstimateWriteValues,
  PlanningArtifactResponse,
  PlanningArtifactStatus,
  PlanningArtifactVersionResponse,
  PlanningDriftItem,
  PlanningEpicListItem,
  PlanningEpicsListResponse,
  PlanningFeatureBoardItem,
  PlanningFeatureClaimResponse,
  PlanningFeatureDependenciesResponse,
  PlanningFeatureFormValues,
  PlanningFeatureImportReport,
  PlanningFeatureResponse,
  PlanningImportScanReport,
  PlanningInboxResponse,
  PlanningMaterializationReport,
  PlanningWorkflowResponse,
  ReorderPlanningQueueValues,
  UpdatePlanningArtifactValues,
  UpdatePlanningEpicValues,
  UpdatePlanningFeatureValues,
  UpdatePlanningWorkflowValues,
} from "@/features/planning/types";

export function listPlanningBoard(projectId: string): Promise<PlanningFeatureBoardItem[]> {
  return apiGet<PlanningFeatureBoardItem[]>(`/projects/${projectId}/planning/features`);
}

export function getPlanningFeature(projectId: string, slug: string): Promise<PlanningFeatureResponse> {
  return apiGet<PlanningFeatureResponse>(`/projects/${projectId}/planning/features/${slug}`);
}

export function createPlanningFeature(
  projectId: string,
  values: PlanningFeatureFormValues,
): Promise<PlanningFeatureResponse> {
  return apiPost<PlanningFeatureResponse>(`/projects/${projectId}/planning/features`, {
    slug: values.slug,
    title: values.title,
    body: values.body.trim().length > 0 ? values.body : null,
    priority: values.priority,
    ...estimateWrite(values),
  });
}

export function updatePlanningFeature(
  projectId: string,
  slug: string,
  values: UpdatePlanningFeatureValues,
): Promise<PlanningFeatureResponse> {
  // A field the form left alone rides as an explicit null, which the server reads as hands-off.
  // That is the whole no-op contract for this door — an absent key deserializes to the same null.
  return apiPut<PlanningFeatureResponse>(`/projects/${projectId}/planning/features/${slug}`, {
    title: values.title ?? null,
    body: values.body ?? null,
    status: values.status ?? null,
    priority: values.priority ?? null,
    lane: values.lane ?? null,
    ...estimateWrite(values),
    ...epicWrite(values),
    ...orderWrite(values),
  });
}

/**
 * Absent flag means "hands off the estimate": the server reads an explicit null exactly like a
 * clear, so the triple only rides the wire when the form actually touched an estimate input.
 */
function estimateWrite(values: EstimateWriteValues): Record<string, unknown> {
  if (values.setEstimate !== true) {
    return {};
  }
  return {
    setEstimate: true,
    estimateHours: values.estimateHours ?? null,
    estimateSize: values.estimateSize ?? null,
    estimateBucket: values.estimateBucket ?? null,
  };
}

function epicWrite(values: UpdatePlanningFeatureValues): Record<string, unknown> {
  if (values.setEpic !== true) {
    return {};
  }
  return epicAssignmentBody(values.epicId ?? null);
}

function orderWrite(values: UpdatePlanningFeatureValues): Record<string, unknown> {
  if (values.setOrder !== true) {
    return {};
  }
  return { setOrder: true, epicOrder: values.epicOrder ?? null };
}

export function deletePlanningFeature(projectId: string, slug: string): Promise<void> {
  return apiDelete(`/projects/${projectId}/planning/features/${slug}`);
}

export function reorderPlanningQueue(
  projectId: string,
  values: ReorderPlanningQueueValues,
): Promise<void> {
  return apiPost<void>(`/projects/${projectId}/planning/queue/reorder`, {
    priority: values.priority,
    slugs: values.slugs,
  });
}

export type PlanningQueueMove = "up" | "down" | "first" | "last" | "toPosition";

export interface PlanningQueueMoveValues {
  move: PlanningQueueMove;
  position?: number;
}

export function movePlanningFeatureQueue(
  projectId: string,
  slug: string,
  values: PlanningQueueMoveValues,
): Promise<void> {
  return apiPost<void>(`/projects/${projectId}/planning/features/${slug}/queue-move`, {
    move: values.move,
    position: values.position ?? null,
  });
}

export function claimPlanningFeature(
  projectId: string,
  slug: string,
  alias: string,
  vendor: string,
): Promise<PlanningFeatureClaimResponse> {
  return apiPost<PlanningFeatureClaimResponse>(
    `/projects/${projectId}/planning/features/${slug}/claim`,
    { alias, vendor },
  );
}

export function unclaimPlanningFeature(
  projectId: string,
  slug: string,
): Promise<PlanningFeatureClaimResponse> {
  return apiPost<PlanningFeatureClaimResponse>(
    `/projects/${projectId}/planning/features/${slug}/unclaim`,
    {},
  );
}

export function addPlanningFeatureDependency(
  projectId: string,
  slug: string,
  blockedBySlug: string,
): Promise<PlanningFeatureDependenciesResponse> {
  return apiPost<PlanningFeatureDependenciesResponse>(
    `/projects/${projectId}/planning/features/${slug}/dependencies`,
    { blockedBy: blockedBySlug },
  );
}

export function removePlanningFeatureDependency(
  projectId: string,
  slug: string,
  blockedBySlug: string,
): Promise<PlanningFeatureDependenciesResponse> {
  return apiDelete<PlanningFeatureDependenciesResponse>(
    `/projects/${projectId}/planning/features/${slug}/dependencies/${blockedBySlug}`,
  );
}

export function listPlanningEpics(
  projectId: string,
  archived?: boolean,
): Promise<PlanningEpicsListResponse> {
  const query = archived === undefined ? "" : `?archived=${archived}`;
  return apiGet<PlanningEpicsListResponse>(`/projects/${projectId}/planning/epics${query}`);
}

export function createPlanningEpic(
  projectId: string,
  values: CreatePlanningEpicValues,
): Promise<PlanningEpicListItem> {
  return apiPost<PlanningEpicListItem>(`/projects/${projectId}/planning/epics`, {
    name: values.name,
    description: values.description ?? null,
  });
}

export function updatePlanningEpic(
  projectId: string,
  epicId: string,
  values: UpdatePlanningEpicValues,
): Promise<PlanningEpicListItem> {
  return apiPatch<PlanningEpicListItem>(`/projects/${projectId}/planning/epics/${epicId}`, {
    name: values.name,
    description: values.description ?? null,
  });
}

export function archivePlanningEpic(
  projectId: string,
  epicId: string,
): Promise<PlanningEpicListItem> {
  return apiPost<PlanningEpicListItem>(`/projects/${projectId}/planning/epics/${epicId}/archive`, {});
}

export function getPlanningArtifact(artifactId: string): Promise<PlanningArtifactResponse> {
  return apiGet<PlanningArtifactResponse>(`/planning/artifacts/${artifactId}`);
}

export function listArtifactVersions(artifactId: string): Promise<PlanningArtifactVersionResponse[]> {
  return apiGet<PlanningArtifactVersionResponse[]>(`/planning/artifacts/${artifactId}/versions`);
}

export function createPlanningArtifact(
  projectId: string,
  slug: string,
  values: CreatePlanningArtifactValues,
): Promise<PlanningArtifactResponse> {
  return apiPost<PlanningArtifactResponse>(
    `/projects/${projectId}/planning/features/${slug}/artifacts`,
    {
      kind: values.kind,
      body: values.body,
      order: values.order ?? null,
      review: values.review ?? null,
      logNote: values.logNote ?? null,
      brief: values.brief ?? null,
    },
  );
}

export function updatePlanningArtifact(
  artifactId: string,
  values: UpdatePlanningArtifactValues,
): Promise<PlanningArtifactResponse> {
  return apiPut<PlanningArtifactResponse>(`/planning/artifacts/${artifactId}`, {
    body: values.body,
    logNote: values.logNote ?? null,
    brief: values.brief ?? null,
  });
}

export function deletePlanningArtifact(artifactId: string): Promise<void> {
  return apiDelete(`/planning/artifacts/${artifactId}`);
}

export function setPlanningArtifactStatus(
  artifactId: string,
  status: PlanningArtifactStatus,
  logNote: string,
): Promise<void> {
  return apiPost<void>(`/planning/artifacts/${artifactId}/status`, {
    status,
    logNote,
  });
}

export function appendPlanningLog(artifactId: string, note: string): Promise<void> {
  return apiPost<void>(`/planning/artifacts/${artifactId}/log`, { note });
}

export function validatePlanningArtifact(artifactId: string): Promise<void> {
  return apiPost<void>(`/planning/artifacts/${artifactId}/validate`);
}

export function declinePlanningArtifact(artifactId: string, reason?: string): Promise<void> {
  return apiPost<void>(`/planning/artifacts/${artifactId}/decline`, {
    reason: reason ?? null,
  });
}

export function getPlanningWorkflow(projectId: string): Promise<PlanningWorkflowResponse> {
  return apiGet<PlanningWorkflowResponse>(`/projects/${projectId}/planning/workflow`);
}

export function updatePlanningWorkflow(
  projectId: string,
  values: UpdatePlanningWorkflowValues,
): Promise<PlanningWorkflowResponse> {
  return apiPut<PlanningWorkflowResponse>(`/projects/${projectId}/planning/workflow`, {
    materialization: values.materialization ?? null,
    requireHumanValidation: values.requireHumanValidation ?? null,
  });
}

export function listPlanningDrift(projectId: string): Promise<PlanningDriftItem[]> {
  return apiGet<PlanningDriftItem[]>(`/projects/${projectId}/planning/drift`);
}

export function materializePlanning(projectId: string, force: boolean): Promise<PlanningMaterializationReport> {
  return apiPost<PlanningMaterializationReport>(`/projects/${projectId}/planning/materialize`, {
    force,
  });
}

export function scanPlanningBacklog(projectId: string, subPath?: string): Promise<PlanningImportScanReport> {
  return apiPost<PlanningImportScanReport>(`/projects/${projectId}/planning/import/scan`, {
    subPath: subPath ?? null,
  });
}

export function importPlanningFeature(
  projectId: string,
  folder: string,
): Promise<PlanningFeatureImportReport> {
  return apiPost<PlanningFeatureImportReport>(`/projects/${projectId}/planning/import`, {
    folder,
  });
}

export function listHumanInbox(projectId: string): Promise<PlanningInboxResponse> {
  return apiGet<PlanningInboxResponse>(`/human/inbox?projectId=${projectId}`);
}
