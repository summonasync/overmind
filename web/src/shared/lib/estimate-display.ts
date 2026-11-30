// Project-level estimate vocabulary: planning renders it, projects settings edits it.
// Same shape as shared/lib/feature-number.ts — a cross-feature type lives in shared.
export type EstimateDisplayMode = "none" | "hours" | "tshirt" | "both";

export const ESTIMATE_DISPLAY_MODES: readonly EstimateDisplayMode[] = [
  "none",
  "hours",
  "tshirt",
  "both",
];

export const DEFAULT_ESTIMATE_DISPLAY: EstimateDisplayMode = "both";

export const ESTIMATE_DISPLAY_HINTS: Record<EstimateDisplayMode, string> = {
  none: "Nothing renders on the board and the estimate inputs hide",
  hours: "Prints the resolved typical hours, e.g. 40h",
  tshirt: "Prints the shirt size letter, e.g. S",
  both: "Prints both, e.g. S 40h",
};

export function isEstimateDisplayMode(value: unknown): value is EstimateDisplayMode {
  return (ESTIMATE_DISPLAY_MODES as readonly unknown[]).includes(value);
}

export interface EstimateSizeTone {
  /** Letter and icon tint — the chip and the read-only scale on the feature page wear this. */
  ink: string;
  /** The band's lit button: the board chip shape painted in the size's own hue. */
  active: string;
  /** Edge only: the frame the feature-page scale wears around its ladder. */
  frame: string;
}

/**
 * The size scale, owned here and nowhere else: XS blue, S green, M purple, L yellow, XL orange, and
 * red stays out of it — an estimate is never an alarm. Every token is one the app already ships (the
 * badge tones use the same families), no new hexes. Written as literal class strings on purpose:
 * Tailwind reads source text, so a composed `border-${tone}` would generate no rule at all.
 * Keys are plain size strings because shared cannot reach up into the planning vocabulary; the pin
 * test in estimate-size-color keeps ESTIMATE_SIZES and this table the same length and order.
 */
const SIZE_TONES: Record<string, EstimateSizeTone> = {
  XS: { ink: "text-info", active: "border-info bg-info/10 text-info", frame: "border-info" },
  S: { ink: "text-success", active: "border-success bg-success/10 text-success", frame: "border-success" },
  M: { ink: "text-primary", active: "border-primary bg-primary/10 text-primary", frame: "border-primary" },
  L: { ink: "text-agent", active: "border-agent bg-agent/10 text-agent", frame: "border-agent" },
  XL: { ink: "text-warning", active: "border-warning bg-warning/10 text-warning", frame: "border-warning" },
};

export const ESTIMATE_SIZE_TONE_KEYS: readonly string[] = Object.keys(SIZE_TONES);

/** null for an absent or unknown size — an unestimated row never wears a hue. */
export function estimateSizeTone(size: string | null | undefined): EstimateSizeTone | null {
  if (typeof size !== "string") {
    return null;
  }
  return SIZE_TONES[size.trim().toUpperCase()] ?? null;
}
