import { compareRoadmapMembers } from "./roadmap-groups.ts";
import { sparseEpicOrder } from "./roadmap-order.ts";
import { ROADMAP_DND_CARD } from "./roadmap-dnd-data.ts";
import type { PlanningFeatureBoardItem } from "../types.ts";
import type { RoadmapDropTargetData, RoadmapFeatureDragData } from "./roadmap-dnd-data.ts";

export type RoadmapDropPlan =
  | {
      kind: "assign";
      slug: string;
      epicId: string | null;
      epicName: string | null;
      epicOrder: number | null;
    }
  | { kind: "skip" };

export const ROADMAP_DROP_BUSY_MESSAGE = "Another move is still landing — wait for the roadmap to settle";

const hasEpicOrder = (item: PlanningFeatureBoardItem): boolean =>
  typeof item.epicOrder === "number";

const orderedMembers = (items: PlanningFeatureBoardItem[]): PlanningFeatureBoardItem[] =>
  items.filter(hasEpicOrder);

/**
 * The slot the dragged card takes: an over card donates its place, a bare column donates the
 * tail. Index runs over the column without the dragged card, which is the list the neighbors
 * are resolved against.
 */
function insertionIndex(rest: PlanningFeatureBoardItem[], target: RoadmapDropTargetData): number {
  if (target.kind !== ROADMAP_DND_CARD) {
    return rest.length;
  }
  const at = rest.findIndex((item) => item.slug === target.slug);
  return at === -1 ? rest.length : at;
}

export function roadmapInsertionIndex(
  members: PlanningFeatureBoardItem[],
  dragSlug: string,
  target: RoadmapDropTargetData | null,
): number {
  const rest = members.filter((item) => item.slug !== dragSlug);
  return target === null ? rest.length : insertionIndex(rest, target);
}

/**
 * Slots past the ordered block resolve to null on purpose: dropping a card among unordered
 * members leaves it unordered, because the queue fallback — not the drop geometry — owns that
 * zone. Only the ordered block and its two boundaries mint sparse positions.
 */
function slotEpicOrder(rest: PlanningFeatureBoardItem[], index: number): number | null {
  const ordered = orderedMembers(rest);
  if (index > ordered.length) {
    return null;
  }
  const before = index === 0 ? null : ordered[index - 1].epicOrder ?? null;
  const after = index >= ordered.length ? null : ordered[index].epicOrder ?? null;
  return sparseEpicOrder({ before, after });
}

const sameSequence = (left: string[], right: string[]): boolean =>
  left.length === right.length && left.every((slug, at) => slug === right[at]);

export function planRoadmapDrop(
  drag: RoadmapFeatureDragData | null,
  target: RoadmapDropTargetData | null,
  members: PlanningFeatureBoardItem[],
): RoadmapDropPlan {
  if (drag === null || target === null) {
    return { kind: "skip" };
  }
  if (target.kind === ROADMAP_DND_CARD && target.slug === drag.slug) {
    return { kind: "skip" };
  }

  const dragged = members.find((item) => item.slug === drag.slug);
  const rest = members.filter((item) => item.slug !== drag.slug);
  const index = roadmapInsertionIndex(members, drag.slug, target);
  const epicOrder = target.epicId === null ? null : slotEpicOrder(rest, index);

  if (dragged === undefined) {
    return { kind: "assign", slug: drag.slug, epicId: target.epicId, epicName: target.epicName, epicOrder };
  }

  const planned = [...rest];
  planned.splice(index, 0, { ...dragged, epicId: target.epicId, epicName: target.epicName, epicOrder });
  if (
    sameSequence(
      members.map((item) => item.slug),
      [...planned].sort(compareRoadmapMembers).map((item) => item.slug),
    )
  ) {
    return { kind: "skip" };
  }

  return { kind: "assign", slug: drag.slug, epicId: target.epicId, epicName: target.epicName, epicOrder };
}

/**
 * Translates a planned insertion index into a marker position over the rendered column — the
 * card still renders in place while dragged, so the line shifts one slot down when the slot
 * sits after the dragged card's own position.
 */
export function roadmapIndicatorIndex(
  members: PlanningFeatureBoardItem[],
  dragSlug: string,
  index: number,
): number {
  const dragIndex = members.findIndex((item) => item.slug === dragSlug);
  if (dragIndex === -1) {
    return index;
  }
  return dragIndex < index ? index + 1 : index;
}
