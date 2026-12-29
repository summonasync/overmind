import { strict as assert } from "node:assert";
import { test } from "node:test";
import {
  EPIC_ORDER_HEAD_GAP,
  EPIC_ORDER_TAIL_GAP,
  sparseEpicOrder,
} from "../src/features/planning/lib/roadmap-order.ts";

test("an insert between neighbors takes the integer midpoint", () => {
  assert.equal(sparseEpicOrder({ before: 10, after: 20 }), 15);
  assert.equal(sparseEpicOrder({ before: 10, after: 21 }), 15);
  assert.equal(sparseEpicOrder({ before: -4, after: 3 }), -1, "floor rounds toward negative infinity");
});

test("a head insert extends the smallest order outward", () => {
  assert.equal(sparseEpicOrder({ before: null, after: 5 }), 5 - EPIC_ORDER_HEAD_GAP);
  assert.equal(sparseEpicOrder({ before: null, after: 0 }), -EPIC_ORDER_HEAD_GAP);
});

test("a tail insert extends the largest order outward", () => {
  assert.equal(sparseEpicOrder({ before: 5, after: null }), 5 + EPIC_ORDER_TAIL_GAP);
  assert.equal(sparseEpicOrder({ before: 0, after: null }), EPIC_ORDER_TAIL_GAP);
});

test("a slot without any ordered neighbor stays unordered", () => {
  assert.equal(sparseEpicOrder({ before: null, after: null }), null);
});

test("a gap exhausted down to one lands level with the left neighbor", () => {
  assert.equal(sparseEpicOrder({ before: 10, after: 11 }), 10);
  assert.equal(sparseEpicOrder({ before: 7, after: 8 }), 7);
});

test("inverted or duplicate bounds resolve to the left neighbor", () => {
  assert.equal(sparseEpicOrder({ before: 9, after: 9 }), 9);
  assert.equal(sparseEpicOrder({ before: 9, after: 2 }), 9);
});

test("values beyond the 32-bit range the server stores collapse to null", () => {
  assert.equal(sparseEpicOrder({ before: 2147482648, after: null }), null);
  assert.equal(sparseEpicOrder({ before: null, after: -2147483549 }), null);
  assert.equal(sparseEpicOrder({ before: 2147482548, after: null }), 2147483548);
});
