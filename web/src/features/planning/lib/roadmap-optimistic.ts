import type { PlanningFeatureBoardItem } from "../types.ts";

export type EpicAssignmentBody = {
  setEpic: true;
  epicId: string | null;
};

// The wire cannot tell an absent key from an explicit null, so epic membership is scoped to the
// flag the same way the estimate triple is: under `setEpic` a null epicId clears the assignment,
// without the flag the stored membership stays hands-off.
export function epicAssignmentBody(epicId: string | null): EpicAssignmentBody {
  return { setEpic: true, epicId };
}

export function previewEpicAssignment(
  board: PlanningFeatureBoardItem[],
  slug: string,
  epicId: string | null,
  epicName: string | null = null,
): PlanningFeatureBoardItem[] {
  const dragged = board.find((item) => item.slug === slug);
  if (dragged === undefined) {
    return board;
  }
  return board.map((item) =>
    item.slug === slug ? { ...item, epicId, epicName } : item,
  );
}
