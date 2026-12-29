import { PLANNING_FEATURE_STATUSES } from "../types.ts";
import type {
  PlanningEpicCounts,
  PlanningEpicListItem,
  PlanningFeatureBoardItem,
  PlanningFeatureStatus,
} from "../types.ts";

export interface RoadmapProgress {
  done: number;
  total: number;
}

export interface RoadmapGroup {
  epicId: string | null;
  name: string;
  description: string | null;
  archived: boolean;
  counts: PlanningEpicCounts | null;
  members: PlanningFeatureBoardItem[];
  progress: RoadmapProgress;
}

export interface RoadmapLayout {
  columns: RoadmapGroup[];
  unassigned: RoadmapGroup | null;
  archived: RoadmapGroup[];
}

export const ROADMAP_UNASSIGNED_NAME = "No epic";

/**
 * awaitingHuman rides on top of the five status buckets — the server flags a feature awaiting a
 * human gate while it already sits in one of the status counts — so it never adds to the total.
 */
export function epicCountsTotal(counts: PlanningEpicCounts): number {
  return PLANNING_FEATURE_STATUSES.reduce((sum, status) => sum + counts[status], 0);
}

export function epicCountsProgress(
  counts: PlanningEpicCounts | null | undefined,
): RoadmapProgress | null {
  if (counts === null || counts === undefined) {
    return null;
  }
  return { done: counts.done, total: epicCountsTotal(counts) };
}

/**
 * Board rows carry no awaiting-human flag (that lives on the epics rollup only), so counts derived
 * from members always report it as zero.
 */
export function deriveEpicCounts(items: PlanningFeatureBoardItem[]): PlanningEpicCounts {
  const counts: PlanningEpicCounts = {
    draft: 0,
    ready: 0,
    inProgress: 0,
    review: 0,
    done: 0,
    awaitingHuman: 0,
  };
  for (const item of items) {
    counts[item.status] += 1;
  }
  return counts;
}

export function memberProgress(items: PlanningFeatureBoardItem[]): RoadmapProgress {
  return {
    done: items.filter((item) => item.status === "done").length,
    total: items.length,
  };
}

export function statusChips(counts: PlanningEpicCounts): RoadmapStatusChip[] {
  return PLANNING_FEATURE_STATUSES.filter((status) => counts[status] > 0).map((status) => ({
    status,
    count: counts[status],
  }));
}

export interface RoadmapStatusChip {
  status: PlanningFeatureStatus;
  count: number;
}

export function groupCounts(group: RoadmapGroup): PlanningEpicCounts {
  return group.counts ?? deriveEpicCounts(group.members);
}

/**
 * Roadmap membership order: rows with an explicit epicOrder rise in ASC order, unordered rows
 * trail behind by queuePosition — a deterministic fallback that keeps a column renderable while
 * its members have never been dragged.
 */
export function compareRoadmapMembers(a: PlanningFeatureBoardItem, b: PlanningFeatureBoardItem): number {
  const left = memberEpicOrder(a);
  const right = memberEpicOrder(b);
  if (left !== null && right !== null) {
    return left - right || a.queuePosition - b.queuePosition || a.slug.localeCompare(b.slug);
  }
  if (left !== null) {
    return -1;
  }
  if (right !== null) {
    return 1;
  }
  return a.queuePosition - b.queuePosition || a.slug.localeCompare(b.slug);
}

function memberEpicOrder(item: PlanningFeatureBoardItem): number | null {
  return typeof item.epicOrder === "number" ? item.epicOrder : null;
}

/**
 * Rows pointing at an epic the list no longer carries fold into the unassigned bucket, so no
 * feature ever vanishes from the roadmap over a stale wire.
 */
export function groupBoardByEpic(
  board: PlanningFeatureBoardItem[],
  knownEpicIds: ReadonlySet<string>,
): Map<string | null, PlanningFeatureBoardItem[]> {
  const buckets = new Map<string | null, PlanningFeatureBoardItem[]>();
  for (const item of board) {
    const key =
      item.epicId !== null && item.epicId !== undefined && knownEpicIds.has(item.epicId)
        ? item.epicId
        : null;
    const bucket = buckets.get(key);
    if (bucket === undefined) {
      buckets.set(key, [item]);
    } else {
      bucket.push(item);
    }
  }
  for (const bucket of buckets.values()) {
    bucket.sort(compareRoadmapMembers);
  }
  return buckets;
}

/**
 * The drop planner needs the exact member list of whichever column the pointer is over, archived
 * groups included — a rescue drag out of an archived epic still lands on a live column, and a
 * drag into the archived tail is refused server-side but planned with the same math.
 */
export function findRoadmapGroup(layout: RoadmapLayout, epicId: string | null): RoadmapGroup | null {
  for (const group of [...layout.columns, ...layout.archived]) {
    if (group.epicId === epicId) {
      return group;
    }
  }
  return epicId === null ? layout.unassigned : null;
}

export function buildRoadmapLayout(
  epics: PlanningEpicListItem[],
  board: PlanningFeatureBoardItem[],
): RoadmapLayout {
  const knownIds = new Set(epics.map((epic) => epic.id));
  const buckets = groupBoardByEpic(board, knownIds);

  const groupFor = (epic: PlanningEpicListItem, archived: boolean): RoadmapGroup => {
    const members = buckets.get(epic.id) ?? [];
    const counts = epic.counts ?? null;
    return {
      epicId: epic.id,
      name: epic.name,
      description: epic.description,
      archived,
      counts,
      members,
      progress: epicCountsProgress(counts) ?? memberProgress(members),
    };
  };

  const columns = epics.filter((epic) => !epic.archived).map((epic) => groupFor(epic, false));

  const unassignedMembers = buckets.get(null) ?? [];
  const unassigned: RoadmapGroup | null =
    unassignedMembers.length > 0
      ? {
          epicId: null,
          name: ROADMAP_UNASSIGNED_NAME,
          description: null,
          archived: false,
          counts: null,
          members: unassignedMembers,
          progress: memberProgress(unassignedMembers),
        }
      : null;

  const archived = epics
    .filter((epic) => epic.archived && (buckets.get(epic.id)?.length ?? 0) > 0)
    .map((epic) => groupFor(epic, true));

  return { columns, unassigned, archived };
}
