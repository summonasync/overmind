import { Fragment } from "react";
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
  indicatorIndex?: number | null;
}

export function RoadmapCardList({
  members,
  projectId,
  numbering,
  estimateDisplay,
  fromEpicId,
  fromEpicName,
  indicatorIndex = null,
}: RoadmapCardListProps) {
  if (members.length === 0) {
    return (
      <>
        {indicatorIndex === 0 ? <RoadmapDropLine /> : null}
        <p className="text-xs text-muted">No features yet.</p>
      </>
    );
  }

  return (
    <ul className="space-y-2">
      {members.map((item, at) => (
        <Fragment key={item.slug}>
          {indicatorIndex === at ? <RoadmapDropLine /> : null}
          <RoadmapFeatureCard
            item={item}
            projectId={projectId}
            numbering={numbering}
            estimateDisplay={estimateDisplay}
            fromEpicId={fromEpicId}
            fromEpicName={fromEpicName}
          />
        </Fragment>
      ))}
      {indicatorIndex === members.length ? <RoadmapDropLine /> : null}
    </ul>
  );
}

function RoadmapDropLine() {
  return (
    <li aria-hidden className="h-0.5 rounded-full bg-primary">
      <span className="sr-only">Card will land here</span>
    </li>
  );
}
