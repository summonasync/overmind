"use client";

import { useEffect } from "react";
import { Undo2, X } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { Button } from "@/shared/ui/button";
import type { EpicDropError, EpicDropMove } from "@/features/planning/lib/use-epic-drop";

const MOVE_TOAST_MS = 8000;

interface RoadmapDropStatusProps {
  error: EpicDropError | null;
  move: EpicDropMove | null;
  onUndo: () => void;
  onDismissMove: () => void;
  onDismissError: () => void;
}

const targetLabel = (name: string | null): string => name ?? "No epic";

export function RoadmapDropStatus({
  error,
  move,
  onUndo,
  onDismissMove,
  onDismissError,
}: RoadmapDropStatusProps) {
  useEffect(() => {
    if (move === null) {
      return;
    }
    const timer = window.setTimeout(onDismissMove, MOVE_TOAST_MS);
    return () => window.clearTimeout(timer);
  }, [move, onDismissMove]);

  if (error !== null) {
    return (
      <p
        role="status"
        className="flex items-center gap-2 rounded-md border border-danger/40 bg-danger/10 px-2 py-1 text-xs text-danger"
      >
        <span className="min-w-0 flex-1">{error.message}</span>
        <Button variant="ghost" size="xs" onClick={onDismissError} aria-label="Dismiss">
          <X size={12} aria-hidden />
        </Button>
      </p>
    );
  }

  if (move === null) {
    return null;
  }

  return (
    <p
      role="status"
      className={cn(
        "flex items-center gap-2 rounded-md border border-success/40 bg-success/10 px-2 py-1 text-xs text-foreground",
      )}
    >
      <span className="min-w-0 flex-1 truncate">
        Moved <span className="font-semibold">{move.title}</span> to {targetLabel(move.toEpicName)}
      </span>
      <Button variant="secondary" size="xs" onClick={onUndo}>
        <Undo2 size={12} aria-hidden />
        Undo
      </Button>
      <Button variant="ghost" size="xs" onClick={onDismissMove} aria-label="Dismiss">
        <X size={12} aria-hidden />
      </Button>
    </p>
  );
}
