"use client";

import { useCallback, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Button } from "@/shared/ui/button";
import { ErrorText } from "@/shared/ui/error-text";
import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import { formatFeatureNumber } from "@/shared/lib/feature-number";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import {
  planRoadmapDrop,
  roadmapIndicatorIndex,
  roadmapInsertionIndex,
} from "@/features/planning/lib/roadmap-drop-plan";
import {
  buildRoadmapLayout,
  findRoadmapGroup,
  ROADMAP_UNASSIGNED_NAME,
} from "@/features/planning/lib/roadmap-groups";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";
import type {
  RoadmapDropTargetData,
  RoadmapFeatureDragData,
} from "@/features/planning/lib/roadmap-dnd-data";
import { useEpicDrop } from "@/features/planning/lib/use-epic-drop";
import { boardQueryOptions, epicsQueryOptions } from "@/features/planning/queries";
import { RoadmapArchivedEpics } from "./roadmap-archived-epics";
import { RoadmapDndProvider } from "./roadmap-dnd-context";
import type { RoadmapDragGhostCard } from "./roadmap-drag-ghost";
import { RoadmapDropStatus } from "./roadmap-drop-status";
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

const EMPTY_UNASSIGNED_GROUP: RoadmapGroup = {
  epicId: null,
  name: ROADMAP_UNASSIGNED_NAME,
  description: null,
  archived: false,
  counts: null,
  members: [],
  progress: { done: 0, total: 0 },
};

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
  const drop = useEpicDrop(projectId);
  const [dragSlug, setDragSlug] = useState<string | null>(null);
  const [overPlan, setOverPlan] = useState<{ epicId: string | null; index: number } | null>(null);

  const resolveGhostCard = useCallback(
    (slug: string): RoadmapDragGhostCard | null => {
      const item = board.data?.find((entry) => entry.slug === slug);
      if (item === undefined) {
        return null;
      }
      return {
        slug,
        number: formatFeatureNumber(slug, numbering.style, numbering.prefix),
        title: item.title,
        status: item.status,
      };
    },
    [board.data, numbering],
  );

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

  const handleOverChange = (
    drag: RoadmapFeatureDragData | null,
    target: RoadmapDropTargetData | null,
  ) => {
    if (drag === null || target === null) {
      setOverPlan(null);
      return;
    }
    const members = findRoadmapGroup(layout, target.epicId)?.members ?? [];
    const plan = planRoadmapDrop(drag, target, members);
    if (plan.kind !== "assign") {
      setOverPlan(null);
      return;
    }
    setOverPlan({
      epicId: target.epicId,
      index: roadmapIndicatorIndex(
        members,
        drag.slug,
        roadmapInsertionIndex(members, drag.slug, target),
      ),
    });
  };

  if (layout.columns.length === 0 && layout.unassigned === null && layout.archived.length === 0) {
    return <RoadmapEmptyState onCreateEpic={onCreateEpic} />;
  }

  const unassigned = layout.unassigned ?? (layout.columns.length > 0 ? EMPTY_UNASSIGNED_GROUP : null);

  return (
    <div className="space-y-4">
      <div className="flex justify-end">
        <Button size="sm" onClick={onCreateEpic}>
          New epic
        </Button>
      </div>
      <RoadmapDropStatus
        error={drop.dropError}
        move={drop.lastMove}
        onUndo={drop.undoMove}
        onDismissMove={drop.dismissMove}
        onDismissError={drop.clearDropError}
      />
      <RoadmapDndProvider
        onDrop={(drag, target) =>
          drop.applyDrop(
            planRoadmapDrop(
              drag,
              target,
              findRoadmapGroup(layout, target?.epicId ?? null)?.members ?? [],
            ),
          )
        }
        onDragChange={(drag) => setDragSlug(drag?.slug ?? null)}
        onOverChange={handleOverChange}
        resolveGhostCard={resolveGhostCard}
      >
        <div className="flex gap-4 overflow-x-auto pb-2">
          {layout.columns.map((group) => (
            <RoadmapEpicColumn
              key={group.epicId ?? group.name}
              group={group}
              projectId={projectId}
              numbering={numbering}
              estimateDisplay={estimateDisplay}
              dropIndex={overPlan !== null && overPlan.epicId === group.epicId ? overPlan.index : null}
            />
          ))}
          {unassigned !== null ? (
            <RoadmapEpicColumn
              key={unassigned.name}
              group={unassigned}
              projectId={projectId}
              numbering={numbering}
              estimateDisplay={estimateDisplay}
              dropIndex={
                overPlan !== null && overPlan.epicId === unassigned.epicId ? overPlan.index : null
              }
            />
          ) : null}
        </div>
        {layout.archived.length > 0 ? (
          <RoadmapArchivedEpics
            groups={layout.archived}
            projectId={projectId}
            numbering={numbering}
            estimateDisplay={estimateDisplay}
            dragActive={dragSlug !== null}
          />
        ) : null}
      </RoadmapDndProvider>
    </div>
  );
}
