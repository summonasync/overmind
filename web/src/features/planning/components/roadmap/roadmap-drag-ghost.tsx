import { Badge } from "@/shared/ui/badge";
import { featureStatusTone } from "@/features/planning/lib/status-tone";
import type { PlanningFeatureStatus } from "@/features/planning/types";

export interface RoadmapDragGhostCard {
  slug: string;
  number: string | null;
  title: string | null;
  status: PlanningFeatureStatus;
}

interface RoadmapDragGhostProps {
  card: RoadmapDragGhostCard;
}

export function RoadmapDragGhost({ card }: RoadmapDragGhostProps) {
  const label = card.title ?? card.slug;
  return (
    <div
      data-roadmap-drag-ghost={card.slug}
      aria-hidden="true"
      className="pointer-events-none w-72 scale-105 rounded-md border border-primary/60 border-l-2 border-l-primary/60 bg-surface p-2.5 opacity-90 shadow-lg"
    >
      <div className="flex min-w-0 items-center gap-1.5">
        {card.number !== null ? (
          <span className="shrink-0 font-mono text-xs font-semibold text-primary">{card.number}</span>
        ) : null}
        <span className="min-w-0 truncate text-sm font-semibold text-foreground">{label}</span>
        <Badge tone={featureStatusTone(card.status)}>{card.status}</Badge>
      </div>
    </div>
  );
}
