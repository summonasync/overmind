import { strict as assert } from "node:assert";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import React from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { createJiti } from "jiti";
import {
  claimActionAriaLabel,
  decideClaimAction,
  dispatchClaimAction,
  type ClaimStateCarrier,
} from "../src/features/planning/lib/claim-action.ts";

const workspace = () =>
  readFileSync(
    new URL("../src/features/planning/components/feature-workspace.tsx", import.meta.url),
    "utf8",
  );
const panel = () =>
  readFileSync(
    new URL("../src/pages/planning-page/ui/feature-overview-panel.tsx", import.meta.url),
    "utf8",
  );

const jiti = createJiti(import.meta.url, {
  jsx: { runtime: "automatic", importSource: "react" },
  alias: { "@": new URL("../src/", import.meta.url).href },
});
const { ClaimActionControl } = await jiti.import(
  "../src/features/planning/components/claim-action-control.tsx",
);

const render = (action: ReturnType<typeof decideClaimAction>) =>
  renderToStaticMarkup(
    React.createElement(ClaimActionControl, {
      slug: "276-force-unclaim",
      title: "Force unclaim in the UI",
      action,
      onClaim: () => {},
      onUnclaim: () => {},
    }),
  );

const claim = (overrides: Partial<ClaimStateCarrier> = {}): ClaimStateCarrier => ({
  claimedByAlias: null,
  claimedByVendor: null,
  claimState: null,
  claimedByHuman: false,
  ...overrides,
});

test("a free feature on a resolved board offers Claim", () => {
  assert.deepEqual(decideClaimAction({ claim: claim(), loading: false, pending: false }), {
    label: "Claim",
    action: "claim",
    disabled: false,
    holder: null,
    reason: "Take the claim as the human board session.",
  });
});

test("a feature held by a live agent session offers Unclaim and names the holder", () => {
  const action = decideClaimAction({
    claim: claim({
      claimedByAlias: "tucker",
      claimedByVendor: "claude",
      claimState: "alive",
    }),
    loading: false,
    pending: false,
  });

  assert.equal(action.label, "Unclaim");
  assert.equal(action.action, "unclaim");
  assert.equal(action.disabled, false);
  assert.equal(action.holder, "tucker (claude)");
  assert.match(action.reason, /live agent session/);
});

test("a human-held claim is released too, without the agent wording", () => {
  const action = decideClaimAction({
    claim: claim({
      claimedByAlias: "board",
      claimedByVendor: "human",
      claimState: "alive",
      claimedByHuman: true,
    }),
    loading: false,
    pending: false,
  });

  assert.equal(action.action, "unclaim");
  assert.match(action.reason, /Held by board \(human\)/);
  assert.doesNotMatch(action.reason, /live agent/);
});

test("a board row that has not arrived keeps the action on screen as a disabled control", () => {
  const loading = decideClaimAction({ claim: null, loading: true, pending: false });
  assert.equal(loading.disabled, true);
  assert.equal(loading.action, "none");
  assert.match(loading.reason, /still loading/);

  const failed = decideClaimAction({ claim: null, loading: false, pending: false });
  assert.equal(failed.disabled, true);
  assert.equal(failed.action, "none");
  assert.match(failed.reason, /Claim state is unavailable/);
  assert.ok(failed.reason.length > 20, "the disabled state is announced, not silent");
});

test("an in-flight request disables the control and stops the action", () => {
  const free = decideClaimAction({ claim: claim(), loading: false, pending: true });
  assert.equal(free.disabled, true);
  assert.equal(free.action, "none");
  assert.match(free.reason, /Claim request already in progress/);

  const held = decideClaimAction({
    claim: claim({ claimedByAlias: "tucker", claimedByVendor: "claude", claimState: "alive" }),
    loading: false,
    pending: true,
  });
  assert.equal(held.disabled, true);
  assert.equal(held.action, "none");
  assert.match(held.reason, /Release request already in progress/);
});

test("the accessible name carries the verb and the feature it acts on", () => {
  const held = decideClaimAction({
    claim: claim({ claimedByAlias: "tucker", claimedByVendor: "claude", claimState: "alive" }),
    loading: false,
    pending: false,
  });
  assert.equal(claimActionAriaLabel(held, "276-force-unclaim", "Force unclaim in the UI"), "Unclaim Force unclaim in the UI (276-force-unclaim)");
  assert.equal(
    claimActionAriaLabel(decideClaimAction({ claim: null, loading: true, pending: false }), "276-x", "Title"),
    "Claim Title (276-x)",
  );
});

test("the feature view header hosts the claim action wired to the shared mutations", () => {
  const source = workspace();

  assert.ok(
    source.includes('import { ClaimActionControl } from "@/features/planning/components/claim-action-control"'),
    "the header delegates the control to the feature component",
  );
  assert.ok(source.includes("decideClaimAction("), "the header derives the action from the board row");
  assert.ok(source.includes("loading: boardLoading"), "an unresolved board query is a stated reason");
  assert.ok(source.includes("pending: claimPending"), "an in-flight request locks the control");
  assert.ok(source.includes('alias: "board", vendor: "human"'), "claim lands as the human board identity");
  assert.ok(source.includes("unclaimFeature.mutate({ slug })"));
});

test("the control renders as a real button in every board state", () => {
  const free = render(decideClaimAction({ claim: claim(), loading: false, pending: false }));
  const held = render(
    decideClaimAction({
      claim: claim({ claimedByAlias: "tucker", claimedByVendor: "claude", claimState: "alive" }),
      loading: false,
      pending: false,
    }),
  );
  const unresolved = render(decideClaimAction({ claim: null, loading: false, pending: false }));

  assert.match(free, /<button[^>]*>.*Claim<\/button>/);
  assert.ok(!/<button[^>]*disabled=""/.test(free), "a free feature offers a live Claim");
  assert.match(free, /aria-label="Claim Force unclaim in the UI \(276-force-unclaim\)"/);

  assert.match(held, /<button[^>]*>.*Unclaim<\/button>/);
  assert.ok(!/<button[^>]*disabled=""/.test(held), "a held feature offers a live Unclaim");
  assert.match(held, /aria-label="Unclaim Force unclaim in the UI \(276-force-unclaim\)"/);
  assert.match(held, /title="Held by tucker \(claude\) — a live agent session/);

  assert.match(unresolved, /<button[^>]*disabled=""/, "unresolved still renders the button, disabled");
  assert.match(unresolved, /aria-describedby="claim-action-276-force-unclaim-reason"/);
  assert.match(unresolved, /<span id="claim-action-276-force-unclaim-reason"[^>]*>Claim state is unavailable/,
    "the disabled state states its reason instead of going silent");
});

test("only a decided action reaches a mutation", () => {
  const calls: string[] = [];
  const handlers = { onClaim: () => calls.push("claim"), onUnclaim: () => calls.push("unclaim") };

  dispatchClaimAction(decideClaimAction({ claim: claim(), loading: false, pending: false }), handlers);
  dispatchClaimAction(
    decideClaimAction({ claim: claim({ claimedByAlias: "tucker" }), loading: false, pending: false }),
    handlers,
  );
  assert.deepEqual(calls, ["claim", "unclaim"]);

  calls.length = 0;
  dispatchClaimAction(decideClaimAction({ claim: null, loading: true, pending: false }), handlers);
  dispatchClaimAction(decideClaimAction({ claim: claim(), loading: false, pending: true }), handlers);
  assert.deepEqual(calls, [], "unresolved and in-flight states never reach a mutation");
});

test("a released claim invalidates the board row and the feature, no reload needed", () => {
  const mutations = readFileSync(
    new URL("../src/features/planning/lib/use-planning.ts", import.meta.url),
    "utf8",
  );

  for (const name of ["claimFeature", "unclaimFeature"]) {
    const start = mutations.indexOf(`const ${name} = useMutation`);
    assert.notEqual(start, -1, `${name} mutation exists`);
    const next = mutations.indexOf("\n  const ", start + 1);
    const body = mutations.slice(start, next === -1 ? mutations.length : next);
    assert.ok(body.includes("planningKeys.board(projectId)"), `${name} refreshes the board row`);
    assert.ok(body.includes("planningKeys.inbox(projectId)"), `${name} refreshes the inbox`);
    assert.ok(
      body.includes("planningKeys.feature(projectId, variables.slug)"),
      `${name} refreshes the feature`,
    );
  }
});

test("the action renders in the header row and in the unresolved-feature branch", () => {
  const source = workspace();
  const occurrences = source.split("<ClaimActionControl").length - 1;
  assert.equal(occurrences, 2, "held/free row plus the failed-request branch — never absent");

  const headerRow = source.slice(source.indexOf('<div className="flex flex-wrap items-center gap-2">'), source.indexOf("</header>"));
  assert.ok(headerRow.includes("<ClaimActionControl"), "the control sits in the header actions row");
});

test("the side panel keeps the chip readout and drops its duplicate action", () => {
  const source = panel();
  assert.ok(source.includes("<FeatureClaimChip"), "the panel still reads the claim state");
  assert.ok(!source.includes("ClaimActionControl"), "no second action component");
  assert.ok(!source.includes("claimFeature"), "no claim mutation left in the panel");
  assert.ok(!source.includes("unclaimFeature"), "no unclaim mutation left in the panel");
  assert.ok(!/"Claim"|"Unclaim"/.test(source), "no claim button text in the panel");
});

test("the feature page exposes exactly one claim action surface", () => {
  const actionSites = [workspace(), panel()].filter((source) =>
    /claimFeature\.mutate|unclaimFeature\.mutate/.test(source),
  );
  assert.equal(actionSites.length, 1, "one file on the feature page mutates the claim");
});
