import type { PlanningFeatureBoardItem } from "../types.ts";

export type EpicAssignmentBody = {
  setEpic: true;
  epicId: string | null;
};

export type EpicMoveBody = EpicAssignmentBody & {
  setOrder: true;
  epicOrder: number | null;
};

// The wire cannot tell an absent key from an explicit null, so epic membership is scoped to the
// flag the same way the estimate triple is: under `setEpic` a null epicId clears the assignment,
// without the flag the stored membership stays hands-off. The order rides under `setOrder` with
// the same scoping — a move always carries both flags so epic and position land in one write.
export function epicAssignmentBody(epicId: string | null): EpicAssignmentBody {
  return { setEpic: true, epicId };
}

export function epicMoveBody(epicId: string | null, epicOrder: number | null): EpicMoveBody {
  return { setEpic: true, epicId, setOrder: true, epicOrder };
}

export function previewEpicMove(
  board: PlanningFeatureBoardItem[],
  slug: string,
  epicId: string | null,
  epicName: string | null,
  epicOrder: number | null,
): PlanningFeatureBoardItem[] {
  const dragged = board.find((item) => item.slug === slug);
  if (dragged === undefined) {
    return board;
  }
  return board.map((item) =>
    item.slug === slug ? { ...item, epicId, epicName, epicOrder } : item,
  );
}
