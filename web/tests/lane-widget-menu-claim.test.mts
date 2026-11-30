import { strict as assert } from "node:assert";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { createJiti } from "jiti";
import { decideClaimAction } from "../src/features/planning/lib/claim-action.ts";
import type { ClaimStateCarrier } from "../src/features/planning/lib/claim-action.ts";
import type { LaneClaimRequests } from "../src/features/lanes/lib/use-feature-claim.ts";

const hook = () =>
  readFileSync(new URL("../src/features/lanes/lib/use-feature-claim.ts", import.meta.url), "utf8");
const menu = () =>
  readFileSync(new URL("../src/features/lanes/components/lane-widget-menu.tsx", import.meta.url), "utf8");
const widget = () =>
  readFileSync(new URL("../src/features/lanes/components/lane-feature-widget.tsx", import.meta.url), "utf8");
const laneCard = () =>
  readFileSync(new URL("../src/features/lanes/components/lane-card.tsx", import.meta.url), "utf8");
const laneBoard = () =>
  readFileSync(new URL("../src/features/lanes/components/lane-board.tsx", import.meta.url), "utf8");

const jiti = createJiti(import.meta.url, {
  jsx: { runtime: "automatic", importSource: "react" },
  alias: {
    // The planning barrel reaches the zerling sprites; node cannot load a PNG as a module.
    "@/shared/assets/zerlings": new URL("./fixtures/stub-zerlings.ts", import.meta.url).href,
    "@": new URL("../src/", import.meta.url).href,
  },
});
const { laneClaimView, HUMAN_CLAIM_IDENTITY } = await jiti.import(
  "../src/features/lanes/lib/use-feature-claim.ts",
);

const row = (overrides: Partial<ClaimStateCarrier> = {}): ClaimStateCarrier => ({
  claimedByAlias: null,
  claimedByVendor: null,
  claimState: null,
  claimedByHuman: false,
  ...overrides,
});

const request = (
  overrides: Partial<NonNullable<LaneClaimRequests["claim"]>> = {},
): NonNullable<LaneClaimRequests["claim"]> => ({
  isPending: false,
  isError: false,
  error: null,
  variables: undefined,
  ...overrides,
});

const view = (
  slug: string,
  claimRow: ClaimStateCarrier | null,
  overrides: Partial<LaneClaimRequests> = {},
) =>
  laneClaimView(slug, claimRow, {
    loading: false,
    claim: request(),
    release: request(),
    ...overrides,
  });

test("a held lane card reads Unclaim, a free one reads Claim — the same matrix the feature header uses", () => {
  assert.equal(view("042-demo", row()).action.label, "Claim");
  assert.equal(view("042-demo", row({ claimedByAlias: "tucker" })).action.label, "Unclaim");

  // The lanes menu is not a second state machine: every branch answers exactly what the shared decision says.
  for (const claimRow of [
    row(),
    row({ claimedByAlias: "tucker", claimedByVendor: "claude", claimState: "alive" }),
    row({ claimedByAlias: "board", claimedByVendor: "human", claimState: "alive", claimedByHuman: true }),
    row({ claimedByAlias: null }),
  ]) {
    assert.deepEqual(
      view("042-demo", claimRow, { loading: true }).action,
      decideClaimAction({ claim: claimRow, loading: true, pending: false }),
      "the lane verdict is decideClaimAction's verdict, field for field",
    );
  }
});

test("every claim state offers the release, including a live agent holder and a dead session", () => {
  for (const claimState of ["alive", "stale", "ended", "released"]) {
    const held = view("042-demo", row({
      claimedByAlias: "tucker",
      claimedByVendor: "claude",
      claimState,
    }));
    assert.equal(held.action.action, "unclaim", `${claimState} is releasable from the card`);
    assert.equal(held.action.disabled, false, `${claimState} is not gated`);
  }
});

test("a board row that has not arrived is a disabled item with a stated reason, never a missing item", () => {
  const loading = view("042-demo", null, { loading: true });
  assert.equal(loading.action.disabled, true);
  assert.match(loading.action.label, /Claim/);
  assert.match(loading.action.reason, /still loading/);

  assert.equal(view("042-demo", null).action.disabled, true);
  assert.match(view("042-demo", null).action.reason, /unavailable/);
});

test("an in-flight request locks only the card that asked", () => {
  const inflight = request({ isPending: true, variables: { slug: "042-demo" } });
  const held = row({ claimedByAlias: "tucker", claimedByVendor: "claude", claimState: "alive" });

  assert.equal(view("042-demo", held, { release: inflight }).action.disabled, true);
  assert.match(view("042-demo", held, { release: inflight }).action.reason, /in progress/);
  assert.equal(
    view("099-other", held, { release: inflight }).action.disabled,
    false,
    "a neighbour keeps its live action while one card is waiting",
  );
});

test("a failed release is reported on its own card only", () => {
  const failure = new Error("Feature 042-demo is claimed by tucker.");
  const failed = request({ isError: true, error: failure, variables: { slug: "042-demo" } });

  assert.equal(view("042-demo", row({ claimedByAlias: "tucker" }), { release: failed }).error, failure);
  assert.equal(view("099-other", row({ claimedByAlias: "tucker" }), { release: failed }).error, null);
  assert.equal(view("042-demo", row(), { claim: failed }).error, failure, "a refused claim reports too");
});

test("the lanes card releases through the shared planning mutations, never its own transport", () => {
  const source = hook();

  assert.ok(source.includes("usePlanningMutations(projectId)"), "the claim pair comes from planning");
  assert.ok(!source.includes("claimPlanningFeature"), "no parallel api call from the lanes side");
  assert.ok(!source.includes("fetch("), "and no raw fetch either");
  assert.ok(source.includes("claimFeature.mutate("), "claim rides the existing mutation");
  assert.ok(source.includes("unclaimFeature.mutate("), "release rides the existing mutation");
  assert.deepEqual(HUMAN_CLAIM_IDENTITY, { alias: "board", vendor: "human" });
});

test("a release from lanes invalidates the lanes roster next to the board row", () => {
  const source = hook();

  assert.ok(
    source.includes("lanesKeys.project(projectId)"),
    "the roster cache is refreshed or the ghost chip survives the click",
  );
  assert.ok(
    source.includes("{ onSuccess: refreshLanes }"),
    "the lanes key rides the shared mutation's success, not a second request",
  );

  const mutations = readFileSync(
    new URL("../src/features/planning/lib/use-planning.ts", import.meta.url),
    "utf8",
  );
  for (const name of ["claimFeature", "unclaimFeature"]) {
    const start = mutations.indexOf(`const ${name} = useMutation`);
    const body = mutations.slice(start, mutations.indexOf("\n  const ", start + 1));
    assert.ok(body.includes("planningKeys.board(projectId)"), `${name} refreshes the board row`);
  }
});

test("the menu item is a real menuitem whose label, name and state follow the decision", () => {
  const source = menu();

  assert.ok(source.includes("{claimAction.action.label}"), "one label source, not a second switch");
  assert.ok(source.includes("disabled={claimAction.action.disabled}"), "an in-flight card is disabled");
  assert.ok(source.includes("onClick={claimAction.run}"), "the item runs the decided action");
  assert.ok(source.includes("claimActionAriaLabel(claimAction.action, slug"), "the slug is in the name");
  assert.ok(source.includes("title={claimAction.action.reason}"), "the reason is reachable on hover");
  assert.ok(
    source.includes('aria-label={claimActionAriaLabel(claimAction.action, slug, title ?? slug)}'),
    "a card without a title still names the feature it acts on",
  );
  assert.ok(
    source.includes('aria-describedby={claimAction.action.disabled || claimAction.error !== null'),
    "a disabled item points at the description instead of going silent",
  );

  const item = source.slice(source.indexOf("onClick={claimAction.run}") - 220, source.indexOf("{claimAction.action.label}"));
  assert.ok(item.includes('role="menuitem"'), "the claim entry is announced as a menu item");
  assert.ok(!item.includes("onKeyDown"), "the item activates natively — the keyboard pins hold");
});

test("the readout stays as the description under the items and carries the failure", () => {
  const source = menu();

  assert.ok(source.includes('id={claimReadoutId}'), "the description is addressable");
  assert.ok(source.includes("held by ${claimAlias}"), "the holder line survives the rewrite");
  assert.ok(source.includes('"unclaimed"'), "a free card still says so");
  assert.ok(
    source.includes("<span className=\"mt-0.5 block text-danger\">{claimAction.error.message}</span>"),
    "a refused release is inline on the card, not a dialog and not a toast",
  );
});

test("both lane surfaces hand the widget a claim action built from the board row", () => {
  assert.ok(
    laneCard().includes("claim.forFeature(feature.slug, boardItem ?? null)"),
    "a lane feature reads its claim truth from the board row, an absent row is the unresolved state",
  );
  assert.ok(
    laneBoard().includes("claim.forFeature(item.slug, item)"),
    "the pool hands the same row type the board exposes",
  );
  assert.ok(laneBoard().includes("useFeatureClaim(projectId)"), "one controller per board");
  assert.ok(laneCard().includes("claim={claim}") && laneBoard().includes("claim={claim}"), "drilled, not re-created");
  assert.ok(widget().includes("claimAction={claimAction}"), "the widget passes the action through to its menu");
});
