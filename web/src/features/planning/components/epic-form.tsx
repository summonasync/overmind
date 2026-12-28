"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { ErrorText } from "@/shared/ui/error-text";
import { Field } from "@/shared/ui/field";
import { Input } from "@/shared/ui/input";
import { Textarea } from "@/shared/ui/textarea";
import {
  EPIC_DESCRIPTION_MAX_LENGTH,
  EPIC_NAME_MAX_LENGTH,
  epicFormPayload,
  validateEpicForm,
} from "@/features/planning/lib/epic-form";
import type { CreatePlanningEpicValues } from "@/features/planning/types";

interface EpicFormProps {
  pending: boolean;
  error: Error | null;
  onSubmit: (values: CreatePlanningEpicValues) => void;
  onCancel: () => void;
}

export function EpicForm({ pending, error, onSubmit, onCancel }: EpicFormProps) {
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [validationError, setValidationError] = useState<Error | null>(null);

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    const draft = { name, description };
    const invalid = validateEpicForm(draft);
    if (invalid !== null) {
      setValidationError(invalid);
      return;
    }
    setValidationError(null);
    onSubmit(epicFormPayload(draft));
  };

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3">
      <Field label="Name" htmlFor="epic-name">
        <Input
          id="epic-name"
          value={name}
          onChange={(event) => setName(event.target.value)}
          maxLength={EPIC_NAME_MAX_LENGTH}
          placeholder="Platform, Maintenance, Q1 initiative…"
        />
      </Field>
      <Field label="Description" htmlFor="epic-description">
        <Textarea
          id="epic-description"
          value={description}
          onChange={(event) => setDescription(event.target.value)}
          maxLength={EPIC_DESCRIPTION_MAX_LENGTH}
          rows={3}
          placeholder="Optional — what this epic covers."
        />
      </Field>
      <ErrorText error={validationError ?? error} />
      <div className="flex justify-end gap-2">
        <Button variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={pending}>
          {pending ? "Creating…" : "Create epic"}
        </Button>
      </div>
    </form>
  );
}
