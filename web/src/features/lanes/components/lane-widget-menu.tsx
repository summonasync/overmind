"use client";

import { useEffect, useRef, useState, type SyntheticEvent } from "react";
import { ChevronDown } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { claimActionAriaLabel } from "@/features/planning";
import type { LaneClaimAction } from "@/features/lanes/lib/use-feature-claim";
import type { LaneClaimState } from "@/features/lanes/types";

interface LaneWidgetMenuProps {
  slug: string;
  href: string;
  title?: string | null;
  claimAlias?: string | null;
  claimState?: LaneClaimState | null;
  claimAction?: LaneClaimAction | null;
}

const keepPressLocal = (event: SyntheticEvent) => event.stopPropagation();

const itemClasses = cn(
  "block w-full px-3 py-1.5 text-left text-xs text-foreground transition-colors",
  "hover:bg-primary/10 hover:text-primary",
  "focus-visible:outline-none focus-visible:bg-primary/10 focus-visible:text-primary",
);

const disabledItemClasses = "cursor-not-allowed text-muted hover:bg-transparent hover:text-muted";

export function LaneWidgetMenu({ slug, href, title, claimAlias, claimState, claimAction }: LaneWidgetMenuProps) {
  const [open, setOpen] = useState(false);
  const [copyState, setCopyState] = useState<"idle" | "copied" | "failed">("idle");
  const zoneRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!open) {
      return;
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setOpen(false);
      }
    };
    const handlePointerDown = (event: PointerEvent) => {
      if (
        zoneRef.current !== null &&
        event.target instanceof Node &&
        !zoneRef.current.contains(event.target)
      ) {
        setOpen(false);
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    window.addEventListener("pointerdown", handlePointerDown);
    return () => {
      window.removeEventListener("keydown", handleKeyDown);
      window.removeEventListener("pointerdown", handlePointerDown);
    };
  }, [open]);

  useEffect(() => {
    if (copyState === "idle") {
      return;
    }
    const timer = window.setTimeout(() => setCopyState("idle"), 2000);
    return () => window.clearTimeout(timer);
  }, [copyState]);

  const copyLink = () => {
    const url = new URL(href, window.location.origin).href;
    if (navigator.clipboard === undefined) {
      setCopyState("failed");
      return;
    }
    navigator.clipboard.writeText(url).then(
      () => setCopyState("copied"),
      () => setCopyState("failed"),
    );
  };

  const claimReadoutId = `lane-claim-${slug}`;
  const claimReadout =
    claimAlias === null || claimAlias === undefined
      ? "unclaimed"
      : `held by ${claimAlias}${claimState === null || claimState === undefined ? "" : ` · ${claimState}`}`;

  return (
    <span ref={zoneRef} onPointerDown={keepPressLocal} className="relative ml-auto shrink-0">
      <button
        type="button"
        aria-label={`Feature actions for ${slug}`}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((current) => !current)}
        className={cn(
          "rounded p-0.5 text-muted transition-colors",
          "hover:bg-primary/10 hover:text-primary",
          "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40",
          open && "bg-primary/10 text-primary",
        )}
      >
        <ChevronDown
          size={12}
          aria-hidden
          className={cn("transition-transform", open && "rotate-180")}
        />
      </button>
      {open ? (
        <div
          role="menu"
          aria-label={`Feature actions for ${slug}`}
          className="absolute right-0 top-full z-30 mt-1 w-52 rounded-md border border-border-strong bg-surface-raised py-1 shadow-lg"
        >
          <a
            role="menuitem"
            href={href}
            onClick={() => setOpen(false)}
            className={itemClasses}
          >
            Open feature
          </a>
          <button type="button" role="menuitem" onClick={copyLink} className={itemClasses}>
            {copyState === "copied" ? "Copied" : copyState === "failed" ? "Copy failed" : "Copy link"}
          </button>
          {claimAction === null || claimAction === undefined ? null : (
            <button
              type="button"
              role="menuitem"
              disabled={claimAction.action.disabled}
              onClick={claimAction.run}
              title={claimAction.action.reason}
              aria-label={claimActionAriaLabel(claimAction.action, slug, title ?? slug)}
              aria-describedby={claimAction.action.disabled || claimAction.error !== null ? claimReadoutId : undefined}
              className={cn(itemClasses, claimAction.action.disabled && disabledItemClasses)}
            >
              {claimAction.action.label}
            </button>
          )}
          <div id={claimReadoutId} className="mt-1 border-t border-border px-3 py-1.5 text-xs text-muted">
            {claimReadout}
            {claimAction !== null && claimAction !== undefined && claimAction.error !== null ? (
              <span className="mt-0.5 block text-danger">{claimAction.error.message}</span>
            ) : null}
          </div>
        </div>
      ) : null}
    </span>
  );
}
