export type PlanningView = "board" | "roadmap";

export const PLANNING_VIEW_PARAM = "view";

const PLANNING_VIEW_VALUES = new Set<string>(["board", "roadmap"]);

export function parsePlanningView(value: string | null): PlanningView {
  return value !== null && PLANNING_VIEW_VALUES.has(value) ? (value as PlanningView) : "board";
}

export function writePlanningViewParam(params: URLSearchParams, view: PlanningView): void {
  if (view === "roadmap") {
    params.set(PLANNING_VIEW_PARAM, view);
    return;
  }
  params.delete(PLANNING_VIEW_PARAM);
}
