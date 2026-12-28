"use client";

import { useQuery } from "@tanstack/react-query";
import { ErrorText } from "@/shared/ui/error-text";
import { epicsQueryOptions } from "@/features/planning/queries";
import { RoadmapEmptyState } from "./roadmap-empty-state";

interface RoadmapCanvasProps {
  projectId: string;
  onCreateEpic: () => void;
}

interface RoadmapColumnProps {
  name: string | null;
}

const SKELETON_COLUMN_COUNT = 3;
const SKELETON_CARD_COUNT = 2;

function RoadmapSkeletonCard() {
  return <div className="h-16 animate-pulse rounded-md bg-surface-raised" />;
}

function RoadmapColumn({ name }: RoadmapColumnProps) {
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

export function RoadmapCanvas({ projectId, onCreateEpic }: RoadmapCanvasProps) {
  const { data, isPending, error } = useQuery(epicsQueryOptions(projectId, { archived: false }));

  if (error) {
    return <ErrorText error={error} />;
  }

  if (isPending || data === undefined) {
    return (
      <div className="flex gap-4 overflow-x-auto pb-2">
        {Array.from({ length: SKELETON_COLUMN_COUNT }, (_, index) => (
          <RoadmapColumn key={index} name={null} />
        ))}
      </div>
    );
  }

  if (data.epics.length === 0) {
    return <RoadmapEmptyState onCreateEpic={onCreateEpic} />;
  }

  return (
    <div className="flex gap-4 overflow-x-auto pb-2">
      {data.epics.map((epic) => (
        <RoadmapColumn key={epic.id} name={epic.name} />
      ))}
    </div>
  );
}
