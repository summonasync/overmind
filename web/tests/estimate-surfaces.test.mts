import "./tz.ts";
import { strict as assert } from "node:assert";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import React from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { createJiti } from "jiti";
import {
  bandSumTooltip,
  estimateLine,
  estimateView,
  formatBandSum,
  formatEstimatedAt,
  hasEstimate,
  sumEstimateBands,
} from "../src/features/planning/lib/estimate-format.ts";
import { estimateFormUpdate } from "../src/features/planning/lib/estimate-write.ts";
import {
  compareBoardItems,
  compareBoardItemsByEstimate,
} from "../src/features/planning/lib/board-order.ts";
import {
  EMPTY_BOARD_FILTERS,
  filterBoardItems,
  parseBoardFilters,
  setBoardSort,
  toggleBoardFastChip,
  writeBoardFilterParams,
} from "../src/features/planning/lib/board-filters.ts";
import type { EstimateFields, PlanningFeatureBoardItem } from "../src/features/planning/types.ts";

const row = (overrides: Partial<EstimateFields> = {}): EstimateFields => ({ ...overrides });

const hoursOnly = row({
  estimateHours: 40,
  estimatedAt: "2026-11-14T10:00:00Z",
  estimatedBy: "Rex (claude)",
  estimateBand: { min: 40, max: 40, typical: 40, basis: "hours" },
});

const sizeOnly = row({
  estimateSize: "L",
  estimatedAt: "2026-11-14T10:00:00Z",
  estimatedBy: "Van (codex)",
  estimateBand: { min: 16, max: 96, typical: 32, basis: "sizeTable" },
});

const bucketCell = row({
  estimateSize: "L",
  estimateBucket: "crud",
  estimateBand: { min: 24, max: 24, typical: 24, basis: "bucketCell" },
});

const unestimated = row({});

// A projected row that never got an estimate omits the keys entirely (JsonIgnore WhenWritingNull).
const omittedKeys = JSON.parse(
  JSON.stringify({ slug: "001-x", title: "x", status: "draft", priority: "p2" }),
) as EstimateFields;

const boardItem = (
  overrides: Partial<EstimateFields> & { slug?: string; typical?: number | null },
): PlanningFeatureBoardItem => {
  const { typical, ...rest } = overrides;
  return {
    slug: overrides.slug ?? "042-demo",
    title: "Demo",
    briefExcerpt: null,
    status: "draft",
    phase: null,
    priority: "p2",
    queuePosition: 1,
    isBlocked: false,
    version: 1,
    specStatus: null,
    planStatus: null,
    taskTotal: 0,
    taskDone: 0,
    updatedAt: "2026-11-14T10:00:00Z",
    claimedByAlias: null,
    claimedByVendor: null,
    claimedAt: null,
    claimState: null,
    claimedByHuman: false,
    ...(typical === undefined
      ? rest
      : { ...rest, estimateBand: { min: typical, max: typical, typical, basis: "hours" as const } }),
  } as PlanningFeatureBoardItem;
};

test("the four display modes render from one fixture payload", () => {
  assert.deepEqual(estimateView(hoursOnly, "none"), {
    hasEstimate: true,
    size: null,
    hours: null,
    spread: null,
    title: "",
    visible: false,
  });

  const hours = estimateView(hoursOnly, "hours");
  assert.equal(hours.hours, "40h");
  assert.equal(hours.size, null);

  const tshirt = estimateView(sizeOnly, "tshirt");
  assert.equal(tshirt.size, "L");
  assert.equal(tshirt.hours, null);

  const both = estimateView(sizeOnly, "both");
  assert.equal(both.size, "L");
  assert.equal(both.hours, "32h");
});

test("an unestimated row is neutral, never a danger tone", () => {
  assert.equal(hasEstimate(unestimated), false);
  assert.equal(hasEstimate(omittedKeys), false);
  assert.equal(hasEstimate(null), false);
  assert.equal(hasEstimate(row({ estimateBand: { min: null, max: null, typical: null, basis: "unestimated" } })), false);

  const view = estimateView(unestimated, "both");
  assert.equal(view.hasEstimate, false);
  assert.equal(view.visible, true);
  assert.equal(view.hours, null);
  assert.equal(view.size, null);
});

test("a size-only estimate renders the typical with the band in the tooltip", () => {
  const view = estimateView(sizeOnly, "both");
  assert.equal(view.hours, "32h");
  assert.equal(view.spread, "16…96h");
  assert.match(view.title, /16…96h/);
  assert.match(view.title, /typical 32h/);
});

test("with a bucket the row collapses to the single cell value", () => {
  const view = estimateView(bucketCell, "both");
  assert.equal(view.hours, "24h");
  assert.equal(view.spread, null);
  assert.match(view.title, /24h/);
  assert.match(view.title, /bucket cell/);
});

test("the tooltip shows the exact local datetime and who estimated", () => {
  const view = estimateView(hoursOnly, "hours");
  assert.match(view.title, /estimated /);
  assert.match(view.title, /by Rex \(claude\)/);
});

test("estimatedAt is a UTC instant rendered in the local zone", () => {
  // tz.ts pins TZ=Asia/Qatar (+03): 10:00Z is 13:00 local, never 10:00.
  const stamp = formatEstimatedAt("2026-11-14T10:00:00Z");
  assert.ok(stamp !== null);
  assert.match(stamp!, /1:00:00 PM/);
  assert.ok(!stamp!.includes("10:00:00"), "the zone must not be read off the string");
});

test("the feature-page line prints the band plus the typical", () => {
  assert.equal(estimateLine(sizeOnly), "16…96h · 32h");
  assert.equal(estimateLine(hoursOnly), "40h");
  assert.equal(estimateLine(bucketCell), "24h");
  assert.equal(estimateLine(unestimated), null);
});

test("the lane total of a mixed lane is a band", () => {
  const sum = sumEstimateBands([hoursOnly, sizeOnly]);
  assert.notEqual(sum, null);
  assert.equal(sum!.min, 56);
  assert.equal(sum!.max, 136);
  assert.equal(sum!.typical, 72);
  assert.equal(sum!.flat, false);
  assert.equal(formatBandSum(sum), "56…136h");
  assert.match(bandSumTooltip(sum), /typical 72h/);
});

test("the lane total is the exact number when everything carries hours", () => {
  const sum = sumEstimateBands([hoursOnly, row({ estimateBand: { min: 5, max: 5, typical: 5, basis: "hours" } })]);
  assert.equal(formatBandSum(sum), "45h");
  assert.equal(sum!.flat, true);
  assert.match(bandSumTooltip(sum), /exact total/);
});

test("unestimated rows are skipped by the total and named in the tooltip", () => {
  const sum = sumEstimateBands([hoursOnly, unestimated, sizeOnly]);
  assert.equal(sum!.estimated, 2);
  assert.equal(sum!.unestimated, 1);
  assert.match(bandSumTooltip(sum), /2 estimated, 1 without/);
  assert.equal(sumEstimateBands([unestimated, omittedKeys]), null);
  assert.equal(formatBandSum(null), null);
});

test("the no-estimate filter finds rows whose keys are absent", () => {
  const board = [
    boardItem({ slug: "001-estimated", typical: 40 }),
    boardItem({ slug: "002-plain" }),
    boardItem({ slug: "003-size", estimateSize: "M" }),
  ];
  const filters = toggleBoardFastChip(EMPTY_BOARD_FILTERS, "noEstimate");
  assert.equal(filters.unestimatedOnly, true);
  assert.deepEqual(
    filterBoardItems(board, { ...filters, hideDone: false }).map((item) => item.slug),
    ["002-plain"],
  );
});

test("done features are reachable by the no-estimate filter too", () => {
  const board = [
    boardItem({ slug: "271-done-estimated", status: "done", typical: 8 }),
    boardItem({ slug: "272-done-plain", status: "done" }),
    boardItem({ slug: "010-open-plain" }),
  ];
  const filters = toggleBoardFastChip(EMPTY_BOARD_FILTERS, "noEstimate");
  assert.deepEqual(
    filterBoardItems(board, { ...filters, hideDone: false }).map((item) => item.slug),
    ["272-done-plain", "010-open-plain"],
  );
});

test("the estimate filter and sort survive a url round-trip", () => {
  const params = new URLSearchParams("project=abc");
  const filters = setBoardSort(toggleBoardFastChip(EMPTY_BOARD_FILTERS, "noEstimate"), "estimate");
  writeBoardFilterParams(params, filters);
  assert.equal(params.get("noestimate"), "1");
  assert.equal(params.get("sort"), "estimate");
  assert.deepEqual(parseBoardFilters(params), filters);
});

test("sorting by typical hours reorders the board and sinks the unestimated", () => {
  const board = [
    boardItem({ slug: "001-small", typical: 8, queuePosition: 1 }),
    boardItem({ slug: "002-unknown", queuePosition: 2 }),
    boardItem({ slug: "003-big", typical: 96, queuePosition: 3 }),
  ];
  assert.deepEqual(
    [...board].sort(compareBoardItems).map((item) => item.slug),
    ["001-small", "002-unknown", "003-big"],
  );
  assert.deepEqual(
    [...board].sort(compareBoardItemsByEstimate).map((item) => item.slug),
    ["003-big", "001-small", "002-unknown"],
  );
});

test("an unestimated flag absent from the form means the estimate is untouched on the wire", () => {
  const untouched = estimateFormUpdate({
    slug: "042-demo",
    title: "Demo",
    body: "",
    priority: "p2",
  });
  assert.equal(untouched.setEstimate, undefined);
  assert.equal(untouched.estimateHours, undefined);

  const cleared = estimateFormUpdate({
    slug: "042-demo",
    title: "Demo",
    body: "",
    priority: "p2",
    setEstimate: true,
    estimateHours: null,
    estimateSize: "L",
    estimateBucket: null,
  });
  assert.deepEqual(cleared.setEstimate, true);
  assert.equal(cleared.estimateHours, null);
  assert.equal(cleared.estimateSize, "L");
  assert.equal(cleared.estimateBucket, null);
});

const jiti = createJiti(import.meta.url, {
  jsx: { runtime: "automatic", importSource: "react" },
  alias: { "@": new URL("../src/", import.meta.url).href },
});
const { EstimateChip } = await jiti.import(
  "../src/features/planning/components/estimate-chip.tsx",
);

const renderChip = (estimate: EstimateFields, display: EstimateFields extends never ? never : string) =>
  renderToStaticMarkup(React.createElement(EstimateChip, { estimate, display }));

test("the chip renders the band the payload carries, not its own arithmetic", () => {
  // Deliberately inconsistent fixture: the raw column and the resolved band disagree.
  // The chip must print the server band, which is the only number any surface may use.
  const html = renderChip(
    { estimateHours: 40, estimateBand: { min: 16, max: 96, typical: 32, basis: "sizeTable" } },
    "hours",
  );
  assert.ok(html.includes("32h"), `the band typical must render, got ${html}`);
  assert.ok(!html.includes("40h"), "the raw hours column must not override the band");
});

test("the chip renders shirt, hours, both, and nothing at all per mode", () => {
  assert.ok(renderChip(hoursOnly, "hours").includes("40h"));
  assert.ok(!renderChip(hoursOnly, "hours").includes("<svg"), "hours mode prints no shirt glyph");

  const tshirt = renderChip(sizeOnly, "tshirt");
  assert.ok(tshirt.includes("<svg"), "the shirt icon rides the size letter");
  assert.ok(tshirt.includes(">L<"), tshirt);
  // The band lives in the title attribute; the visible label carries the letter only.
  assert.ok(!tshirt.replace(/title="[^"]*"/g, "").includes("32h"), "tshirt mode prints no hours");

  const both = renderChip(sizeOnly, "both");
  assert.ok(both.includes("L"));
  assert.ok(both.includes("32h"));

  assert.equal(renderChip(hoursOnly, "none"), "");
});

test("the no-estimate chip is neutral and never wears a danger tone", () => {
  for (const estimate of [unestimated, omittedKeys]) {
    for (const display of ["hours", "tshirt", "both"]) {
      const html = renderChip(estimate, display);
      assert.ok(html.includes('data-estimate="none"'), html);
      assert.ok(html.includes("no estimate"), html);
      assert.ok(!html.includes("danger"), `the unestimated chip must stay neutral: ${html}`);
    }
  }
});

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

test("every estimate surface reads the projected band, with no local arithmetic", () => {
  const surfaces = [
    "../src/features/planning/components/feature-board.tsx",
    "../src/features/planning/components/estimate-chip.tsx",
    "../src/features/lanes/components/lane-card.tsx",
    "../src/features/lanes/components/lane-feature-widget.tsx",
    "../src/pages/planning-page/ui/feature-overview-panel.tsx",
  ];
  for (const path of surfaces) {
    const text = source(path);
    assert.ok(
      !/estimateHours\s*[-+*/]|estimateBand\.(min|max|typical)\s*[-+*/]/.test(text),
      `${path} must not compute on the estimate columns`,
    );
    assert.ok(
      !/reduce\s*\(/.test(text) || path.includes("lane"),
      `${path} must not hand-roll an aggregation`,
    );
  }
  assert.ok(source("../src/features/planning/components/feature-board.tsx").includes("<EstimateChip estimate={item}"));
  assert.ok(source("../src/features/lanes/components/lane-feature-widget.tsx").includes("<EstimateChip estimate={estimate}"));
  assert.ok(source("../src/pages/planning-page/ui/feature-overview-panel.tsx").includes("<EstimateChip estimate={feature}"));
  assert.ok(source("../src/features/lanes/components/lane-card.tsx").includes("sumEstimateBands(slugs.map"));
});

test("the settings door writes the whole table and echoes the bucket overlay", () => {
  const section = source("../src/features/settings/components/estimate-sizes-settings-section.tsx");
  assert.ok(section.includes("onSave({ sizes: sizes.table, buckets: form.buckets })"), section.slice(0, 200));
  assert.ok(section.includes("Save size table"));

  const api = source("../src/features/settings/api.ts");
  assert.ok(api.includes('apiGet<EstimateSizesResponse>("/settings/estimate-sizes")'));
  assert.ok(api.includes('apiPut<EstimateSizesResponse>("/settings/estimate-sizes"'));
});

test("the project display mode select rides the claim settings door", () => {
  const section = source("../src/features/projects/components/claim-settings-section.tsx");
  assert.ok(section.includes('aria-label="Estimate display mode"'));
  assert.ok(section.includes("estimateDisplay: display"));
  assert.ok(section.includes("agentNamingRules: rules"));

  const api = source("../src/features/projects/api.ts");
  assert.ok(api.includes("estimateDisplay: values.estimateDisplay"));
});

test("the edit affordance hides every estimate input in the none mode", () => {
  const form = source("../src/features/planning/components/feature-form.tsx");
  assert.ok(form.includes('estimateDisplay !== "none"'));
  assert.ok(form.includes('id="feature-estimate-hours"'));
  assert.ok(form.includes("feature-estimate-size"));
  assert.ok(form.includes("feature-estimate-bucket"));
  assert.ok(form.includes("setEstimate: true"));
});

// The 280 door: an estimate-only save must not resend the body the page loaded, because an agent may
// have appended a log line to the stored one since — that is what the guard rejects.
test("an untouched body is absent from the update, an edited one passes verbatim", () => {
  const loaded = "# Demo\n\n<log>\n- 2026-11-30 [agent] — appended while the page sat open\n</log>";
  const estimateOnly = estimateFormUpdate({
    slug: "042-demo",
    title: "Demo",
    body: loaded,
    priority: "p2",
    setEstimate: true,
    estimateHours: 30,
    estimateSize: null,
    estimateBucket: null,
  });
  assert.equal("body" in estimateOnly, false, "the loaded copy must not ride the update");
  assert.equal(estimateOnly.setEstimate, true);
  assert.equal(estimateOnly.estimateHours, 30);

  const edited = estimateFormUpdate({
    slug: "042-demo",
    title: "Demo",
    body: "# Demo rewritten",
    setBody: true,
    priority: "p2",
  });
  assert.equal(edited.body, "# Demo rewritten");
});

async function updateWirePayload(
  values: ReturnType<typeof estimateFormUpdate>,
): Promise<Record<string, unknown>> {
  const { updatePlanningFeature } = (await jiti.import("../src/features/planning/api.ts")) as {
    updatePlanningFeature(projectId: string, slug: string, values: unknown): Promise<unknown>;
  };
  const previous = globalThis.fetch;
  let captured = "";
  globalThis.fetch = (async (_input: unknown, init?: { body?: BodyInit | null }) => {
    captured = String(init?.body ?? "");
    return new Response(JSON.stringify({ slug: "042-demo" }), {
      status: 200,
      headers: { "content-type": "application/json" },
    });
  }) as unknown as typeof fetch;
  try {
    await updatePlanningFeature("proj", "042-demo", values);
  } finally {
    globalThis.fetch = previous;
  }
  assert.ok(captured.length > 0, "the update must put a JSON payload on the wire");
  return JSON.parse(captured) as Record<string, unknown>;
}

test("the wire no-op for an untouched body is the explicit null the door already reads as hands-off", async () => {
  const payload = await updateWirePayload(
    estimateFormUpdate({
      slug: "042-demo",
      title: "Demo",
      body: "# Demo\n\n<log>\n- 2026-11-30 [agent] — the guard lives here\n</log>",
      priority: "p1",
      setEstimate: true,
      estimateHours: 12,
      estimateSize: "M",
      estimateBucket: "crud",
    }),
  );
  assert.equal(payload.body, null, "absent from the form means null on the wire");
  assert.equal(payload.title, "Demo");
  assert.equal(payload.priority, "p1");
  assert.equal(payload.status, null);
  assert.equal(payload.lane, null);
  assert.equal(payload.setEstimate, true);
  assert.equal(payload.estimateHours, 12);
  assert.equal(payload.estimateSize, "M");
  assert.equal(payload.estimateBucket, "crud");
});

test("an edited body round-trips through the same door", async () => {
  const payload = await updateWirePayload(
    estimateFormUpdate({
      slug: "042-demo",
      title: "Demo",
      body: "# Demo\n\nrewritten by hand",
      setBody: true,
      priority: "p2",
    }),
  );
  assert.equal(payload.body, "# Demo\n\nrewritten by hand");
  assert.equal(payload.setEstimate, undefined);
});

test("the form dirties the body by comparison and never re-serializes it on the way out", () => {
  const form = source("../src/features/planning/components/feature-form.tsx");
  assert.ok(form.includes("body !== initial.body"), "the dirty rule compares against the loaded copy");
  assert.ok(form.includes("setBody: true"), "the flag rides only on a real edit");
  assert.ok(form.includes("initial !== undefined"), "the create door keeps writing the body");

  const write = source("../src/features/planning/lib/estimate-write.ts");
  assert.ok(write.includes("? { body: values.body } : {}"), "the edited text passes verbatim");
  assert.ok(!write.includes("values.body.trim()"), "no normalization at the submit seam");
});

test("both feature edit affordances write through the one builder, no other door resends a body", () => {
  for (const path of [
    "../src/features/planning/components/feature-workspace.tsx",
    "../src/pages/planning-page/ui/planning-page.tsx",
  ]) {
    assert.ok(source(path).includes("estimateFormUpdate(values)"), `${path} must not hand-roll the payload`);
  }
  assert.ok(
    source("../src/features/planning/components/feature-board.tsx").includes("{ status }"),
    "the status select sends status only",
  );
  assert.ok(
    source("../src/features/planning/components/feature-priority-select.tsx").includes("{ priority: next }"),
    "the priority select sends priority only",
  );
});

// 281: the size door became a band the owner pokes. Rendered through react-dom/server (no DOM here),
// so the interactive rules are pinned on the two exported helpers the buttons call.
const { EstimateSizeBand, sizeBandClick, sizeBandStep } = await jiti.import(
  "../src/features/planning/components/estimate-size-band.tsx",
);

const count = (haystack: string, needle: string) => haystack.split(needle).length - 1;

const renderBand = (value: string | null) =>
  renderToStaticMarkup(
    React.createElement(EstimateSizeBand, {
      label: "Size",
      id: "feature-estimate-size",
      value,
      onChange: () => {},
    }),
  );

test("the band is a radiogroup of exactly five shirts with one tab stop", () => {
  const html = renderBand("M");
  assert.equal(count(html, 'role="radiogroup"'), 1, html.slice(0, 240));
  assert.equal(count(html, 'role="radio"'), 5, "XS, S, M, L and XL, nothing else");
  assert.equal(count(html, "<svg"), 5, "every shirt carries the icon");
  assert.equal(count(html, "<button"), 5, "buttons, so Enter and Space activate natively");
  assert.equal(count(html, 'type="button"'), 5, "never a form submit");
  assert.equal(count(html, 'aria-checked="true"'), 1, "one lit shirt at most");
  assert.equal(count(html, 'tabindex="0"'), 1, "roving tab stop, the rest reach only by arrow");
  assert.match(html, /aria-labelledby="[^"]+"/, "the group reads its own label");
  assert.ok(html.includes(">M<"), "the letters render for the eye, the icon for the shape");

  const buttons = html.split('role="radio"').slice(1);
  assert.equal(buttons.length, 5, "five radios in the markup");
  assert.ok(buttons[2].includes('tabindex="0"'), "the lit shirt (M, third) carries the tab stop");
  assert.ok(buttons[0].includes('tabindex="-1"') && buttons[4].includes('tabindex="-1"'));

  const empty = renderBand(null);
  assert.equal(count(empty, 'aria-checked="true"'), 0, "an unset band lights nothing");
  assert.equal(count(empty, 'tabindex="0"'), 1, "and still answers to Tab through one shirt");
  assert.ok(
    empty.split('role="radio"').slice(1)[0].includes('tabindex="0"'),
    "with nothing picked the stop sits on XS, the head of the scale",
  );
});

test("the idle band button is the board chip pair, and no size ever wears the alert red", () => {
  const html = renderBand("L");
  const chip = source("../src/features/planning/components/board-filter-chip.tsx");
  const idle = "border-border text-muted hover:border-border-strong hover:text-foreground";
  assert.ok(chip.includes(idle), "the pair the band copies for everything unlit");
  assert.equal(count(html, idle), 4, "four unlit shirts, one lit");
  assert.ok(!html.includes("danger"), "a size is never an alarm");
});

test("clicking the lit shirt empties the band, clicking another moves the light", () => {
  assert.equal(sizeBandClick(null, "M"), "M");
  assert.equal(sizeBandClick("M", "M"), null, "re-click clears — the owner's ask");
  assert.equal(sizeBandClick("M", "XL"), "XL");
  assert.equal(sizeBandClick("XL", "XL"), null);
});

test("arrows wrap the band, Home and End jump, any other key leaves the group alone", () => {
  assert.equal(sizeBandStep("XL", "ArrowRight"), "XS", "the band wraps forward onto the new head");
  assert.equal(sizeBandStep("XS", "ArrowLeft"), "XL", "and backward");
  assert.equal(sizeBandStep("S", "ArrowLeft"), "XS", "XS sits ahead of S now");
  assert.equal(sizeBandStep("S", "ArrowDown"), "M");
  assert.equal(sizeBandStep("M", "ArrowUp"), "S");
  assert.equal(sizeBandStep("M", "Home"), "XS");
  assert.equal(sizeBandStep("M", "End"), "XL");
  assert.equal(sizeBandStep("S", "Tab"), null, "Tab must still leave the form");
  assert.equal(sizeBandStep("S", "Enter"), null, "Enter belongs to the button, not the step math");
});

test("a band pick and a band clear both reach the wire under the estimate flag", async () => {
  const picked = await updateWirePayload(
    estimateFormUpdate({
      slug: "042-demo",
      title: "Demo",
      body: "# Demo",
      priority: "p2",
      setEstimate: true,
      estimateHours: null,
      estimateSize: "M",
      estimateBucket: null,
    }),
  );
  assert.equal(picked.setEstimate, true);
  assert.equal(picked.estimateSize, "M");
  assert.equal(picked.estimateHours, null);
  assert.equal(picked.body, null, "the band does not resurrect the 280 body bug");

  const cleared = await updateWirePayload(
    estimateFormUpdate({
      slug: "042-demo",
      title: "Demo",
      body: "# Demo",
      priority: "p2",
      setEstimate: true,
      estimateHours: null,
      estimateSize: null,
      estimateBucket: null,
    }),
  );
  assert.equal(cleared.setEstimate, true);
  assert.equal("estimateSize" in cleared, true, "a clear rides as an explicit null, never an omitted key");
  assert.equal(cleared.estimateSize, null);
});

test("the form mounts the band where the size combobox was, and keeps it touched", () => {
  const form = source("../src/features/planning/components/feature-form.tsx");
  const mounted = /<EstimateSizeBand[\s\S]*?\/>/.exec(form);
  assert.ok(mounted, "the band is the size control now");
  assert.ok(mounted[0].includes('id="feature-estimate-size"'), "the accessible handle did not change");
  assert.ok(mounted[0].includes("value={bandSize}"), "the band reads the stored size");
  assert.ok(mounted[0].includes('setSize(next ?? "")'), "a clear maps back to the empty state the triple reads");
  assert.ok(mounted[0].includes("setEstimateTouched(true)"), "any band move commits the triple");
  assert.ok(!form.includes('<option value="">unset</option>'), "the combobox option is gone");

  const band = source("../src/features/planning/components/estimate-size-band.tsx");
  assert.ok(band.includes('role="radiogroup"'), "radiogroup semantics");
  assert.ok(band.includes("aria-checked"), "and per-shirt checked state");
  assert.ok(
    band.includes("event.preventDefault()"),
    "arrows must not scroll the modal while they move the light",
  );
});
