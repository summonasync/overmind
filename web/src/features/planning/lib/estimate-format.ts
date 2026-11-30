import { parseInstant } from "../../../shared/lib/relative-time.ts";
import { ESTIMATE_SIZES } from "../types.ts";
import type { EstimateBand, EstimateDisplayMode, EstimateFields } from "@/features/planning/types";

/**
 * Every string the estimate surfaces print lives here. The numbers are the server's —
 * `estimateBand` comes from EstimateResolver, and nothing in this file re-derives a band
 * from hours/size/bucket. The only arithmetic here is summing already-resolved bands.
 */

export const NO_ESTIMATE_LABEL = "no estimate";

export interface EstimateView {
  /** False only when the row carries no estimate at all. */
  hasEstimate: boolean;
  /** Shirt letter to render, null when hidden by the display mode or absent. */
  size: string | null;
  /** Hours label to render — the resolved typical, never a client computation. */
  hours: string | null;
  /** `16…96h` when the band is a spread, null when it collapsed to a single value. */
  spread: string | null;
  title: string;
  visible: boolean;
}

// One vocabulary, not a second copy: XS arrived with the server set and this line had to follow it.
const KNOWN_SIZES = new Set<string>(ESTIMATE_SIZES);

/**
 * Unestimated rows omit the projection keys entirely, so absence — not null — is the signal.
 * A band the server resolved as `unestimated` counts the same way.
 */
export function hasEstimate(row: EstimateFields | null | undefined): boolean {
  if (row === null || row === undefined) {
    return false;
  }
  const band = row.estimateBand;
  if (band !== undefined && band !== null) {
    return band.basis !== "unestimated";
  }
  return (row.estimateHours ?? null) !== null || normalizedSize(row.estimateSize) !== null;
}

/** Resolved typical hours straight off the band — the only number sorting may order by. */
export function typicalHours(row: EstimateFields | null | undefined): number | null {
  const band = row?.estimateBand;
  if (band === undefined || band === null || band.basis === "unestimated") {
    return null;
  }
  return band.typical;
}

export function formatHours(hours: number): string {
  return Number.isInteger(hours) ? `${hours}h` : `${hours.toFixed(1)}h`;
}

/** `16…96h` for a spread, null when min and max collapse to the same value. */
export function formatSpread(band: EstimateBand | null | undefined): string | null {
  if (band === null || band === undefined || band.min === null || band.max === null) {
    return null;
  }
  return band.min === band.max
    ? null
    : `${trimNumber(band.min)}…${trimNumber(band.max)}h`;
}

export function estimateView(
  row: EstimateFields | null | undefined,
  display: EstimateDisplayMode,
): EstimateView {
  if (display === "none") {
    return { hasEstimate: hasEstimate(row), size: null, hours: null, spread: null, title: "", visible: false };
  }

  const band = row?.estimateBand ?? null;
  const resolved = band !== null && band.basis !== "unestimated";

  if (!hasEstimate(row)) {
    return {
      hasEstimate: false,
      size: null,
      hours: null,
      spread: null,
      title: "No estimate set — the board filter finds these",
      visible: true,
    };
  }

  const size = display === "hours" ? null : normalizedSize(row?.estimateSize);
  const typical = resolved && band !== null ? band.typical : null;
  const written = row?.estimateHours ?? null;
  const number = typical ?? written;
  // A size-less row still has to show the hours it was given, even in the tshirt view.
  const hours = display === "tshirt" && size !== null ? null : (number === null ? null : formatHours(number));

  return {
    hasEstimate: true,
    size,
    hours,
    spread: formatSpread(band),
    title: estimateTooltip(row, band),
    visible: true,
  };
}

/**
 * The feature-page line: the full band where there is one, the single number where the band
 * collapsed. Cards and lane widgets keep the compact chip instead.
 */
export function estimateLine(row: EstimateFields | null | undefined): string | null {
  if (!hasEstimate(row)) {
    return null;
  }
  const band = row?.estimateBand ?? null;
  const typical = band?.typical ?? null;
  const spread = formatSpread(band);
  if (spread !== null) {
    return typical === null ? spread : `${spread} · ${formatHours(typical)}`;
  }
  if (typical !== null) {
    return formatHours(typical);
  }
  const written = row?.estimateHours ?? null;
  return written === null ? (normalizedSize(row?.estimateSize) ?? null) : formatHours(written);
}

/** `16…96h · typical 32h · from the global size table · estimated 11/14/2026, 1:04 PM by Rex (claude)` */
export function estimateTooltip(
  row: EstimateFields | null | undefined,
  band: EstimateBand | null = row?.estimateBand ?? null,
): string {
  const parts: string[] = [];
  if (band !== null && band.basis !== "unestimated") {
    const spread = formatSpread(band);
    if (spread !== null) {
      parts.push(spread);
    }
    if (band.typical !== null) {
      parts.push(spread === null ? formatHours(band.typical) : `typical ${formatHours(band.typical)}`);
    }
    if (band.basis === "bucketCell") {
      parts.push("bucket cell");
    } else if (band.basis === "sizeTable") {
      parts.push("global size table");
    }
  }
  const stamp = formatEstimatedAt(row?.estimatedAt);
  if (stamp !== null) {
    parts.push(`estimated ${stamp}${authorTail(row?.estimatedBy)}`);
  }
  return parts.join(" · ");
}

/**
 * The server pins `estimatedAt` to UTC, so the instant is parsed and rendered in the
 * browser's zone — the string's own shape is never used to infer one.
 */
export function formatEstimatedAt(iso: string | null | undefined): string | null {
  const instant = iso === null || iso === undefined ? null : parseInstant(iso);
  if (instant === null) {
    return null;
  }
  return new Date(instant).toLocaleString();
}

export interface BandSum {
  min: number;
  max: number;
  typical: number;
  estimated: number;
  unestimated: number;
  /** Every contributing band collapsed to one value — the total is exact, not a range. */
  flat: boolean;
}

/** The single lane/rollup aggregation: sum the resolved band components, skip unestimated rows. */
export function sumEstimateBands(
  rows: readonly (EstimateFields | null | undefined)[],
): BandSum | null {
  let min = 0;
  let max = 0;
  let typical = 0;
  let estimated = 0;
  let unestimated = 0;
  let flat = true;

  for (const row of rows) {
    const band = row?.estimateBand;
    if (
      band === undefined
      || band === null
      || band.basis === "unestimated"
      || band.min === null
      || band.max === null
    ) {
      unestimated += 1;
      continue;
    }
    estimated += 1;
    min += band.min;
    max += band.max;
    typical += band.typical ?? band.min;
    if (band.min !== band.max) {
      flat = false;
    }
  }

  return estimated === 0
    ? null
    : {
        min: round1(min),
        max: round1(max),
        typical: round1(typical),
        estimated,
        unestimated,
        flat,
      };
}

/** Exact number when the whole set carries hours, band otherwise. */
export function formatBandSum(sum: BandSum | null): string | null {
  if (sum === null) {
    return null;
  }
  return sum.flat
    ? formatHours(sum.typical)
    : `${trimNumber(sum.min)}…${trimNumber(sum.max)}h`;
}

export function bandSumTooltip(sum: BandSum | null): string {
  if (sum === null) {
    return "No feature here carries an estimate";
  }
  const coverage = sum.unestimated === 0
    ? `${sum.estimated} estimated`
    : `${sum.estimated} estimated, ${sum.unestimated} without`;
  return sum.flat
    ? `exact total · ${coverage}`
    : `typical ${formatHours(sum.typical)} · ${coverage}`;
}

function authorTail(estimatedBy: string | null | undefined): string {
  return estimatedBy === null || estimatedBy === undefined || estimatedBy.length === 0
    ? ""
    : ` by ${estimatedBy}`;
}

/** One unit for a range: `16…96h`, not `16h…96h`. */
function trimNumber(value: number): string {
  return Number.isInteger(value) ? String(value) : value.toFixed(1);
}

function normalizedSize(size: string | null | undefined): string | null {
  if (typeof size !== "string") {
    return null;
  }
  const upper = size.trim().toUpperCase();
  return KNOWN_SIZES.has(upper) ? upper : null;
}

// Resolved bands carry one decimal; summing them can drift into binary float dust.
function round1(value: number): number {
  return Math.round(value * 10) / 10;
}
