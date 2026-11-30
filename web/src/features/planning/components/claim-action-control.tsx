"use client";

import { Lock, Unlock } from "lucide-react";
import { Button } from "@/shared/ui/button";
import {
  claimActionAriaLabel,
  dispatchClaimAction,
  type ClaimAction,
} from "@/features/planning/lib/claim-action";

export interface ClaimActionControlProps {
  slug: string;
  title: string;
  action: ClaimAction;
  onClaim: () => void;
  onUnclaim: () => void;
}

// Held, free and unresolved all render — a slow board downgrades the action, it never removes it.
export function ClaimActionControl({
  slug,
  title,
  action,
  onClaim,
  onUnclaim,
}: ClaimActionControlProps) {
  const reasonId = `claim-action-${slug}-reason`;
  const icon =
    action.label === "Unclaim" ? <Unlock size={12} aria-hidden /> : <Lock size={12} aria-hidden />;

  return (
    <>
      <Button
        variant={action.label === "Unclaim" ? "accent" : "secondary"}
        size="sm"
        disabled={action.disabled}
        title={action.reason}
        aria-label={claimActionAriaLabel(action, slug, title)}
        aria-describedby={action.disabled ? reasonId : undefined}
        onClick={() => dispatchClaimAction(action, { onClaim, onUnclaim })}
      >
        {icon}
        {action.label}
      </Button>
      {action.disabled ? (
        <span id={reasonId} className="text-xs text-muted">
          {action.reason}
        </span>
      ) : null}
    </>
  );
}
