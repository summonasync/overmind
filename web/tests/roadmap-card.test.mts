import { strict as assert } from "node:assert";
import { test } from "node:test";
import React from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { createJiti } from "jiti";
import type { PlanningFeatureBoardItem } from "../src/features/planning/types.ts";

const jiti = createJiti(import.meta.url, {
  jsx: { runtime: "automatic", importSource: "react" },
  alias: { "@": new URL("../src/", import.meta.url).href },
});
const { RoadmapFeatureCard } = await jiti.import(
  "../src/features/planning/components/roadmap/roadmap-feature-card.tsx",
);

const item = (overrides: Partial<PlanningFeatureBoardItem>): PlanningFeatureBoardItem => ({
  slug: "042-demo",
  title: "Demo feature",
  briefExcerpt: null,
  status: "inProgress",
  phase: "in progress",
  priority: "p2",
  queuePosition: 1,
  isBlocked: false,
  version: 1,
  specStatus: "validated",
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

const props = {
  projectId: "p1",
  numbering: { style: "hash", prefix: null },
  estimateDisplay: "both",
} as const;

const render = (card: PlanningFeatureBoardItem) =>
  renderToStaticMarkup(React.createElement(RoadmapFeatureCard, { ...props, item: card }));

test("the card links into the feature workspace with number and title", () => {
  const html = render(item({}));
  assert.ok(html.includes('href="/dashboard?project=p1&amp;feature=042-demo"'));
  assert.ok(html.includes("#042"));
  assert.ok(html.includes("Demo feature"));
});

test("the status badge wears the status tone", () => {
  assert.ok(render(item({ status: "inProgress" })).includes("text-warning"));
  assert.ok(render(item({ status: "done" })).includes("text-success"));
  assert.ok(render(item({ status: "draft" })).includes("text-muted"));
});

test("a claimed card renders the holder badge with the alias-from-vendor line", () => {
  const html = render(
    item({ claimedByAlias: "Van", claimedByVendor: "claude", claimState: "alive" }),
  );
  assert.ok(html.includes("Van"));
  assert.ok(html.includes("claude"));
  assert.ok(html.includes('data-claim-state="alive"'));
});

test("an unclaimed card renders no holder badge", () => {
  const html = render(item({}));
  assert.ok(!html.includes("data-claim-state"));
});

test("an estimated card renders the size chip", () => {
  const html = render(
    item({
      estimateSize: "L",
      estimateBand: { min: 16, max: 96, typical: 32, basis: "sizeTable" },
    }),
  );
  assert.ok(html.includes('data-size="L"'));
  assert.ok(html.includes('data-estimate="set"'));
});

test("an unestimated card stays quiet about estimates", () => {
  const html = render(item({}));
  assert.ok(!html.includes("data-estimate"));
  assert.ok(!html.includes("no estimate"));
});

test("the estimate display mode hides the chip entirely", () => {
  const html = renderToStaticMarkup(
    React.createElement(RoadmapFeatureCard, {
      ...props,
      estimateDisplay: "none",
      item: item({
        estimateSize: "L",
        estimateBand: { min: 16, max: 96, typical: 32, basis: "sizeTable" },
      }),
    }),
  );
  assert.ok(!html.includes("data-estimate"));
});

test("the status accent bar paints the left edge per status", () => {
  assert.ok(render(item({ status: "done" })).includes("border-l-success"));
  assert.ok(render(item({ status: "inProgress" })).includes("border-l-warning"));
  assert.ok(render(item({ status: "draft" })).includes("border-l-border-strong"));
});
