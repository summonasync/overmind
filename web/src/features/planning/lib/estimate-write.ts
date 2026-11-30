import type { PlanningFeatureFormValues, UpdatePlanningFeatureValues } from "@/features/planning/types";

/**
 * One mapping from the feature form to the write door. The flag rides only when the form actually
 * touched an estimate input — without it the server leaves all three fields untouched, and with it
 * a blank field clears. Kept out of the call sites so the two feature-form doors cannot drift.
 */
export function estimateFormUpdate(values: PlanningFeatureFormValues): UpdatePlanningFeatureValues {
  return {
    title: values.title,
    body: values.body,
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
