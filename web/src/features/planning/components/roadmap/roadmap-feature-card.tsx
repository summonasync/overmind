"use client";

import type { CSSProperties } from "react";
import { useDraggable, useDroppable } from "@dnd-kit/core";
import { cn } from "@/shared/lib/cn";
import { Badge } from "@/shared/ui/badge";
import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import { EstimateChip } from "@/features/planning/components/estimate-chip";
import { FeatureClaimChip } from "@/features/planning/components/feature-claim-chip";
import { FeatureNumberBadge } from "@/features/planning/components/feature-number-badge";
import { hasEstimate } from "@/features/planning/lib/estimate-format";
import { featureStatusTone } from "@/features/planning/lib/status-tone";
import {
  roadmapCardDroppableData,
  roadmapCardDroppableId,
  roadmapDragTransform,
  roadmapFeatureDragData,
  roadmapFeatureDragId,
} from "@/features/planning/lib/roadmap-dnd-data";
import type {
  PlanningFeatureBoardItem,
  PlanningFeatureStatus,
} from "@/features/planning/types";

interface RoadmapFeatureCardProps {
  item: PlanningFeatureBoardItem;
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
  fromEpicId: string | null;
  fromEpicName: string | null;
}

const STATUS_ACCENT: Record<PlanningFeatureStatus, string> = {
  draft: "border-l-border-strong",
  ready: "border-l-info",
  inProgress: "border-l-warning",
  review: "border-l-info",
  done: "border-l-success",
};

export function RoadmapFeatureCard({
  item,
  projectId,
  numbering,
  estimateDisplay,
  fromEpicId,
  fromEpicName,
}: RoadmapFeatureCardProps) {
  const { attributes, isDragging, listeners, setNodeRef, setActivatorNodeRef, transform } =
    useDraggable({
      id: roadmapFeatureDragId(item.slug),
      data: roadmapFeatureDragData(item.slug, fromEpicId, fromEpicName),
    });
  const { setNodeRef: setDropNodeRef } = useDroppable({
    id: roadmapCardDroppableId(item.slug),
    data: roadmapCardDroppableData(item.slug, fromEpicId, fromEpicName),
  });
  const style: CSSProperties | undefined =
    transform === null ? undefined : { transform: roadmapDragTransform(transform) };

  return (
    <li
      ref={(element) => {
        setNodeRef(element);
        setActivatorNodeRef(element);
        setDropNodeRef(element);
      }}
      {...listeners}
      {...attributes}
      style={style}
      className={cn(
        "flex flex-col gap-1.5 rounded-md border border-border border-l-2 bg-surface p-2.5",
        STATUS_ACCENT[item.status],
        "cursor-grab active:cursor-grabbing",
        isDragging && "opacity-40",
      )}
    >
      <a
        href={`/dashboard?project=${projectId}&feature=${item.slug}`}
        className="group flex min-w-0 items-center gap-1.5 rounded-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
      >
        <FeatureNumberBadge slug={item.slug} numbering={numbering} />
        <span className="min-w-0 truncate text-sm font-semibold text-foreground group-hover:text-primary">
          {item.title}
        </span>
      </a>
      <span className="flex flex-wrap items-center gap-1.5">
        <Badge tone={featureStatusTone(item.status)}>{item.status}</Badge>
        {hasEstimate(item) ? <EstimateChip estimate={item} display={estimateDisplay} /> : null}
        <FeatureClaimChip item={item} />
      </span>
    </li>
  );
}
