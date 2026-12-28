import { cn } from "@/shared/lib/cn";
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
  dragActive?: boolean;
}

export function RoadmapArchivedEpics({
  groups,
  projectId,
  numbering,
  estimateDisplay,
  dragActive = false,
}: RoadmapArchivedEpicsProps) {
  return (
    <details
      className={cn(
        "rounded-lg border border-border bg-surface",
        dragActive && "pointer-events-none opacity-50",
      )}
    >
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
              fromEpicId={group.epicId}
              fromEpicName={group.name}
              dragDisabled
            />
          </div>
        ))}
      </div>
    </details>
  );
}
