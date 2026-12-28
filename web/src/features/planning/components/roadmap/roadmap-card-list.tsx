import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import type { PlanningFeatureBoardItem } from "@/features/planning/types";
import { RoadmapFeatureCard } from "./roadmap-feature-card";

interface RoadmapCardListProps {
  members: PlanningFeatureBoardItem[];
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
  fromEpicId: string | null;
  fromEpicName: string | null;
  dragDisabled?: boolean;
}

export function RoadmapCardList({
  members,
  projectId,
  numbering,
  estimateDisplay,
  fromEpicId,
  fromEpicName,
  dragDisabled = false,
}: RoadmapCardListProps) {
  if (members.length === 0) {
    return <p className="text-xs text-muted">No features yet.</p>;
  }

  return (
    <ul className="space-y-2">
      {members.map((item) => (
        <RoadmapFeatureCard
          key={item.slug}
          item={item}
          projectId={projectId}
          numbering={numbering}
          estimateDisplay={estimateDisplay}
          fromEpicId={fromEpicId}
          fromEpicName={fromEpicName}
          dragDisabled={dragDisabled}
        />
      ))}
    </ul>
  );
}
