"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { updateEstimateSizes } from "@/features/settings/api";
import { estimateSizesQueryOptions, settingsKeys } from "@/features/settings/queries";
import { planningKeys } from "@/features/planning";
import type { EstimateSizesUpdate } from "@/features/settings/types";

export function useEstimateSizes() {
  const query = useQuery(estimateSizesQueryOptions());
  return {
    data: query.data ?? null,
    loading: query.isPending,
    error: query.error,
  };
}

export function useEstimateSizesMutation() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (values: EstimateSizesUpdate) => updateEstimateSizes(values),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: settingsKeys.estimateSizes() });
      // Bands move with the table, so every projection that renders one needs a fresh read.
      queryClient.invalidateQueries({ queryKey: planningKeys.all });
    },
  });
}
