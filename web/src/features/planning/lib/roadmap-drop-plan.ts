import type { RoadmapDropTargetData, RoadmapFeatureDragData } from "./roadmap-dnd-data.ts";

export type RoadmapDropPlan =
  | { kind: "assign"; slug: string; epicId: string | null; epicName: string | null }
  | { kind: "skip" };

export const ROADMAP_DROP_BUSY_MESSAGE = "Another move is still landing — wait for the roadmap to settle";

export function planRoadmapDrop(
  drag: RoadmapFeatureDragData | null,
  target: RoadmapDropTargetData | null,
): RoadmapDropPlan {
  if (drag === null || target === null) {
    return { kind: "skip" };
  }
  if (drag.fromEpicId === target.epicId) {
    return { kind: "skip" };
  }
  return { kind: "assign", slug: drag.slug, epicId: target.epicId, epicName: target.epicName };
}
