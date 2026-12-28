import { strict as assert } from "node:assert";
import { readdirSync, readFileSync } from "node:fs";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import {
  EPIC_DESCRIPTION_MAX_LENGTH,
  EPIC_NAME_MAX_LENGTH,
  epicFormPayload,
  validateEpicForm,
} from "../src/features/planning/lib/epic-form.ts";
import { buildRoadmapLayout } from "../src/features/planning/lib/roadmap-groups.ts";
import type { PlanningEpicListItem, PlanningFeatureBoardItem } from "../src/features/planning/types.ts";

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

test("a blank or whitespace-only name is rejected", () => {
  assert.match(validateEpicForm({ name: "", description: "" })?.message ?? "", /required/i);
  assert.match(validateEpicForm({ name: "   ", description: "" })?.message ?? "", /required/i);
});

test("a name past the server cap is rejected, the cap itself passes", () => {
  const long = "a".repeat(EPIC_NAME_MAX_LENGTH + 1);
  assert.match(validateEpicForm({ name: long, description: "" })?.message ?? "", /200/);
  const exact = "a".repeat(EPIC_NAME_MAX_LENGTH);
  assert.equal(validateEpicForm({ name: exact, description: "" }), null);
});

test("a description past the server cap is rejected", () => {
  const long = "b".repeat(EPIC_DESCRIPTION_MAX_LENGTH + 1);
  assert.match(validateEpicForm({ name: "Alpha", description: long })?.message ?? "", /2000/);
  assert.equal(validateEpicForm({ name: "Alpha", description: "" }), null);
});

test("the payload trims the name and drops a blank description", () => {
  assert.deepEqual(epicFormPayload({ name: "  Alpha  ", description: "   " }), { name: "Alpha" });
  assert.deepEqual(epicFormPayload({ name: "Alpha", description: "" }), { name: "Alpha" });
});

test("the payload keeps a non-blank description trimmed so the PATCH cannot wipe it", () => {
  assert.deepEqual(epicFormPayload({ name: "Alpha", description: " Platform work " }), {
    name: "Alpha",
    description: "Platform work",
  });
});

test("the column layout carries the epic description for the inline editor", () => {
  const layout = buildRoadmapLayout([epic({ id: "epic-1", description: "Platform work" })], []);
  assert.equal(layout.columns[0]?.description, "Platform work");

  const ghosted = buildRoadmapLayout([], [row({ slug: "042-demo", epicId: null })]);
  assert.equal(ghosted.unassigned?.description, null);
});

const sourceFiles = (dir: URL): URL[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const child = entry.isDirectory() ? new URL(`${entry.name}/`, dir) : new URL(entry.name, dir);
    return entry.isDirectory() ? sourceFiles(child) : /\.(ts|tsx)$/.test(entry.name) ? [child] : [];
  });

test("no unarchive affordance exists anywhere in the web sources", () => {
  const files = sourceFiles(new URL("../src/", import.meta.url));
  assert.ok(files.length > 100, "the source walk came back empty");
  for (const file of files) {
    const source = readFileSync(fileURLToPath(file), "utf8");
    assert.doesNotMatch(source, /unarchive/i, `${file.pathname} mentions unarchive`);
  }
});
