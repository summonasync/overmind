export const ROADMAP_DND_FEATURE = "roadmap-feature";
export const ROADMAP_DND_COLUMN = "roadmap-column";
export const ROADMAP_DND_CARD = "roadmap-card";

export interface RoadmapFeatureDragData {
  kind: typeof ROADMAP_DND_FEATURE;
  slug: string;
  fromEpicId: string | null;
  fromEpicName: string | null;
}

export interface RoadmapColumnDroppableData {
  kind: typeof ROADMAP_DND_COLUMN;
  epicId: string | null;
  epicName: string | null;
}

export interface RoadmapCardDroppableData {
  kind: typeof ROADMAP_DND_CARD;
  slug: string;
  epicId: string | null;
  epicName: string | null;
}

export type RoadmapDropTargetData = RoadmapColumnDroppableData | RoadmapCardDroppableData;

export function roadmapFeatureDragId(slug: string): string {
  return `${ROADMAP_DND_FEATURE}:${slug}`;
}

export function roadmapColumnDroppableId(epicId: string | null): string {
  return epicId === null ? "roadmap-column:none" : `roadmap-column:${epicId}`;
}

export function roadmapCardDroppableId(slug: string): string {
  return `${ROADMAP_DND_CARD}:${slug}`;
}

export function roadmapFeatureDragData(
  slug: string,
  fromEpicId: string | null,
  fromEpicName: string | null,
): RoadmapFeatureDragData {
  return { kind: ROADMAP_DND_FEATURE, slug, fromEpicId, fromEpicName };
}

export function roadmapColumnDroppableData(
  epicId: string | null,
  epicName: string | null,
): RoadmapColumnDroppableData {
  return { kind: ROADMAP_DND_COLUMN, epicId, epicName };
}

export function roadmapCardDroppableData(
  slug: string,
  epicId: string | null,
  epicName: string | null,
): RoadmapCardDroppableData {
  return { kind: ROADMAP_DND_CARD, slug, epicId, epicName };
}

function asRecord(data: unknown): Record<string, unknown> | null {
  return typeof data === "object" && data !== null ? (data as Record<string, unknown>) : null;
}

function optionalName(data: Record<string, unknown>): string | null {
  return typeof data.epicName === "string" ? data.epicName : null;
}

export function parseRoadmapFeatureDrag(data: unknown): RoadmapFeatureDragData | null {
  const source = asRecord(data);
  if (source === null || source.kind !== ROADMAP_DND_FEATURE) {
    return null;
  }
  if (typeof source.slug !== "string" || source.slug.length === 0) {
    return null;
  }
  if (source.fromEpicId !== null && typeof source.fromEpicId !== "string") {
    return null;
  }
  return {
    kind: ROADMAP_DND_FEATURE,
    slug: source.slug,
    fromEpicId: source.fromEpicId as string | null,
    fromEpicName: optionalName(source),
  };
}

export function parseRoadmapDropTarget(data: unknown): RoadmapDropTargetData | null {
  const target = asRecord(data);
  if (target === null) {
    return null;
  }
  if (target.kind === ROADMAP_DND_CARD) {
    if (typeof target.slug !== "string" || target.slug.length === 0) {
      return null;
    }
    if (target.epicId !== null && typeof target.epicId !== "string") {
      return null;
    }
    return {
      kind: ROADMAP_DND_CARD,
      slug: target.slug,
      epicId: target.epicId as string | null,
      epicName: optionalName(target),
    };
  }
  if (target.kind !== ROADMAP_DND_COLUMN) {
    return null;
  }
  if (target.epicId !== null && typeof target.epicId !== "string") {
    return null;
  }
  return {
    kind: ROADMAP_DND_COLUMN,
    epicId: target.epicId as string | null,
    epicName: optionalName(target),
  };
}

export function describeRoadmapDropTarget(target: RoadmapDropTargetData): string {
  return target.epicName ?? "the unassigned column";
}

export function roadmapDragTransform(transform: { x: number; y: number } | null): string | undefined {
  return transform === null ? undefined : `translate3d(${transform.x}px, ${transform.y}px, 0)`;
}
