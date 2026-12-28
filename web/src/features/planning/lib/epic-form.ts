export const EPIC_NAME_MAX_LENGTH = 200;
export const EPIC_DESCRIPTION_MAX_LENGTH = 2000;

export interface EpicFormDraft {
  name: string;
  description: string;
}

export interface EpicFormPayload {
  name: string;
  description?: string;
}

/**
 * Mirrors PlanningEpic on the server: a non-blank trimmed name up to 200 chars, description up to
 * 2000. Both create and the rename PATCH go through the same check so the two doors cannot drift.
 */
export function validateEpicForm(draft: EpicFormDraft): Error | null {
  const name = draft.name.trim();
  if (name.length === 0) {
    return new Error("Name is required.");
  }
  if (name.length > EPIC_NAME_MAX_LENGTH) {
    return new Error(`Name can be at most ${EPIC_NAME_MAX_LENGTH} characters.`);
  }
  if (draft.description.trim().length > EPIC_DESCRIPTION_MAX_LENGTH) {
    return new Error(`Description can be at most ${EPIC_DESCRIPTION_MAX_LENGTH} characters.`);
  }
  return null;
}

/**
 * The PATCH overwrites both fields every time, so an untouched description must ride along
 * pre-filled; a blank one rides as omitted, which the wire turns into null — the server's clear.
 */
export function epicFormPayload(draft: EpicFormDraft): EpicFormPayload {
  const description = draft.description.trim();
  return {
    name: draft.name.trim(),
    ...(description.length > 0 ? { description } : {}),
  };
}
