import { queryOptions } from "@tanstack/react-query";
import { getEstimateSizes, getSettings } from "@/features/settings/api";

export const settingsKeys = {
  all: ["settings"] as const,
  current: () => [...settingsKeys.all, "current"] as const,
  estimateSizes: () => [...settingsKeys.all, "estimate-sizes"] as const,
};

export const settingsQueryOptions = () =>
  queryOptions({
    queryKey: settingsKeys.current(),
    queryFn: getSettings,
  });

export const estimateSizesQueryOptions = () =>
  queryOptions({
    queryKey: settingsKeys.estimateSizes(),
    queryFn: getEstimateSizes,
  });
