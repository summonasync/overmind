import type { PlanningFeatureFormValues, UpdatePlanningFeatureValues } from "@/features/planning/types";

/**
 * One mapping from the feature form to the write door. The estimate flag rides only when the form
 * actually touched an estimate input — without it the server leaves all three fields untouched, and
 * with it a blank field clears. The body flag is the same trick against a different hazard: the
 * stored body grows log lines while a page sits open, and resending the loaded copy trips the
 * append-only guard. Kept out of the call sites so the two feature-form doors cannot drift.
 */
export function estimateFormUpdate(values: PlanningFeatureFormValues): UpdatePlanningFeatureValues {
  return {
    title: values.title,
    ...(values.setBody === true ? { body: values.body } : {}),
    priority: values.priority,
    ...(values.setEstimate === true
      ? {
          setEstimate: true,
          estimateHours: values.estimateHours ?? null,
          estimateSize: values.estimateSize ?? null,
          estimateBucket: values.estimateBucket ?? null,
        }
      : {}),
  };
}
