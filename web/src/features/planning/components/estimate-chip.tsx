"use client";

import { Shirt } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { estimateSizeTone } from "@/shared/lib/estimate-display";
import { NO_ESTIMATE_LABEL, estimateView } from "@/features/planning/lib/estimate-format";
import type { EstimateDisplayMode, EstimateFields } from "@/features/planning/types";

interface EstimateChipProps {
  /** Any projected row carrying the estimate keys — board item, feature detail or artifact. */
  estimate: EstimateFields | null | undefined;
  display: EstimateDisplayMode;
  className?: string;
  suffix?: string;
}

const chipBase = "inline-flex items-center gap-1 rounded px-1.5 py-0.5 text-xs font-medium";

export function EstimateChip({ estimate, display, className, suffix }: EstimateChipProps) {
  const view = estimateView(estimate, display);

  if (!view.visible) {
    return null;
  }

  if (!view.hasEstimate) {
    return (
      <span
        className={cn(chipBase, "border border-border/50 bg-surface-raised text-muted/80", className)}
        title={view.title}
        data-estimate="none"
      >
        {NO_ESTIMATE_LABEL}
      </span>
    );
  }

  // The letter and its shirt carry the size's own hue; the hours keep the chip's primary ink, so an
  // hours-only chip renders exactly as it did before the scale existed.
  const tone = estimateSizeTone(view.size);

  return (
    <span
      className={cn(chipBase, "bg-primary/10 text-primary", className)}
      title={view.title}
      data-estimate="set"
      data-band={view.spread ?? "flat"}
    >
      {view.size !== null ? (
        <span
          className={cn("inline-flex items-center gap-1", tone === null ? undefined : tone.ink)}
          data-size={view.size}
        >
          <Shirt size={11} aria-hidden />
          {view.size}
        </span>
      ) : null}
      {view.hours !== null ? <span>{view.hours}</span> : null}
      {suffix}
      <span className="sr-only">{view.spread !== null ? `band ${view.spread}` : "estimate"}</span>
    </span>
  );
}
