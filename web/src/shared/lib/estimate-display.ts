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
