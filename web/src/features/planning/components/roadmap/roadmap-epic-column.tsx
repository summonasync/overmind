import { cn } from "@/shared/lib/cn";
import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";
import { RoadmapCardList } from "./roadmap-card-list";
import { RoadmapGroupHeader } from "./roadmap-group-header";

interface RoadmapEpicColumnProps {
  group: RoadmapGroup;
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
}

export function RoadmapEpicColumn({
  group,
  projectId,
  numbering,
  estimateDisplay,
}: RoadmapEpicColumnProps) {
  return (
    <section
      className={cn(
        "flex w-72 shrink-0 flex-col gap-3 rounded-lg border border-border bg-surface p-3",
        group.epicId === null && "border-dashed",
      )}
    >
      <RoadmapGroupHeader group={group} />
      <RoadmapCardList
        members={group.members}
        projectId={projectId}
        numbering={numbering}
        estimateDisplay={estimateDisplay}
      />
    </section>
  );
}
