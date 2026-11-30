"use client";

import { useProjectList } from "@/features/projects/lib/use-projects";
import {
  DEFAULT_ESTIMATE_DISPLAY,
  isEstimateDisplayMode,
  type EstimateDisplayMode,
} from "@/shared/lib/estimate-display";

export function useProjectEstimateDisplay(projectId: string): EstimateDisplayMode {
  const { data } = useProjectList();
  const project = data.find((item) => item.id === projectId);
  return isEstimateDisplayMode(project?.estimateDisplay)
    ? project.estimateDisplay
    : DEFAULT_ESTIMATE_DISPLAY;
}
