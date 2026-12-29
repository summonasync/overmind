import { strict as assert } from "node:assert";
import { test } from "node:test";
import {
  epicAssignmentBody,
  epicMoveBody,
  previewEpicMove,
} from "../src/features/planning/lib/roadmap-optimistic.ts";
import {
  planRoadmapDrop,
  roadmapIndicatorIndex,
  roadmapInsertionIndex,
} from "../src/features/planning/lib/roadmap-drop-plan.ts";
import {
  roadmapCardDroppableData,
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
  const after = previewEpicMove(before, "042-demo", "epic-1", "Alpha", 15);
  assert.equal(after[0]?.epicId, "epic-1");
  assert.equal(after[0]?.epicName, "Alpha");
  assert.equal(after[0]?.epicOrder, 15);
  assert.equal(after[1]?.epicId, "epic-1", "rows outside the drag stay untouched");
  assert.notEqual(after[0], before[0]);
  assert.equal(before[0]?.epicId, null, "the array the cache holds stays untouched");
});

test("a drop onto No epic clears the epic fields and the carried order of the row", () => {
  const before = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha", epicOrder: 40 })];
  const after = previewEpicMove(before, "042-demo", null, null, null);
  assert.equal(after[0]?.epicId, null);
  assert.equal(after[0]?.epicName, null);
  assert.equal(after[0]?.epicOrder, null);
});

test("the preview is a no-op for a slug the board does not carry", () => {
  const before = [row({ slug: "042-demo" })];
  assert.equal(previewEpicMove(before, "999-ghost", "epic-1", "Alpha", 15), before);
});

test("the optimistic row is the rollback source of truth: the snapshot restores the pre-drop shape", () => {
  const snapshot = [
    row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha", epicOrder: 30 }),
  ];
  const optimistic = previewEpicMove(snapshot, "042-demo", null, null, null);
  assert.notDeepEqual(optimistic, snapshot, "the optimistic view actually moved the row");
  const rolledBack = snapshot;
  assert.deepEqual(rolledBack, [
    row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha", epicOrder: 30 }),
  ], "re-serving the untouched snapshot undoes the optimistic move, order included");
});

test("after the preview the dragged card sits in exactly one roadmap column", () => {
  const epics = [epic({ id: "epic-1", name: "Alpha" }), epic({ id: "epic-2", name: "Beta" })];
  const board = [
    row({ slug: "042-demo", epicId: "epic-1" }),
    row({ slug: "043-other", epicId: "epic-2" }),
  ];
  const moved = previewEpicMove(board, "042-demo", "epic-2", "Beta", 10);
  const layout = buildRoadmapLayout(epics, moved);
  const homes = [...layout.columns, layout.unassigned].filter(
    (group) => group !== null && group.members.some((item) => item.slug === "042-demo"),
  );
  assert.equal(homes.length, 1);
  assert.equal(homes[0]?.epicId, "epic-2");
});

test("an ordered preview row renders above the unordered tail of its column", () => {
  const epics = [epic({ id: "epic-1", name: "Alpha" })];
  const board = [
    row({ slug: "042-plain", epicId: "epic-1", queuePosition: 1 }),
    row({ slug: "043-late", epicId: "epic-1", queuePosition: 2 }),
  ];
  const moved = previewEpicMove(board, "042-plain", "epic-1", "Alpha", 5000);
  const layout = buildRoadmapLayout(epics, moved);
  assert.deepEqual(
    layout.columns[0]?.members.map((item) => item.slug),
    ["042-plain", "043-late"],
    "explicit order wins even against a better queue position",
  );
});

test("the wire body carries epic and position under their flags in one write", () => {
  assert.deepEqual(epicMoveBody("epic-1", 15), {
    setEpic: true,
    epicId: "epic-1",
    setOrder: true,
    epicOrder: 15,
  });
  assert.deepEqual(epicMoveBody(null, null), {
    setEpic: true,
    epicId: null,
    setOrder: true,
    epicOrder: null,
  });
  assert.deepEqual(epicAssignmentBody("epic-1"), { setEpic: true, epicId: "epic-1" });
});

test("an undo preview walks the row back to its origin epic and origin order", () => {
  const snapshot = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha", epicOrder: 30 })];
  const moved = previewEpicMove(snapshot, "042-demo", "epic-2", "Beta", 4000);
  const undone = previewEpicMove(moved, "042-demo", "epic-1", "Alpha", 30);
  assert.deepEqual(undone, snapshot);
});

test("an undo into an unordered origin clears the order the move had set", () => {
  const unordered = [row({ slug: "042-demo", epicId: "epic-1", epicName: "Alpha", epicOrder: null })];
  const moved = previewEpicMove(unordered, "042-demo", "epic-1", "Alpha", 4000);
  const undone = previewEpicMove(moved, "042-demo", "epic-1", "Alpha", null);
  assert.deepEqual(undone, unordered);
});

const orderedColumn = (): PlanningFeatureBoardItem[] => [
  row({ slug: "042-a", epicId: "epic-1", epicName: "Alpha", epicOrder: 100, queuePosition: 1 }),
  row({ slug: "043-b", epicId: "epic-1", epicName: "Alpha", epicOrder: 200, queuePosition: 2 }),
  row({ slug: "044-c", epicId: "epic-1", epicName: "Alpha", epicOrder: 300, queuePosition: 3 }),
];

test("a cross-column drop plans an assign with the target epic and a midpoint order", () => {
  const drag = roadmapFeatureDragData("050-x", "epic-2", "Beta");
  const target = roadmapCardDroppableData("043-b", "epic-1", "Alpha");
  assert.deepEqual(planRoadmapDrop(drag, target, orderedColumn()), {
    kind: "assign",
    slug: "050-x",
    epicId: "epic-1",
    epicName: "Alpha",
    epicOrder: 150,
  });
});

test("a cross-column drop onto the column body appends past the last order", () => {
  const drag = roadmapFeatureDragData("050-x", "epic-2", "Beta");
  const target = roadmapColumnDroppableData("epic-1", "Alpha");
  assert.deepEqual(planRoadmapDrop(drag, target, orderedColumn()), {
    kind: "assign",
    slug: "050-x",
    epicId: "epic-1",
    epicName: "Alpha",
    epicOrder: 1300,
  });
});

test("a drop onto No epic plans an assign that carries no order", () => {
  const drag = roadmapFeatureDragData("042-a", "epic-1", "Alpha");
  const target = roadmapColumnDroppableData(null, ROADMAP_UNASSIGNED_NAME);
  assert.deepEqual(planRoadmapDrop(drag, target, orderedColumn()), {
    kind: "assign",
    slug: "042-a",
    epicId: null,
    epicName: ROADMAP_UNASSIGNED_NAME,
    epicOrder: null,
  });
});

test("a within-column drop between neighbors repositions with a fresh midpoint", () => {
  const drag = roadmapFeatureDragData("042-a", "epic-1", "Alpha");
  const target = roadmapCardDroppableData("044-c", "epic-1", "Alpha");
  assert.deepEqual(planRoadmapDrop(drag, target, orderedColumn()), {
    kind: "assign",
    slug: "042-a",
    epicId: "epic-1",
    epicName: "Alpha",
    epicOrder: 250,
  });
});

test("a within-column drop that renders identically skips the write", () => {
  assert.equal(
    planRoadmapDrop(
      roadmapFeatureDragData("043-b", "epic-1", "Alpha"),
      roadmapCardDroppableData("044-c", "epic-1", "Alpha"),
      orderedColumn(),
    ).kind,
    "skip",
    "taking the successor's place is where you already render",
  );
  assert.equal(
    planRoadmapDrop(
      roadmapFeatureDragData("044-c", "epic-1", "Alpha"),
      roadmapColumnDroppableData("epic-1", "Alpha"),
      orderedColumn(),
    ).kind,
    "skip",
    "the tail slot of your own column is where you already sit",
  );
});

test("a drop onto the dragged card itself or outside any column skips the write", () => {
  const drag = roadmapFeatureDragData("043-b", "epic-1", "Alpha");
  assert.equal(
    planRoadmapDrop(drag, roadmapCardDroppableData("043-b", "epic-1", "Alpha"), orderedColumn()).kind,
    "skip",
  );
  assert.equal(planRoadmapDrop(drag, null, orderedColumn()).kind, "skip");
  assert.equal(planRoadmapDrop(null, roadmapColumnDroppableData("epic-1", "Alpha"), orderedColumn()).kind, "skip");
});

test("a drop into the unordered zone leaves the card unordered", () => {
  const mixed = [
    ...orderedColumn(),
    row({ slug: "047-u1", epicId: "epic-1", epicName: "Alpha", queuePosition: 4 }),
    row({ slug: "048-u2", epicId: "epic-1", epicName: "Alpha", queuePosition: 5 }),
  ];
  const drag = roadmapFeatureDragData("043-b", "epic-1", "Alpha");
  const plan = planRoadmapDrop(drag, roadmapCardDroppableData("048-u2", "epic-1", "Alpha"), mixed);
  assert.equal(plan.kind, "assign");
  assert.equal(plan.kind === "assign" ? plan.epicOrder : null, null);
});

test("a drop into a column without explicit orders stays unordered", () => {
  const unordered = [
    row({ slug: "052-a", epicId: "epic-1", epicName: "Alpha", queuePosition: 1 }),
    row({ slug: "053-b", epicId: "epic-1", epicName: "Alpha", queuePosition: 2 }),
  ];
  const drag = roadmapFeatureDragData("050-x", "epic-2", "Beta");
  const plan = planRoadmapDrop(drag, roadmapCardDroppableData("053-b", "epic-1", "Alpha"), unordered);
  assert.equal(plan.kind, "assign");
  assert.equal(plan.kind === "assign" ? plan.epicOrder : null, null);
});

test("the insertion index runs over the column without the dragged card", () => {
  const members = orderedColumn();
  assert.equal(roadmapInsertionIndex(members, "043-b", roadmapCardDroppableData("044-c", "epic-1", "Alpha")), 1);
  assert.equal(roadmapInsertionIndex(members, "043-b", roadmapColumnDroppableData("epic-1", "Alpha")), 2);
  assert.equal(roadmapInsertionIndex(members, "043-b", null), 2);
  assert.equal(roadmapInsertionIndex(members, "999-ghost", roadmapCardDroppableData("043-b", "epic-1", "Alpha")), 1);
});

test("the indicator index maps the planned slot onto the rendered list", () => {
  const members = orderedColumn();
  assert.equal(roadmapIndicatorIndex(members, "050-x", 1), 1, "a foreign drag maps one to one");
  assert.equal(
    roadmapIndicatorIndex(members, "042-a", 1),
    2,
    "a slot behind the dragged card shifts past its rendered position",
  );
  assert.equal(roadmapIndicatorIndex(members, "044-c", 1), 1);
  assert.equal(roadmapIndicatorIndex(members, "044-c", 2), 2);
});
