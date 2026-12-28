import { Button } from "@/shared/ui/button";
import { EmptyState } from "@/shared/ui/empty-state";

interface RoadmapEmptyStateProps {
  onCreateEpic: () => void;
}

export function RoadmapEmptyState({ onCreateEpic }: RoadmapEmptyStateProps) {
  return (
    <EmptyState
      title="No epics yet"
      hint="Group features under an epic and the roadmap columns will follow."
      action={<Button onClick={onCreateEpic}>Create epic</Button>}
    />
  );
}
