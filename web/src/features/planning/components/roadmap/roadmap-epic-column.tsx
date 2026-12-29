"use client";

import { useDroppable } from "@dnd-kit/core";
import { cn } from "@/shared/lib/cn";
import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import {
  roadmapColumnDroppableData,
  roadmapColumnDroppableId,
} from "@/features/planning/lib/roadmap-dnd-data";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";
import { RoadmapCardList } from "./roadmap-card-list";
import { RoadmapEpicHeader } from "./roadmap-epic-header";

interface RoadmapEpicColumnProps {
  group: RoadmapGroup;
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
  dropIndex?: number | null;
}

export function RoadmapEpicColumn({
  group,
  projectId,
  numbering,
  estimateDisplay,
  dropIndex = null,
}: RoadmapEpicColumnProps) {
  const { isOver, setNodeRef } = useDroppable({
    id: roadmapColumnDroppableId(group.epicId),
    data: roadmapColumnDroppableData(group.epicId, group.name),
  });

  return (
    <section
      ref={setNodeRef}
      className={cn(
        "flex w-72 shrink-0 flex-col gap-3 rounded-lg border border-border bg-surface p-3",
        group.epicId === null && "border-dashed",
        isOver && "border-primary bg-primary/5 ring-1 ring-primary/40",
      )}
    >
      <RoadmapEpicHeader group={group} projectId={projectId} />
      <RoadmapCardList
        members={group.members}
        projectId={projectId}
        numbering={numbering}
        estimateDisplay={estimateDisplay}
        fromEpicId={group.epicId}
        fromEpicName={group.name}
        indicatorIndex={dropIndex}
      />
    </section>
  );
}
