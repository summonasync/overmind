import type { PlanningClaimState } from "@/features/planning/types";

export interface ClaimStateCarrier {
  claimedByAlias: string | null;
  claimedByVendor: string | null;
  claimState: PlanningClaimState | null;
  claimedByHuman: boolean;
}

export interface ClaimActionInput {
  /** The board row carrying the claim truth; null while it has not resolved. */
  claim: ClaimStateCarrier | null;
  /** The board request is still in flight. */
  loading: boolean;
  /** A claim or release request is in flight. */
  pending: boolean;
}

export interface ClaimAction {
  label: "Claim…" | "Claim" | "Unclaim";
  action: "none" | "claim" | "unclaim";
  disabled: boolean;
  holder: string | null;
  reason: string;
}

export function decideClaimAction({ claim, loading, pending }: ClaimActionInput): ClaimAction {
  if (claim === null) {
    return {
      label: "Claim…",
      action: "none",
      disabled: true,
      holder: null,
      reason: loading
        ? "Claim state is still loading."
        : "Claim state is unavailable — the board row for this feature has not arrived.",
    };
  }

  if (claim.claimedByAlias === null) {
    return {
      label: "Claim",
      action: pending ? "none" : "claim",
      disabled: pending,
      holder: null,
      reason: pending
        ? "Claim request already in progress."
        : "Take the claim as the human board session.",
    };
  }

  const holder =
    claim.claimedByVendor === null
      ? claim.claimedByAlias
      : `${claim.claimedByAlias} (${claim.claimedByVendor})`;

  return {
    label: "Unclaim",
    action: pending ? "none" : "unclaim",
    disabled: pending,
    holder,
    reason: pending
      ? "Release request already in progress."
      : releaseReason(claim, holder),
  };
}

function releaseReason(claim: ClaimStateCarrier, holder: string): string {
  if (claim.claimState === "alive" && claim.claimedByHuman === false) {
    return `Held by ${holder} — a live agent session. Releasing here frees the feature right away.`;
  }
  return `Held by ${holder} — releasing frees the feature for the next session.`;
}

export function claimActionAriaLabel(action: ClaimAction, slug: string, title: string): string {
  const verb = action.label === "Unclaim" ? "Unclaim" : "Claim";
  return `${verb} ${title} (${slug})`;
}

export function dispatchClaimAction(
  action: ClaimAction,
  handlers: { onClaim: () => void; onUnclaim: () => void },
): void {
  if (action.action === "claim") {
    handlers.onClaim();
  } else if (action.action === "unclaim") {
    handlers.onUnclaim();
  }
}
