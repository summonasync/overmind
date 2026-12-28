import type { ReactNode } from "react";
import { Badge } from "@/shared/ui/badge";
import { featureStatusTone } from "@/features/planning/lib/status-tone";
import { groupCounts, statusChips } from "@/features/planning/lib/roadmap-groups";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";

interface RoadmapGroupHeaderProps {
  group: RoadmapGroup;
  actions?: ReactNode;
}

export function RoadmapGroupHeader({ group, actions }: RoadmapGroupHeaderProps) {
  const counts = groupCounts(group);
  const percent =
    group.progress.total > 0
      ? Math.round((group.progress.done / group.progress.total) * 100)
      : 0;

  return (
    <div className="space-y-1.5">
      <div className="flex items-baseline justify-between gap-2">
        <h3 className="min-w-0 flex-1 truncate text-sm font-semibold text-foreground" title={group.name}>
          {group.name}
        </h3>
        {actions}
        <span
          className="shrink-0 font-mono text-xs text-muted"
          title={`${percent}% done`}
        >
          {group.progress.done}/{group.progress.total}
        </span>
      </div>
      <div
        className="h-1 overflow-hidden rounded-full bg-surface-raised"
        role="progressbar"
        aria-valuenow={percent}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-label={`${group.name} progress`}
        aria-valuetext={`${group.progress.done} of ${group.progress.total} features done`}
      >
        <div className="h-full bg-success" style={{ width: `${percent}%` }} />
      </div>
      <div className="flex flex-wrap gap-1">
        {statusChips(counts).map((chip) => (
          <Badge key={chip.status} tone={featureStatusTone(chip.status)}>
            {chip.status} {chip.count}
          </Badge>
        ))}
        {counts.awaitingHuman > 0 ? (
          <Badge tone="warning">awaiting human {counts.awaitingHuman}</Badge>
        ) : null}
      </div>
    </div>
  );
}
