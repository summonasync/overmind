"use client";

import { useCallback, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ApiError } from "@/shared/api/client";
import { epicAssignmentBody, previewEpicAssignment } from "@/features/planning/lib/roadmap-optimistic";
import { ROADMAP_DROP_BUSY_MESSAGE } from "@/features/planning/lib/roadmap-drop-plan";
import { epicsKeys, planningKeys } from "@/features/planning/queries";
import { updatePlanningFeature } from "@/features/planning/api";
import type { RoadmapDropPlan } from "@/features/planning/lib/roadmap-drop-plan";
import type { PlanningFeatureBoardItem } from "@/features/planning/types";

export interface EpicDropError {
  slug: string;
  message: string;
}

export interface EpicDropMove {
  slug: string;
  title: string;
  fromEpicId: string | null;
  fromEpicName: string | null;
  toEpicId: string | null;
  toEpicName: string | null;
}

export interface EpicDropController {
  busy: boolean;
  dropError: EpicDropError | null;
  clearDropError: () => void;
  lastMove: EpicDropMove | null;
  dismissMove: () => void;
  undoMove: () => void;
  applyDrop: (plan: RoadmapDropPlan) => void;
}

interface ReassignInput {
  slug: string;
  epicId: string | null;
  epicName: string | null;
  title: string;
  fromEpicId: string | null;
  fromEpicName: string | null;
  undo: boolean;
}

const REFUSAL_MESSAGES: Record<string, string> = {
  MissingEpic: "That epic no longer exists — the move rolled back",
  EpicArchived: "That epic is archived — the move rolled back",
  EpicProjectMismatch: "That epic belongs to another project — the move rolled back",
};

function dropFailureMessage(error: unknown): string {
  if (error instanceof ApiError) {
    const refusal = error.code !== null ? REFUSAL_MESSAGES[error.code] : undefined;
    if (refusal !== undefined) {
      return refusal;
    }
  }
  const detail =
    error instanceof Error && error.message.length > 0 ? error.message : "the roadmap rejected the move";
  return `Move rolled back — ${detail}`;
}

export function useEpicDrop(projectId: string): EpicDropController {
  const queryClient = useQueryClient();
  const [dropError, setDropError] = useState<EpicDropError | null>(null);
  const [lastMove, setLastMove] = useState<EpicDropMove | null>(null);
  const boardKey = planningKeys.board(projectId);

  const reassign = useMutation({
    mutationFn: ({ slug, epicId }: ReassignInput) =>
      updatePlanningFeature(projectId, slug, epicAssignmentBody(epicId)),
    onMutate: async ({ slug, epicId, epicName }): Promise<PlanningFeatureBoardItem[] | undefined> => {
      await queryClient.cancelQueries({ queryKey: boardKey });
      const snapshot = queryClient.getQueryData<PlanningFeatureBoardItem[]>(boardKey);
      if (snapshot !== undefined) {
        queryClient.setQueryData(boardKey, previewEpicAssignment(snapshot, slug, epicId, epicName));
      }
      return snapshot;
    },
    onSuccess: (_feature, variables) => {
      if (variables.undo) {
        setLastMove(null);
      } else {
        setLastMove({
          slug: variables.slug,
          title: variables.title,
          fromEpicId: variables.fromEpicId,
          fromEpicName: variables.fromEpicName,
          toEpicId: variables.epicId,
          toEpicName: variables.epicName,
        });
      }
      queryClient.invalidateQueries({ queryKey: boardKey });
      queryClient.invalidateQueries({ queryKey: planningKeys.feature(projectId, variables.slug) });
      queryClient.invalidateQueries({ queryKey: epicsKeys.list(projectId) });
    },
    onError: (error, variables, snapshot) => {
      if (snapshot !== undefined) {
        queryClient.setQueryData(boardKey, snapshot);
      }
      if (variables.undo) {
        setDropError({ slug: variables.slug, message: dropFailureMessage(error) });
      } else {
        setLastMove(null);
        setDropError({ slug: variables.slug, message: dropFailureMessage(error) });
      }
    },
  });

  const applyDrop = useCallback(
    (plan: RoadmapDropPlan) => {
      if (plan.kind !== "assign") {
        return;
      }
      if (reassign.isPending) {
        setDropError({ slug: plan.slug, message: ROADMAP_DROP_BUSY_MESSAGE });
        return;
      }
      const board = queryClient.getQueryData<PlanningFeatureBoardItem[]>(boardKey);
      const dragged = board?.find((item) => item.slug === plan.slug);
      setDropError(null);
      reassign.mutate({
        slug: plan.slug,
        epicId: plan.epicId,
        epicName: plan.epicName,
        title: dragged?.title ?? plan.slug,
        fromEpicId: dragged?.epicId ?? null,
        fromEpicName: dragged?.epicName ?? null,
        undo: false,
      });
    },
    [queryClient, boardKey, reassign],
  );

  const undoMove = useCallback(() => {
    if (lastMove === null || reassign.isPending) {
      return;
    }
    setDropError(null);
    setLastMove(null);
    reassign.mutate({
      slug: lastMove.slug,
      epicId: lastMove.fromEpicId,
      epicName: lastMove.fromEpicName,
      title: lastMove.title,
      fromEpicId: lastMove.toEpicId,
      fromEpicName: lastMove.toEpicName,
      undo: true,
    });
  }, [lastMove, reassign]);

  return {
    busy: reassign.isPending,
    dropError,
    clearDropError: useCallback(() => setDropError(null), []),
    lastMove,
    dismissMove: useCallback(() => setLastMove(null), []),
    undoMove,
    applyDrop,
  };
}
