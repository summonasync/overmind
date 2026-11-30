import { Shirt } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { estimateSizeTone, type EstimateDisplayMode } from "@/shared/lib/estimate-display";
import { ESTIMATE_SIZES } from "@/features/planning/types";

interface EstimateSizeScaleProps {
  /** The projected size, normalized or not — a value outside the vocabulary lights nothing. */
  size: string | null | undefined;
  display: EstimateDisplayMode;
  className?: string;
}

/**
 * The band without the buttons: the feature page shows where the estimate sits on the scale without
 * offering to change it. All five letters print so the eye reads position, the active one wears its
 * own hue, and the whole ladder is framed by a hairline in that same hue — the frame is what pulls
 * it off the slug text; the row carries the gap. An unset size stays on the neutral chip border and
 * muted letters, never a hue it did not earn. The display mode still rules: a project that shows
 * hours only or hides estimates gets no scale, same as the chip.
 */
export function EstimateSizeScale({ size, display, className }: EstimateSizeScaleProps) {
  if (display === "none" || display === "hours") {
    return null;
  }

  const tone = estimateSizeTone(size);
  // Same trim-and-upcase the accessor used, so the frame and the lit letter cannot disagree about
  // which shirt is active when the projection carries padding or a lowercase letter.
  const picked = tone === null ? null : size?.trim().toUpperCase() ?? null;
  const label = tone === null ? "no size set" : `size ${picked}`;

  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-md border px-2 py-0.5 text-xs font-medium",
        tone === null ? "border-border/50" : tone.frame,
        className,
      )}
      title={label}
    >
      <Shirt size={11} aria-hidden className={tone === null ? "text-muted/60" : tone.ink} />
      <span aria-hidden className="inline-flex items-center gap-1">
        {ESTIMATE_SIZES.map((candidate) => (
          <span
            key={candidate}
            className={candidate === picked && tone !== null ? tone.ink : "text-muted/50"}
          >
            {candidate}
          </span>
        ))}
      </span>
      <span className="sr-only">{label}</span>
    </span>
  );
}
