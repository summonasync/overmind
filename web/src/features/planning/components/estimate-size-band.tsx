"use client";

import { useId, useRef } from "react";
import { Shirt } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { estimateSizeTone } from "@/shared/lib/estimate-display";
import { ESTIMATE_SIZES, type EstimateSize } from "@/features/planning/types";

interface EstimateSizeBandProps {
  label: string;
  id?: string;
  value: EstimateSize | null;
  onChange: (size: EstimateSize | null) => void;
}

/**
 * The size as a band the owner pokes, not a combobox he opens: XS · S · M · L · XL, one lit, and the
 * lit one gives up when clicked again — that re-click is the only way back to no size, which a radio
 * group normally refuses. An idle shirt wears the board fast-chip neutral pair, a lit one wears its
 * own hue from the shared size scale; the keyboard is the roving pattern from shared/ui/tabs —
 * arrows wrap, Home and End jump, one tab stop in the group.
 */
export function EstimateSizeBand({ label, id, value, onChange }: EstimateSizeBandProps) {
  const nodes = useRef(new Map<EstimateSize, HTMLButtonElement>());
  const labelId = useId();
  // With nothing picked the first shirt holds the tab stop, otherwise Tab never reaches the group.
  const tabStop = value ?? ESTIMATE_SIZES[0];

  return (
    <div className="text-sm font-medium text-foreground">
      <span id={labelId}>{label}</span>
      <div
        id={id}
        role="radiogroup"
        aria-labelledby={labelId}
        className="mt-1 flex flex-wrap items-center gap-1.5"
      >
        {ESTIMATE_SIZES.map((size) => {
          const active = value === size;
          const tone = estimateSizeTone(size);
          return (
            <button
              key={size}
              type="button"
              role="radio"
              aria-checked={active}
              tabIndex={size === tabStop ? 0 : -1}
              ref={(node) => {
                if (node !== null) {
                  nodes.current.set(size, node);
                } else {
                  nodes.current.delete(size);
                }
              }}
              onClick={() => onChange(sizeBandClick(value, size))}
              onKeyDown={(event) => {
                const target = sizeBandStep(size, event.key);
                if (target === null) {
                  return;
                }
                event.preventDefault();
                nodes.current.get(target)?.focus();
                onChange(target);
              }}
              className={cn(
                "inline-flex items-center gap-1 rounded-md border px-2 py-1 text-xs font-medium transition-colors",
                "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40",
                active && tone !== null
                  ? tone.active
                  : "border-border text-muted hover:border-border-strong hover:text-foreground",
              )}
            >
              <Shirt size={11} aria-hidden />
              {size}
            </button>
          );
        })}
      </div>
    </div>
  );
}

/** The clearable half of the contract: the lit shirt answers to an empty band, any other picks it. */
export function sizeBandClick(current: EstimateSize | null, clicked: EstimateSize): EstimateSize | null {
  return current === clicked ? null : clicked;
}

/** Arrows wrap the band, Home and End jump; an unhandled key leaves the group alone. */
export function sizeBandStep(from: EstimateSize, key: string): EstimateSize | null {
  const current = ESTIMATE_SIZES.indexOf(from);
  const last = ESTIMATE_SIZES.length - 1;

  let next: number;
  switch (key) {
    case "ArrowRight":
    case "ArrowDown":
      next = current === last ? 0 : current + 1;
      break;
    case "ArrowLeft":
    case "ArrowUp":
      next = current === 0 ? last : current - 1;
      break;
    case "Home":
      next = 0;
      break;
    case "End":
      next = last;
      break;
    default:
      return null;
  }

  return ESTIMATE_SIZES[next];
}
