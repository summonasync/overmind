export const EPIC_ORDER_HEAD_GAP = 1000;
export const EPIC_ORDER_TAIL_GAP = 1000;

const INT32_MIN = -2147483648;
const INT32_MAX = 2147483647;

export interface EpicOrderGap {
  before: number | null;
  after: number | null;
}

/**
 * Sparse position between two explicit epic orders. A head insert extends `after` outward by
 * EPIC_ORDER_HEAD_GAP, a tail insert extends `before` by EPIC_ORDER_TAIL_GAP, and an insert
 * between neighbors takes the integer midpoint. Two documented dead ends resolve to the left
 * neighbor's own order: a gap already exhausted down to 1, and inverted or duplicate bounds.
 * A value outside the 32-bit range the server stores collapses to null — the row falls back to
 * the unordered queue tail — and the follow-up compaction pass is what ever re-spreads a run.
 */
export function sparseEpicOrder({ before, after }: EpicOrderGap): number | null {
  if (before !== null && after !== null) {
    if (after <= before) {
      return before;
    }
    const mid = Math.floor((before + after) / 2);
    return mid === before ? before : mid;
  }
  if (before !== null) {
    return extend(before, EPIC_ORDER_TAIL_GAP);
  }
  if (after !== null) {
    return extend(after, -EPIC_ORDER_HEAD_GAP);
  }
  return null;
}

function extend(base: number, delta: number): number | null {
  const next = base + delta;
  return next < INT32_MIN || next > INT32_MAX ? null : next;
}
