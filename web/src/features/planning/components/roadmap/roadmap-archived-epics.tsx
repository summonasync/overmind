import type { EstimateDisplayMode } from "@/shared/lib/estimate-display";
import type { ProjectNumbering } from "@/shared/lib/feature-number";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";
import { RoadmapCardList } from "./roadmap-card-list";
import { RoadmapGroupHeader } from "./roadmap-group-header";

interface RoadmapArchivedEpicsProps {
  groups: RoadmapGroup[];
  projectId: string;
  numbering: ProjectNumbering;
  estimateDisplay: EstimateDisplayMode;
}

export function RoadmapArchivedEpics({
  groups,
  projectId,
  numbering,
  estimateDisplay,
}: RoadmapArchivedEpicsProps) {
  return (
    <details className="rounded-lg border border-border bg-surface">
      <summary className="cursor-pointer px-3 py-2 text-sm font-medium text-muted hover:text-foreground">
        Archived epics ({groups.length})
      </summary>
      <div className="divide-y divide-border border-t border-border">
        {groups.map((group) => (
          <div key={group.epicId} className="space-y-3 p-3">
            <RoadmapGroupHeader group={group} />
            <RoadmapCardList
              members={group.members}
              projectId={projectId}
              numbering={numbering}
              estimateDisplay={estimateDisplay}
            />
          </div>
        ))}
      </div>
    </details>
  );
}
