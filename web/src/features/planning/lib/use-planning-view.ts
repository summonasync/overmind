"use client";

import { useCallback } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { PLANNING_VIEW_PARAM, parsePlanningView, writePlanningViewParam } from "./planning-view";
import type { PlanningView } from "./planning-view";

export function usePlanningView() {
  const router = useRouter();
  const pathname = usePathname() ?? "/dashboard";
  const searchParams = useSearchParams();
  const query = searchParams?.toString() ?? "";

  const view = parsePlanningView(searchParams?.get(PLANNING_VIEW_PARAM) ?? null);

  const setView = useCallback(
    (next: PlanningView) => {
      const target = new URLSearchParams(query);
      writePlanningViewParam(target, next);
      const search = target.toString();
      router.replace(search.length > 0 ? `${pathname}?${search}` : pathname, { scroll: false });
    },
    [pathname, query, router],
  );

  return { view, setView };
}
