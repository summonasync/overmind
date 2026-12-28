import { strict as assert } from "node:assert";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const dndContext = () =>
  readFileSync(
    new URL("../src/features/planning/components/roadmap/roadmap-dnd-context.tsx", import.meta.url),
    "utf8",
  );
const canvas = () =>
  readFileSync(
    new URL("../src/features/planning/components/roadmap/roadmap-canvas.tsx", import.meta.url),
    "utf8",
  );
const archived = () =>
  readFileSync(
    new URL("../src/features/planning/components/roadmap/roadmap-archived-epics.tsx", import.meta.url),
    "utf8",
  );
const dropHook = () =>
  readFileSync(new URL("../src/features/planning/lib/use-epic-drop.ts", import.meta.url), "utf8");

test("archived epics render inside the drag context so their members can be dragged out", () => {
  const source = canvas();
  const provider = source.indexOf("<RoadmapDndProvider");
  const archivedSection = source.indexOf("<RoadmapArchivedEpics");
  const providerClose = source.indexOf("</RoadmapDndProvider>");
  assert.ok(provider !== -1 && archivedSection !== -1 && providerClose !== -1);
  assert.ok(
    provider < archivedSection && archivedSection < providerClose,
    "cards of archived epics must register with the same context as the live columns",
  );
  assert.ok(
    !archived().includes("dragDisabled"),
    "archived membership is not a dead end: the server validates only the target epic",
  );
  assert.ok(
    archived().includes("Drag a card onto a live epic column"),
    "the rescue path is discoverable, not hidden folklore",
  );
});

test("the drag context keeps its keyboard parity promise", () => {
  const context = dndContext();
  assert.ok(context.includes("PointerSensor"));
  assert.ok(
    context.includes("KeyboardSensor"),
    "the screen-reader instructions promise Space/Enter/arrows, so a keyboard sensor must be registered",
  );
});

test("the board fetch is cancelled before the optimistic preview lands", () => {
  const hook = dropHook();
  const cancel = hook.indexOf("await queryClient.cancelQueries({ queryKey: boardKey })");
  const snapshot = hook.indexOf("queryClient.getQueryData<PlanningFeatureBoardItem[]>(boardKey)");
  const preview = hook.indexOf("queryClient.setQueryData(boardKey, previewEpicAssignment(");
  assert.ok(cancel !== -1, "onMutate must settle the cancelled poll before reading the cache");
  assert.ok(cancel < snapshot && snapshot < preview, "cancel, then snapshot, then preview");
  assert.ok(hook.includes("onMutate: async"), "the cancel is awaited, not fire-and-forget");
});
