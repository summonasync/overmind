import { strict as assert } from "node:assert";
import { readFileSync } from "node:fs";
import { readdirSync } from "node:fs";
import { join } from "node:path";
import { test } from "node:test";
import React from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { createJiti } from "jiti";
import {
  ESTIMATE_SIZE_TONE_KEYS,
  estimateSizeTone,
} from "../src/shared/lib/estimate-display.ts";
import { ESTIMATE_SIZES } from "../src/features/planning/types.ts";
import { estimateView, hasEstimate } from "../src/features/planning/lib/estimate-format.ts";

// 281/T1: XS joined the vocabulary (server EstimateVocabulary.Sizes, commit 9f344ae7) and every shirt
// got its own hue. The hues live in exactly one table, so the tests below are mostly about that
// singleness — same family as the 275 "no local arithmetic" pin.

const jiti = createJiti(import.meta.url, {
  jsx: { runtime: "automatic", importSource: "react" },
  alias: { "@": new URL("../src/", import.meta.url).href },
});

const source = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");

function sourceTree(dir: URL, out: string[] = []): string[] {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir.pathname, entry.name);
    if (entry.isDirectory()) {
      sourceTree(new URL(`file://${path}`), out);
    } else if (entry.name.endsWith(".tsx") || entry.name.endsWith(".ts")) {
      out.push(path);
    }
  }
  return out;
}

const TONE_TOKENS = "(?:info|success|primary|agent|warning|danger)";

test("the web vocabulary is five shirts and the tone table names exactly those five, in order", () => {
  assert.deepEqual([...ESTIMATE_SIZES], ["XS", "S", "M", "L", "XL"]);
  assert.deepEqual(ESTIMATE_SIZE_TONE_KEYS, [...ESTIMATE_SIZES], "one hue per shirt, no orphan entry");
});

test("the owner's scale reads blue-green-purple-yellow-orange, and red stays out of it", () => {
  assert.equal(estimateSizeTone("XS")?.ink, "text-info");
  assert.equal(estimateSizeTone("S")?.ink, "text-success");
  assert.equal(estimateSizeTone("M")?.ink, "text-primary");
  assert.equal(estimateSizeTone("L")?.ink, "text-agent");
  assert.equal(estimateSizeTone("XL")?.ink, "text-warning", "XL is orange — the ballot killed red");

  const inks = ESTIMATE_SIZES.map((size) => estimateSizeTone(size)?.ink);
  assert.equal(new Set(inks).size, 5, "five shirts, five distinct hues");
  for (const size of ESTIMATE_SIZES) {
    const tone = estimateSizeTone(size);
    assert.ok(tone !== null && tone.active.length > 0);
    assert.ok(!tone.ink.includes("danger"), `${size} must never wear the alert red`);
    assert.ok(!tone.active.includes("danger"), `${size} active state must never wear red`);
  }
});

test("an absent or unknown size has no hue — the unestimated row stays neutral", () => {
  assert.equal(estimateSizeTone(null), null);
  assert.equal(estimateSizeTone(undefined), null);
  assert.equal(estimateSizeTone(""), null);
  assert.equal(estimateSizeTone("XXL"), null, "a value outside the vocabulary lights nothing");
  assert.equal(estimateSizeTone(" m ")?.ink, "text-primary", "the accessor trims and uppercases like the server");
});

test("XS is a real estimate now: the projection normalizer knows it", () => {
  // estimate-format used to carry its own four-member set; XS had to join there too or it read as unset.
  assert.equal(hasEstimate({ estimateSize: "XS" }), true);
  assert.equal(estimateView({ estimateSize: "XS" }, "tshirt").size, "XS");
  assert.equal(estimateView({ estimateSize: "XS" }, "both").size, "XS");
  assert.equal(estimateView({ estimateSize: "XS" }, "hours").size, null, "hours mode prints no letter");
});

const { EstimateSizeBand, sizeBandClick } = await jiti.import(
  "../src/features/planning/components/estimate-size-band.tsx",
);
const { EstimateSizeScale } = await jiti.import(
  "../src/features/planning/components/estimate-size-scale.tsx",
);
const { EstimateChip } = await jiti.import(
  "../src/features/planning/components/estimate-chip.tsx",
);

const count = (haystack: string, needle: string) => haystack.split(needle).length - 1;

test("the lit band button wears its own size hue, the rest stay chip-neutral", () => {
  const xl = renderToStaticMarkup(
    React.createElement(EstimateSizeBand, { label: "Size", value: "XL", onChange: () => {} }),
  );
  assert.equal(count(xl, 'role="radio"'), 5);
  assert.equal(count(xl, "border-warning bg-warning/10 text-warning"), 1, "XL lights orange");
  assert.equal(count(xl, "border-border text-muted"), 4, "the unlit four wear the chip idle pair");
  assert.ok(!xl.includes("text-danger"), "no red on the band");

  const xs = renderToStaticMarkup(
    React.createElement(EstimateSizeBand, { label: "Size", value: "XS", onChange: () => {} }),
  );
  assert.equal(count(xs, "border-info bg-info/10 text-info"), 1, "XS lights blue at the head of the scale");

  assert.equal(sizeBandClick("XS", "XS"), null, "the new head clears like the rest");
  assert.equal(sizeBandClick(null, "XS"), "XS");
});

test("the chip tints letter and icon in shirt modes, hours-only keeps the plain ink", () => {
  const row = { estimateSize: "L", estimateBand: { min: 24, max: 48, typical: 32, basis: "sizeTable" } };
  const both = renderToStaticMarkup(React.createElement(EstimateChip, { estimate: row, display: "both" }));
  assert.ok(both.includes('data-size="L"'), "the tinted part names the size it paints");
  assert.ok(both.includes("text-agent"), "L prints yellow");
  assert.ok(both.includes("32h"), "the hours ride along");
  // The tooltip carries "32h" too, so order is measured on the printed nodes, not the raw string.
  assert.ok(
    both.indexOf('data-size="L"') < both.indexOf("<span>32h</span>"),
    "letter first, hours after",
  );

  const hours = renderToStaticMarkup(React.createElement(EstimateChip, { estimate: row, display: "hours" }));
  assert.ok(!hours.includes("data-size"), "hours mode prints no letter at all");
  assert.ok(!/text-(agent|info|success|warning)/.test(hours), "and therefore no size hue");

  const bare = renderToStaticMarkup(
    React.createElement(EstimateChip, { estimate: {}, display: "both" }),
  );
  assert.ok(bare.includes("no estimate"), "an unestimated row reads neutral");
  assert.ok(!/text-(agent|info|success|warning|danger)/.test(bare), "neutral means no hue");
});

test("the view-only scale prints the whole ladder with the active shirt lit", () => {
  const html = renderToStaticMarkup(React.createElement(EstimateSizeScale, { size: "S", display: "both" }));
  for (const size of ESTIMATE_SIZES) {
    assert.ok(html.includes(`>${size}<`), `the ladder still shows ${size} so position reads`);
  }
  assert.ok(html.includes('class="text-success"'), "S is the lit one");
  assert.equal(count(html, "text-muted/50"), 4, "the other four sit out muted");
  assert.ok(html.includes(">size S<"), "screen readers get the answer, not five letters");
  assert.ok(html.includes("rounded-md border px-2 py-0.5"), "framed like the neighbouring chips");
  assert.ok(html.includes("border-success"), "and the frame wears the active size hue");

  const unset = renderToStaticMarkup(React.createElement(EstimateSizeScale, { size: null, display: "both" }));
  assert.ok(unset.includes(">no size set<"), "an unestimated feature says so plainly");
  assert.ok(!/text-(agent|info|success|warning|danger)/.test(unset), "and wears no hue");
  assert.ok(unset.includes("border-border/50"), "no size means the neutral hairline");
  assert.ok(!/border-(info|success|primary|agent|warning)/.test(unset), "an unset scale borrows no hue");

  assert.equal(
    renderToStaticMarkup(React.createElement(EstimateSizeScale, { size: "M", display: "hours" })),
    "",
    "a project that shows hours only gets no size ladder",
  );
  assert.equal(
    renderToStaticMarkup(React.createElement(EstimateSizeScale, { size: "M", display: "none" })),
    "",
    "and a project that hides estimates hides this too",
  );
});

test("the slug row of the feature page carries the scale with air around it", () => {
  const workspace = source("../src/features/planning/components/feature-workspace.tsx");
  assert.ok(workspace.includes("<EstimateSizeScale"), "the band state shows on the view page");
  assert.ok(workspace.includes("size={feature.estimateSize}"), "from the projected key only");
  assert.ok(workspace.includes("display={estimateDisplay}"), "under the project display mode");

  const row = /<p className="([^"]+)">\s*\n\s*<span>\{feature\.slug\}<\/span>/.exec(workspace);
  assert.ok(row, "the slug row was found as expected");
  assert.ok(row[1].includes("gap-2"), `the ladder must not hug the slug, the row carries "${row[1]}"`);
  assert.ok(!row[1].includes("gap-1 "), "gap-1 is what made them touch in the first place");
});

test("a padded or lowercase projection lights the same shirt the frame names", () => {
  // estimateSize is typed string on the projection; the accessor trims and upper-cases like the
  // server, so the lit letter has to follow the same normalization or the frame and the letter lie.
  const html = renderToStaticMarkup(React.createElement(EstimateSizeScale, { size: " l ", display: "both" }));
  assert.ok(html.includes("border-agent"), "the frame reads the normalized size");
  assert.ok(html.includes(">size L<"), "and the reader label is the upper-case letter");
  assert.equal(count(html, "text-muted/50"), 4, "exactly one shirt lit, no split between frame and letter");
});

test("the hues live in one table: no size consumer spells a tone class itself", () => {
  const consumers: readonly [string, string][] = [
    ["band", "../src/features/planning/components/estimate-size-band.tsx"],
    ["chip", "../src/features/planning/components/estimate-chip.tsx"],
    ["scale", "../src/features/planning/components/estimate-size-scale.tsx"],
  ];
  for (const [name, path] of consumers) {
    const text = source(path);
    assert.ok(text.includes("estimateSizeTone"), `${name} must ask the shared table for its hue`);
    const banned = new RegExp(`(?:text|border|bg)-${TONE_TOKENS}`);
    if (name === "chip") {
      // The chip shell is a primary-tinted badge by design; the size hues must still come from the map.
      const stripped = text.replace(/bg-primary\/10 text-primary/g, "");
      assert.ok(!new RegExp(`(?:text|border|bg)-(?:info|success|agent|warning|danger)`).test(stripped), `${name} hardcodes a size hue`);
    } else {
      assert.ok(!banned.test(text), `${name} hardcodes a size hue`);
    }
  }

  // And nothing anywhere pairs a size letter with a tone class outside the shared table.
  const offenders = sourceTree(new URL("../src/", import.meta.url))
    .filter((path) => !path.endsWith("shared/lib/estimate-display.ts"))
    .filter((path) =>
      /['"](?:XS|S|M|L|XL)['"]\s*:\s*\{[^}]*(?:text|border|bg)-/.test(readFileSync(path, "utf8")),
    );
  assert.deepEqual(offenders, [], "a second size→color table would drift on the next shirt");
});

test("the size surfaces read projected keys and do no arithmetic", () => {
  for (const path of [
    "../src/features/planning/components/estimate-size-band.tsx",
    "../src/features/planning/components/estimate-size-scale.tsx",
    "../src/features/planning/components/estimate-chip.tsx",
  ]) {
    const text = source(path);
    assert.ok(
      !/estimateHours\s*[-+*/]|estimateBand\.(min|max|typical)\s*[-+*/]/.test(text),
      `${path} must not compute on the estimate columns`,
    );
    assert.ok(!text.includes("reduce("), `${path} must not hand-roll an aggregation`);
  }
});
