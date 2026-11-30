"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { ErrorText } from "@/shared/ui/error-text";
import { Field } from "@/shared/ui/field";
import { Input } from "@/shared/ui/input";
import { MarkdownEditor } from "@/shared/ui/markdown-editor";
import { Select } from "@/shared/ui/select";
import { slugPreview } from "@/features/planning/lib/slug-preview";
import { formatEstimatedAt } from "@/features/planning/lib/estimate-format";
import { EstimateSizeBand } from "@/features/planning/components/estimate-size-band";
import { DEFAULT_ESTIMATE_DISPLAY, type EstimateDisplayMode } from "@/shared/lib/estimate-display";
import { ESTIMATE_BUCKETS, ESTIMATE_SIZES, FEATURE_PRIORITIES } from "@/features/planning/types";
import type {
  EstimateSize,
  PlanningFeatureFormValues,
  PlanningFeaturePriority,
  PlanningFeatureResponse,
} from "@/features/planning/types";

const SLUG_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/;

const PRIORITY_LABELS: Record<PlanningFeaturePriority, string> = {
  p0: "P0 — Critical",
  p1: "P1 — High",
  p2: "P2 — Normal",
  p3: "P3 — Low",
};

interface FeatureFormProps {
  initial?: PlanningFeatureResponse;
  pending: boolean;
  error: Error | null;
  takenSlugs?: readonly string[];
  estimateDisplay?: EstimateDisplayMode;
  onSubmit: (values: PlanningFeatureFormValues) => void;
  onCancel: () => void;
}

const MAX_ESTIMATE_HOURS = 100_000;

export function FeatureForm({
  initial,
  pending,
  error,
  takenSlugs = [],
  estimateDisplay = DEFAULT_ESTIMATE_DISPLAY,
  onSubmit,
  onCancel,
}: FeatureFormProps) {
  const [slug, setSlug] = useState(initial?.slug ?? "");
  const [title, setTitle] = useState(initial?.title ?? "");
  const [body, setBody] = useState(initial?.body ?? "");
  const [priority, setPriority] = useState<PlanningFeaturePriority>(initial?.priority ?? "p2");
  const [hours, setHours] = useState(
    initial?.estimateHours === null || initial?.estimateHours === undefined
      ? ""
      : String(initial.estimateHours),
  );
  const [size, setSize] = useState<string>(initial?.estimateSize ?? "");
  const [bucket, setBucket] = useState<string>(initial?.estimateBucket ?? "");
  const [estimateTouched, setEstimateTouched] = useState(false);
  const [validationError, setValidationError] = useState<Error | null>(null);

  const preview = slugPreview({ title, slug, takenSlugs });
  const estimatedOn = formatEstimatedAt(initial?.estimatedAt);
  // The band speaks only the four legal shirts; a stored size outside them reads as nothing picked.
  const bandSize = (ESTIMATE_SIZES as readonly string[]).includes(size) ? (size as EstimateSize) : null;

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    const nextSlug = slug.trim();
    const nextTitle = title.trim();

    if (nextSlug.length > 0 && (!SLUG_PATTERN.test(nextSlug) || nextSlug.length > 64)) {
      setValidationError(new Error("Slug must be lowercase kebab-case (1-64 chars), e.g. 007-web-planning-board."));
      return;
    }
    if (nextTitle.length === 0 || nextTitle.length > 200) {
      setValidationError(new Error("Title is required (1-200 chars)."));
      return;
    }

    const nextHours = parseHoursInput(hours);
    if (hours.trim().length > 0 && nextHours === null) {
      setValidationError(new Error(`Estimate hours need a number above 0, up to ${MAX_ESTIMATE_HOURS}, one decimal.`));
      return;
    }

    setValidationError(null);
    onSubmit({
      slug: nextSlug,
      title: nextTitle,
      body,
      // The stored body gains log lines while this page sits open, so only text the human actually
      // edited may reach the wire; the loaded copy would trip the server's append-only guard.
      ...(initial !== undefined && body !== initial.body ? { setBody: true } : {}),
      priority,
      // Touching an estimate input commits the whole triple — a blank field under this flag clears.
      ...(estimateTouched
        ? {
            setEstimate: true,
            estimateHours: nextHours,
            estimateSize: size === "" ? null : (size as EstimateSize),
            estimateBucket: bucket === "" ? null : bucket,
          }
        : {}),
    });
  };

  return (
    <form onSubmit={handleSubmit} className="flex h-full flex-col gap-3">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-[220px_1fr]">
        <Field label="Slug" htmlFor="feature-slug">
          <Input
            id="feature-slug"
            value={slug}
            onChange={(event) => setSlug(event.target.value)}
            disabled={initial !== undefined}
            placeholder="nnn-slug"
            className="font-mono"
          />
        </Field>
        <Field label="Title" htmlFor="feature-title">
          <Input
            id="feature-title"
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            maxLength={200}
            placeholder="Short feature name"
          />
        </Field>
        <Field label="Priority" htmlFor="feature-priority">
          <Select
            id="feature-priority"
            value={priority}
            onChange={(event) => setPriority(event.target.value as PlanningFeaturePriority)}
          >
            {FEATURE_PRIORITIES.map((candidate) => (
              <option key={candidate} value={candidate}>
                {PRIORITY_LABELS[candidate]}
              </option>
            ))}
          </Select>
        </Field>
      </div>
      {initial === undefined && preview !== null ? (
        <p aria-live="polite" className="text-xs text-muted">
          {preview}
        </p>
      ) : null}
      {estimateDisplay !== "none" ? (
        <div className="space-y-2 rounded-md border border-border/60 p-3">
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-foreground">Estimate</span>
            {estimatedOn !== null ? (
              <span className="text-xs text-muted">
                estimated {estimatedOn}
                {initial?.estimatedBy ? ` by ${initial.estimatedBy}` : ""}
              </span>
            ) : null}
          </div>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <Field label="Hours" htmlFor="feature-estimate-hours">
              <Input
                id="feature-estimate-hours"
                inputMode="decimal"
                placeholder="40"
                value={hours}
                onChange={(event) => {
                  setHours(event.target.value);
                  setEstimateTouched(true);
                }}
              />
            </Field>
            <EstimateSizeBand
              id="feature-estimate-size"
              label="Size"
              value={bandSize}
              onChange={(next) => {
                setSize(next ?? "");
                setEstimateTouched(true);
              }}
            />
            <Field label="Bucket" htmlFor="feature-estimate-bucket">
              <Select
                id="feature-estimate-bucket"
                value={bucket}
                onChange={(event) => {
                  setBucket(event.target.value);
                  setEstimateTouched(true);
                }}
              >
                <option value="">none</option>
                {ESTIMATE_BUCKETS.map((candidate) => (
                  <option key={candidate} value={candidate}>
                    {candidate}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          <p className="text-xs text-muted">
            Hours win the arithmetic; a size alone resolves through the global size table, and a
            bucket narrows it to one cell. Blank clears the field on save. The size band lights one
            shirt — clicking the lit one unsets the size.
          </p>
        </div>
      ) : null}
      <p className="text-xs text-muted">
        Lowercase kebab-case, e.g. 007-web-planning-board. Blank auto-generates from the title on create. Becomes the
        feature folder name under BACKLOG/.
      </p>
      <div className="flex min-h-0 flex-1 flex-col">
        <span className="mb-1 text-sm font-medium text-foreground">Body</span>
        <MarkdownEditor
          className="min-h-0 flex-1"
          value={body}
          onValueChange={setBody}
          placeholder="Optional markdown — goal, context, notes for the feature."
        />
      </div>
      <ErrorText error={validationError ?? error} />
      <div className="flex justify-end gap-2">
        <Button variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={pending}>
          {pending ? "Saving…" : initial ? "Save changes" : "Create feature"}
        </Button>
      </div>
    </form>
  );
}

/** Mirrors the server rule: above zero, at most one decimal, capped — an estimate is not a measurement. */
function parseHoursInput(raw: string): number | null {
  const trimmed = raw.trim();
  if (trimmed.length === 0) {
    return null;
  }
  const parsed = Number(trimmed);
  if (!Number.isFinite(parsed) || parsed <= 0 || parsed > MAX_ESTIMATE_HOURS) {
    return null;
  }
  return Math.round(parsed * 10) / 10 === parsed ? parsed : null;
}
