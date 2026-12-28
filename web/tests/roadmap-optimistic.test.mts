import { strict as assert } from "node:assert";
import { test } from "node:test";
import {
  epicAssignmentBody,
  previewEpicAssignment,
} from "../src/features/planning/lib/roadmap-optimistic.ts";
import { planRoadmapDrop } from "../src/features/planning/lib/roadmap-drop-plan.ts";
import {
  roadmapColumnDroppableData,
  roadmapFeatureDragData,
} from "../src/features/planning/lib/roadmap-dnd-data.ts";
import { buildRoadmapLayout, ROADMAP_UNASSIGNED_NAME } from "../src/features/planning/lib/roadmap-groups.ts";
import type { PlanningEpicListItem, PlanningFeatureBoardItem } from "../src/features/planning/types.ts";

const row = (overrides: Partial<PlanningFeatureBoardItem>): PlanningFeatureBoardItem => ({
  slug: "042-demo",
  title: "Demo feature",
  briefExcerpt: null,
  status: "draft",
  phase: "drafting",
  priority: "p2",
  queuePosition: 1,
  isBlocked: false,
  version: 1,
  specStatus: null,
  planStatus: null,
  taskTotal: 0,
  taskDone: 0,
  updatedAt: "2026-10-04T12:00:00Z",
  claimedByAlias: null,
  claimedByVendor: null,
  claimedAt: null,
  claimState: null,
  claimedByHuman: false,
  epicId: null,
  epicName: null,
  ...overrides,
});

const epic = (overrides: Partial<PlanningEpicListItem>): PlanningEpicListItem => ({
  id: "epic-1",
  projectId: "p1",
  name: "Alpha",
  description: null,
  archived: false,
  createdAt: "2026-12-01T10:00:00Z",
  updatedAt: "2026-12-01T10:00:00Z",
  ...overrides,
});

test("an assign preview re-points the dropped row and copies it instead of mutating the cache", () => {
  const before = [
    row({ slug: "042-demo", epicId: null }),
    row({ slug: "043-other", epicId: "epic-1", epicName: "Alpha" }),
  ];
  const after = previewEpicAssignment(before, "042-demo", "epic-1", "Alpha");
  assert.equal(after[0]?.epicId, "epic-1");
  assert.equal(after[0]?.epicName, "Alpha");
  assert.equal(after[1]?.epicId, "epic-1", "rows outside the drag stay untouched");
  assert.notEqual(after[0], before[0]);
  assert.equal(before[0]?.epicId, null, "the array the cache holds stays untouched");
});

test("a drop onto No epic clears both epic fields of the row", () => {
  const before = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha" })];
  const after = previewEpicAssignment(before, "042-demo", null);
  assert.equal(after[0]?.epicId, null);
  assert.equal(after[0]?.epicName, null);
});

test("the preview is a no-op for a slug the board does not carry", () => {
  const before = [row({ slug: "042-demo" })];
  assert.equal(previewEpicAssignment(before, "999-ghost", "epic-1", "Alpha"), before);
});

test("the optimistic row is the rollback source of truth: the snapshot restores the pre-drop shape", () => {
  const snapshot = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha" })];
  const optimistic = previewEpicAssignment(snapshot, "042-demo", null);
  assert.notDeepEqual(optimistic, snapshot, "the optimistic view actually moved the row");
  const rolledBack = snapshot;
  assert.deepEqual(rolledBack, [
    row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha" }),
  ], "re-serving the untouched snapshot undoes the optimistic move");
});

test("after the preview the dragged card sits in exactly one roadmap column", () => {
  const epics = [epic({ id: "epic-1", name: "Alpha" }), epic({ id: "epic-2", name: "Beta" })];
  const board = [
    row({ slug: "042-demo", epicId: "epic-1" }),
    row({ slug: "043-other", epicId: "epic-2" }),
  ];
  const moved = previewEpicAssignment(board, "042-demo", "epic-2", "Beta");
  const layout = buildRoadmapLayout(epics, moved);
  const homes = [...layout.columns, layout.unassigned].filter(
    (group) => group !== null && group.members.some((item) => item.slug === "042-demo"),
  );
  assert.equal(homes.length, 1);
  assert.equal(homes[0]?.epicId, "epic-2");
});

test("the wire body carries the flag with a null epicId when clearing, a guid when assigning", () => {
  assert.deepEqual(epicAssignmentBody("epic-1"), { setEpic: true, epicId: "epic-1" });
  assert.deepEqual(epicAssignmentBody(null), { setEpic: true, epicId: null });
});

test("an undo preview walks the row back to its origin epic", () => {
  const snapshot = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha" })];
  const moved = previewEpicAssignment(snapshot, "042-demo", "epic-2", "Beta");
  const undone = previewEpicAssignment(moved, "042-demo", "epic-1", "Alpha");
  assert.deepEqual(undone, snapshot);
});

test("a cross-column drop plans an assign with the target epic", () => {
  const drag = roadmapFeatureDragData("042-demo", "epic-1", "Alpha");
  const target = roadmapColumnDroppableData("epic-2", "Beta");
  assert.deepEqual(planRoadmapDrop(drag, target), {
    kind: "assign",
    slug: "042-demo",
    epicId: "epic-2",
    epicName: "Beta",
  });
});

test("a drop onto No epic plans an assign with a null epicId", () => {
  const drag = roadmapFeatureDragData("042-demo", "epic-1", "Alpha");
  const target = roadmapColumnDroppableData(null, ROADMAP_UNASSIGNED_NAME);
  assert.deepEqual(planRoadmapDrop(drag, target), {
    kind: "assign",
    slug: "042-demo",
    epicId: null,
    epicName: ROADMAP_UNASSIGNED_NAME,
  });
});

test("a drop onto the origin column or outside any column skips the write", () => {
  const drag = roadmapFeatureDragData("042-demo", "epic-1", "Alpha");
  assert.equal(planRoadmapDrop(drag, roadmapColumnDroppableData("epic-1", "Alpha")).kind, "skip");
  assert.equal(planRoadmapDrop(drag, null).kind, "skip");
  assert.equal(planRoadmapDrop(null, roadmapColumnDroppableData("epic-2", "Beta")).kind, "skip");
  const unassignedDrag = roadmapFeatureDragData("042-demo", null, ROADMAP_UNASSIGNED_NAME);
  assert.equal(
    planRoadmapDrop(unassignedDrag, roadmapColumnDroppableData(null, ROADMAP_UNASSIGNED_NAME)).kind,
    "skip",
  );
});
