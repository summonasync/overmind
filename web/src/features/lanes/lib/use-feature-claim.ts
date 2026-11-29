"use client";

import { useQueryClient } from "@tanstack/react-query";
import {
  decideClaimAction,
  dispatchClaimAction,
  usePlanningBoard,
  usePlanningMutations,
} from "@/features/planning";
import type { ClaimAction, ClaimStateCarrier } from "@/features/planning";
import { lanesKeys } from "@/features/lanes/queries";

/** Shape both claim mutations expose once React Query wraps them; enough to scope a request to one card. */
interface SlugRequest {
  isPending: boolean;
  isError: boolean;
  error: Error | null;
  variables: { slug: string } | undefined;
}

export interface LaneClaimRequests {
  loading: boolean;
  claim: SlugRequest;
  release: SlugRequest;
}

export interface LaneClaimAction {
  action: ClaimAction;
  error: Error | null;
  run: () => void;
}

export interface LaneClaimController {
  forFeature: (slug: string, row: ClaimStateCarrier | null) => LaneClaimAction;
}

export const HUMAN_CLAIM_IDENTITY = { alias: "board", vendor: "human" } as const;

// A release in flight on one card must not grey out the rest of the board, and a failed one must not
// shout on the cards that never asked for it — hence the slug carried in the request variables.
export function laneClaimView(
  slug: string,
  row: ClaimStateCarrier | null,
  { loading, claim, release }: LaneClaimRequests,
): { action: ClaimAction; error: Error | null } {
  const requests = [claim, release];
  return {
    action: decideClaimAction({
      claim: row,
      loading,
      pending: requests.some((request) => request.isPending && request.variables?.slug === slug),
    }),
    error: requests.find((request) => request.isError && request.variables?.slug === slug)?.error ?? null,
  };
}

// One controller per board: the shared planning mutations stay the only claim transport, this hook adds the
// lanes key to their refresh set — without it the roster cache keeps serving the old holder chip.
export function useFeatureClaim(projectId: string): LaneClaimController {
  const queryClient = useQueryClient();
  const { loading } = usePlanningBoard(projectId);
  const { claimFeature, unclaimFeature } = usePlanningMutations(projectId);

  const refreshLanes = () =>
    queryClient.invalidateQueries({ queryKey: lanesKeys.project(projectId) });

  return {
    forFeature: (slug, row) => {
      const view = laneClaimView(slug, row, {
        loading,
        claim: claimFeature,
        release: unclaimFeature,
      });
      return {
        ...view,
        run: () =>
          dispatchClaimAction(view.action, {
            // The mutate-level onSuccess only ever reaches this card: the planning mutations already
            // refresh board, inbox and feature, the lanes roster is the key they do not know about.
            onClaim: () =>
              claimFeature.mutate({ slug, ...HUMAN_CLAIM_IDENTITY }, { onSuccess: refreshLanes }),
            onUnclaim: () => unclaimFeature.mutate({ slug }, { onSuccess: refreshLanes }),
          }),
      };
    },
  };
}
