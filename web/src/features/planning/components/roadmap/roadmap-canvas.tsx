"use client";

import { useQuery } from "@tanstack/react-query";
import { ErrorText } from "@/shared/ui/error-text";
import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import { boardQueryOptions, epicsQueryOptions } from "@/features/planning/queries";
import { buildRoadmapLayout } from "@/features/planning/lib/roadmap-groups";
import { RoadmapArchivedEpics } from "./roadmap-archived-epics";
import { RoadmapEmptyState } from "./roadmap-empty-state";
import { RoadmapEpicColumn } from "./roadmap-epic-column";

interface RoadmapCanvasProps {
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
  onCreateEpic: () => void;
}

interface RoadmapSkeletonColumnProps {
  name: string | null;
}

const SKELETON_COLUMN_COUNT = 3;
const SKELETON_CARD_COUNT = 2;

function RoadmapSkeletonCard() {
  return <div className="h-16 animate-pulse rounded-md bg-surface-raised" />;
}

function RoadmapSkeletonColumn({ name }: RoadmapSkeletonColumnProps) {
  return (
    <section className="flex w-72 shrink-0 flex-col gap-3 rounded-lg border border-border bg-surface p-3">
      {name !== null ? (
        <h3 className="truncate text-sm font-semibold text-foreground">{name}</h3>
      ) : (
        <div className="h-4 w-24 animate-pulse rounded bg-surface-raised" />
      )}
      <div className="space-y-2">
        {Array.from({ length: SKELETON_CARD_COUNT }, (_, index) => (
          <RoadmapSkeletonCard key={index} />
        ))}
      </div>
    </section>
  );
}

export function RoadmapCanvas({
  projectId,
  numbering,
  estimateDisplay,
  onCreateEpic,
}: RoadmapCanvasProps) {
  const epics = useQuery(epicsQueryOptions(projectId));
  const board = useQuery(boardQueryOptions(projectId));

  if (epics.error) {
    return <ErrorText error={epics.error} />;
  }

  if (board.error) {
    return <ErrorText error={board.error} />;
  }

  if (
    epics.isPending ||
    board.isPending ||
    epics.data === undefined ||
    board.data === undefined
  ) {
    return (
      <div className="flex gap-4 overflow-x-auto pb-2">
        {Array.from({ length: SKELETON_COLUMN_COUNT }, (_, index) => (
          <RoadmapSkeletonColumn key={index} name={null} />
        ))}
      </div>
    );
  }

  const layout = buildRoadmapLayout(epics.data.epics, board.data);

  if (layout.columns.length === 0 && layout.unassigned === null && layout.archived.length === 0) {
    return <RoadmapEmptyState onCreateEpic={onCreateEpic} />;
  }

  return (
    <div className="space-y-4">
      <div className="flex gap-4 overflow-x-auto pb-2">
        {layout.columns.map((group) => (
          <RoadmapEpicColumn
            key={group.epicId ?? group.name}
            group={group}
            projectId={projectId}
            numbering={numbering}
            estimateDisplay={estimateDisplay}
          />
        ))}
        {layout.unassigned !== null ? (
          <RoadmapEpicColumn
            key={layout.unassigned.name}
            group={layout.unassigned}
            projectId={projectId}
            numbering={numbering}
            estimateDisplay={estimateDisplay}
          />
        ) : null}
      </div>
      {layout.archived.length > 0 ? (
        <RoadmapArchivedEpics
          groups={layout.archived}
          projectId={projectId}
          numbering={numbering}
          estimateDisplay={estimateDisplay}
        />
      ) : null}
    </div>
  );
}
