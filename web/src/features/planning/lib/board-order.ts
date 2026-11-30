import type {
  PlanningFeatureBoardItem,
  PlanningFeaturePriority,
} from "../types.ts";
import { FEATURE_PRIORITIES } from "../types.ts";
import { typicalHours } from "./estimate-format.ts";

export function compareBoardItems(a: PlanningFeatureBoardItem, b: PlanningFeatureBoardItem): number {
  return (
    FEATURE_PRIORITIES.indexOf(a.priority) - FEATURE_PRIORITIES.indexOf(b.priority) ||
    a.queuePosition - b.queuePosition ||
    a.slug.localeCompare(b.slug)
  );
}

/**
 * Heaviest first by the resolved typical hours the server put on the row; unestimated rows sink
 * and keep their queue order among themselves. No client-side estimate arithmetic — the number is
 * read straight off `estimateBand.typical`.
 */
export function compareBoardItemsByEstimate(
  a: PlanningFeatureBoardItem,
  b: PlanningFeatureBoardItem,
): number {
  const left = typicalHours(a);
  const right = typicalHours(b);
  if (left === null && right === null) {
    return compareBoardItems(a, b);
  }
  if (left === null) {
    return 1;
  }
  if (right === null) {
    return -1;
  }
  return right - left || compareBoardItems(a, b);
}

export function queueBandSlugs(
  board: PlanningFeatureBoardItem[],
  priority: PlanningFeaturePriority,
  dragSlug: string,
  targetSlug: string,
): string[] | null {
  const band = board
    .filter((item) => item.priority === priority && item.status !== "done")
    .sort(compareBoardItems);
  const from = band.findIndex((item) => item.slug === dragSlug);
  const to = band.findIndex((item) => item.slug === targetSlug);
  if (from === -1 || to === -1 || from === to) {
    return null;
  }
  const next = [...band];
  const [moved] = next.splice(from, 1);
  next.splice(to, 0, moved);
  return next.map((item) => item.slug);
}
