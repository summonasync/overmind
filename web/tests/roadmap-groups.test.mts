import { strict as assert } from "node:assert";
import { test } from "node:test";
import {
  ROADMAP_UNASSIGNED_NAME,
  buildRoadmapLayout,
  compareRoadmapMembers,
  deriveEpicCounts,
  epicCountsProgress,
  epicCountsTotal,
  findRoadmapGroup,
  groupBoardByEpic,
  groupCounts,
  memberProgress,
  statusChips,
} from "../src/features/planning/lib/roadmap-groups.ts";
import type { PlanningEpicCounts, PlanningEpicListItem } from "../src/features/planning/types.ts";
import type { PlanningFeatureBoardItem } from "../src/features/planning/types.ts";

const epic = (overrides: Partial<PlanningEpicListItem>): PlanningEpicListItem => ({
  id: "epic-1",
  projectId: "p1",
  name: "Alpha",
  description: null,
  archived: false,
  createdAt: "2026-12-01T10:00:00Z",
  updatedAt: "2026-12-01T10:00:00Z",
  counts: { draft: 0, ready: 0, inProgress: 0, review: 0, done: 0, awaitingHuman: 0 },
  ...overrides,
});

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
  ...overrides,
});

const counts = (overrides: Partial<PlanningEpicCounts>): PlanningEpicCounts => ({
  draft: 0,
  ready: 0,
  inProgress: 0,
  review: 0,
  done: 0,
  awaitingHuman: 0,
  ...overrides,
});

test("awaitingHuman is an overlay and never adds to the counts total", () => {
  assert.equal(
    epicCountsTotal(counts({ draft: 1, ready: 1, inProgress: 1, review: 1, done: 2, awaitingHuman: 3 })),
    6,
  );
});

test("epicCountsProgress reads done over the status total", () => {
  assert.deepEqual(epicCountsProgress(counts({ done: 2, ready: 1 })), { done: 2, total: 3 });
  assert.deepEqual(epicCountsProgress(counts({})), { done: 0, total: 0 });
});

test("epicCountsProgress returns null without counts", () => {
  assert.equal(epicCountsProgress(null), null);
  assert.equal(epicCountsProgress(undefined), null);
});

test("memberProgress counts done rows over members", () => {
  const items = [
    row({ slug: "001-a", status: "done" }),
    row({ slug: "002-b", status: "inProgress" }),
    row({ slug: "003-c", status: "done" }),
  ];
  assert.deepEqual(memberProgress(items), { done: 2, total: 3 });
  assert.deepEqual(memberProgress([]), { done: 0, total: 0 });
});

test("derived counts match the status buckets and never report awaitingHuman", () => {
  const derived = deriveEpicCounts([
    row({ slug: "001-a", status: "review" }),
    row({ slug: "002-b", status: "done" }),
    row({ slug: "003-c", status: "review" }),
  ]);
  assert.deepEqual(derived, counts({ review: 2, done: 1 }));
});

test("status chips drop empty buckets and keep the canonical status order", () => {
  const chips = statusChips(counts({ done: 3, draft: 1, inProgress: 2 }));
  assert.deepEqual(
    chips.map((chip) => chip.status),
    ["draft", "inProgress", "done"],
  );
  assert.deepEqual(
    chips.map((chip) => chip.count),
    [1, 2, 3],
  );
});

test("board rows group under their epic in queue order", () => {
  const buckets = groupBoardByEpic(
    [
      row({ slug: "003-late", epicId: "epic-1", priority: "p1", queuePosition: 9 }),
      row({ slug: "001-early", epicId: "epic-1", priority: "p1", queuePosition: 2 }),
      row({ slug: "002-other", epicId: "epic-2" }),
    ],
    new Set(["epic-1", "epic-2"]),
  );

  assert.deepEqual(buckets.get("epic-1")?.map((item) => item.slug), ["001-early", "003-late"]);
  assert.deepEqual(buckets.get("epic-2")?.map((item) => item.slug), ["002-other"]);
});

test("an explicit epicOrder renders above a better queue position", () => {
  assert.ok(compareRoadmapMembers(
    row({ slug: "042-low", epicOrder: 5000, queuePosition: 99 }),
    row({ slug: "043-top", epicOrder: null, queuePosition: 1 }),
  ) < 0);
});

test("ordered members sort by epicOrder asc, unordered members trail by queue position", () => {
  const members = [
    row({ slug: "044-tail", epicOrder: null, queuePosition: 7 }),
    row({ slug: "043-second", epicOrder: 200, queuePosition: 9 }),
    row({ slug: "042-first", epicOrder: 100, queuePosition: 8 }),
    row({ slug: "045-tail", epicOrder: null, queuePosition: 2 }),
  ];
  assert.deepEqual(
    [...members].sort(compareRoadmapMembers).map((item) => item.slug),
    ["042-first", "043-second", "045-tail", "044-tail"],
  );
});

test("equal orders and equal queue positions fall back to the slug", () => {
  assert.ok(compareRoadmapMembers(
    row({ slug: "042-a", epicOrder: 100, queuePosition: 5 }),
    row({ slug: "043-b", epicOrder: 100, queuePosition: 5 }),
  ) < 0);
  assert.ok(compareRoadmapMembers(
    row({ slug: "042-a", queuePosition: 5 }),
    row({ slug: "043-b", queuePosition: 5 }),
  ) < 0);
});

test("grouping renders the ordered block first and the queue tail behind it", () => {
  const buckets = groupBoardByEpic(
    [
      row({ slug: "043-unordered", epicId: "epic-1", queuePosition: 1 }),
      row({ slug: "042-ordered", epicId: "epic-1", epicOrder: 100, queuePosition: 9 }),
    ],
    new Set(["epic-1"]),
  );
  assert.deepEqual(
    buckets.get("epic-1")?.map((item) => item.slug),
    ["042-ordered", "043-unordered"],
  );
});

test("rows with no epic or a dead epic id fold into the unassigned bucket", () => {
  const buckets = groupBoardByEpic(
    [
      row({ slug: "001-plain", epicId: null }),
      row({ slug: "002-ghost", epicId: "epic-gone" }),
      row({ slug: "003-assigned", epicId: "epic-1" }),
    ],
    new Set(["epic-1"]),
  );

  assert.equal(buckets.size, 2);
  assert.deepEqual(
    buckets.get(null)?.map((item) => item.slug),
    ["001-plain", "002-ghost"],
  );
});

test("groupCounts prefers the epics rollup over derived member counts", () => {
  const withCounts = buildRoadmapLayout(
    [epic({ id: "epic-1", counts: counts({ done: 2, ready: 1, awaitingHuman: 1 }) })],
    [row({ slug: "001-a", epicId: "epic-1", status: "done" })],
  );
  assert.deepEqual(groupCounts(withCounts.columns[0]), counts({ done: 2, ready: 1, awaitingHuman: 1 }));

  const withoutCounts = buildRoadmapLayout(
    [epic({ id: "epic-1", counts: undefined })],
    [
      row({ slug: "001-a", epicId: "epic-1", status: "review" }),
      row({ slug: "002-b", epicId: "epic-1", status: "done" }),
    ],
  );
  assert.deepEqual(groupCounts(withoutCounts.columns[0]), counts({ review: 1, done: 1 }));
});

test("layout keeps active columns in list order and leaves archived out of them", () => {
  const layout = buildRoadmapLayout(
    [
      epic({ id: "epic-2", name: "Beta" }),
      epic({ id: "epic-1", name: "Alpha", archived: true }),
      epic({ id: "epic-3", name: "Gamma" }),
    ],
    [],
  );

  assert.deepEqual(
    layout.columns.map((group) => group.name),
    ["Beta", "Gamma"],
  );
  assert.deepEqual(layout.archived, []);
  assert.equal(layout.unassigned, null);
});

test("column progress comes from the counts rollup, not the board rows", () => {
  const layout = buildRoadmapLayout(
    [epic({ id: "epic-1", counts: counts({ done: 5, draft: 2, review: 1 }) })],
    [
      row({ slug: "001-a", epicId: "epic-1", status: "done" }),
      row({ slug: "002-b", epicId: "epic-1", status: "done" }),
    ],
  );

  assert.deepEqual(layout.columns[0].progress, { done: 5, total: 8 });
  assert.equal(layout.columns[0].members.length, 2);
});

test("unassigned pseudo-column carries the board rows without an epic", () => {
  const layout = buildRoadmapLayout(
    [epic({ id: "epic-1", name: "Alpha" })],
    [
      row({ slug: "001-assigned", epicId: "epic-1", status: "inProgress" }),
      row({ slug: "002-plain", epicId: null, status: "done" }),
      row({ slug: "003-ghost", epicId: "epic-gone", status: "draft" }),
    ],
  );

  assert.equal(layout.unassigned !== null, true);
  assert.equal(layout.unassigned?.name, ROADMAP_UNASSIGNED_NAME);
  assert.equal(layout.unassigned?.epicId, null);
  assert.equal(layout.unassigned?.counts, null);
  assert.deepEqual(
    layout.unassigned?.members.map((item) => item.slug),
    ["002-plain", "003-ghost"],
  );
  assert.deepEqual(layout.unassigned?.progress, { done: 1, total: 2 });
});

test("no board rows without an epic means no unassigned column", () => {
  const layout = buildRoadmapLayout([epic({ id: "epic-1" })], [row({ epicId: "epic-1" })]);
  assert.equal(layout.unassigned, null);
});

test("archived tail lists only archived epics that still have members", () => {
  const layout = buildRoadmapLayout(
    [
      epic({ id: "epic-1", name: "Alpha", archived: true, counts: undefined }),
      epic({ id: "epic-2", name: "Beta", archived: true }),
    ],
    [
      row({ slug: "001-a", epicId: "epic-1", status: "done" }),
      row({ slug: "002-b", epicId: "epic-1", status: "review" }),
    ],
  );

  assert.deepEqual(
    layout.archived.map((group) => group.name),
    ["Alpha"],
  );
  assert.deepEqual(layout.archived[0].progress, { done: 1, total: 2 });
  assert.equal(layout.archived[0].members.length, 2);
});

test("archived counts ride the rollup the same way active counts do", () => {
  const layout = buildRoadmapLayout(
    [epic({ id: "epic-1", archived: true, counts: counts({ done: 4 }) })],
    [row({ slug: "001-a", epicId: "epic-1", status: "done" })],
  );

  assert.deepEqual(layout.archived[0].progress, { done: 4, total: 4 });
});

test("a project without epics and without rows yields a fully empty layout", () => {
  const layout = buildRoadmapLayout([], []);
  assert.deepEqual(layout, { columns: [], unassigned: null, archived: [] });
});

test("findRoadmapGroup resolves live columns, the unassigned bucket and the archived tail", () => {
  const layout = buildRoadmapLayout(
    [
      epic({ id: "epic-1", name: "Alpha" }),
      epic({ id: "epic-2", name: "Beta", archived: true }),
    ],
    [
      row({ slug: "042-a", epicId: "epic-1" }),
      row({ slug: "043-b", epicId: "epic-2" }),
      row({ slug: "044-c", epicId: null }),
    ],
  );

  assert.equal(findRoadmapGroup(layout, "epic-1")?.name, "Alpha");
  assert.equal(findRoadmapGroup(layout, "epic-2")?.name, "Beta");
  assert.deepEqual(
    findRoadmapGroup(layout, null)?.members.map((item) => item.slug) ?? null,
    ["044-c"],
  );
  assert.equal(findRoadmapGroup(layout, "epic-gone"), null);
});
