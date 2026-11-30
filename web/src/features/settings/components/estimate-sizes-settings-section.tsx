"use client";

import { useState, type FormEvent } from "react";
import { Ruler } from "lucide-react";
import { Button } from "@/shared/ui/button";
import { ErrorText } from "@/shared/ui/error-text";
import { Input } from "@/shared/ui/input";
import { LoadingState } from "@/shared/ui/loading-state";
import { ESTIMATE_SIZES } from "@/features/planning";
import type { EstimateSize } from "@/features/planning";
import {
  useEstimateSizes,
  useEstimateSizesMutation,
} from "@/features/settings/lib/use-estimate-sizes";
import type {
  EstimateSizeBand,
  EstimateSizesResponse,
  EstimateSizesUpdate,
} from "@/features/settings/types";

interface SizeRow {
  min: string;
  typical: string;
  max: string;
}

const EMPTY_ROW: SizeRow = { min: "", typical: "", max: "" };

export function EstimateSizesSettingsSection() {
  const { data, loading, error } = useEstimateSizes();
  const save = useEstimateSizesMutation();

  if (loading) {
    return <LoadingState label="Loading the size table…" />;
  }
  if (data === null) {
    return <ErrorText error={error ?? new Error("The size table is unavailable.")} />;
  }

  return (
    <section id="estimate-sizes" className="scroll-mt-20 rounded-lg border border-border bg-surface p-5">
      <h2 className="mb-1 flex items-center gap-2 text-base font-semibold text-foreground">
        <Ruler size={16} aria-hidden />
        Estimate size table
      </h2>
      <p className="mb-4 text-xs text-muted">
        Global hours behind an S/M/L/XL estimate: a feature estimated by size alone resolves to this
        band, and the board, the lane totals and the feature page all render that resolved band.
        Saving moves every band live — the browser never recomputes one.
      </p>
      <SizeTable
        form={data}
        pending={save.isPending}
        saved={save.isSuccess}
        onSave={(values) => save.mutate(values)}
      />
      <BucketOverlayNote table={data} />
      <ErrorText error={save.error as Error | null} />
    </section>
  );
}

interface SizeTableProps {
  form: EstimateSizesResponse;
  pending: boolean;
  saved: boolean;
  onSave: (values: EstimateSizesUpdate) => void;
}

function SizeTable({ form, pending, saved, onSave }: SizeTableProps) {
  const [rows, setRows] = useState<Record<string, SizeRow>>(() => toRows(form.sizes));
  const [synced, setSynced] = useState<EstimateSizesResponse>(form);
  const [localError, setLocalError] = useState<string | null>(null);

  if (form !== synced) {
    setSynced(form);
    setRows(toRows(form.sizes));
  }

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    const sizes = collectSizes(rows);
    if (sizes.error !== null) {
      setLocalError(sizes.error);
      return;
    }
    setLocalError(null);
    // The door replaces the whole table, so the bucket overlay rides back as read.
    onSave({ sizes: sizes.table, buckets: form.buckets });
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      <table className="w-full max-w-lg text-xs">
        <thead>
          <tr className="text-left text-muted">
            <th scope="col" className="py-1 pr-3 font-medium">Size</th>
            <th scope="col" className="py-1 pr-3 font-medium">min</th>
            <th scope="col" className="py-1 pr-3 font-medium">typical</th>
            <th scope="col" className="py-1 font-medium">max</th>
          </tr>
        </thead>
        <tbody>
          {ESTIMATE_SIZES.map((size) => {
            const row = rows[size] ?? EMPTY_ROW;
            return (
              <tr key={size}>
                <th scope="row" className="py-1 pr-3 font-semibold text-foreground">{size}</th>
                <td className="py-1 pr-3">
                  <NumberCell
                    size={size}
                    field="min"
                    value={row.min}
                    pending={pending}
                    onChange={(next) => setRows((current) => ({ ...current, [size]: { ...(current[size] ?? EMPTY_ROW), min: next } }))}
                  />
                </td>
                <td className="py-1 pr-3">
                  <NumberCell
                    size={size}
                    field="typical"
                    value={row.typical}
                    pending={pending}
                    onChange={(next) => setRows((current) => ({ ...current, [size]: { ...(current[size] ?? EMPTY_ROW), typical: next } }))}
                  />
                </td>
                <td className="py-1">
                  <NumberCell
                    size={size}
                    field="max"
                    value={row.max}
                    pending={pending}
                    onChange={(next) => setRows((current) => ({ ...current, [size]: { ...(current[size] ?? EMPTY_ROW), max: next } }))}
                  />
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <div className="flex items-center gap-3">
        <Button type="submit" disabled={pending}>
          {pending ? "Saving…" : "Save size table"}
        </Button>
        {saved ? <span className="text-xs text-success">Saved — bands moved.</span> : null}
      </div>
      {localError !== null ? <ErrorText error={new Error(localError)} /> : null}
    </form>
  );
}

function NumberCell({
  size,
  field,
  value,
  pending,
  onChange,
}: {
  size: EstimateSize;
  field: keyof SizeRow;
  value: string;
  pending: boolean;
  onChange: (next: string) => void;
}) {
  return (
    <Input
      aria-label={`${size} ${field} hours`}
      className="w-20"
      inputMode="decimal"
      value={value}
      disabled={pending}
      onChange={(event) => onChange(event.target.value)}
    />
  );
}

function BucketOverlayNote({ table }: { table: EstimateSizesResponse }) {
  const buckets = Object.keys(table.buckets);
  return (
    <p className="mt-3 text-xs text-muted">
      {buckets.length === 0 ? (
        "No bucket cells configured — a size estimated with a bucket still falls back to this table."
      ) : (
        `${buckets.length} bucket${buckets.length === 1 ? "" : "s"} carry augur cell overrides (${buckets
          .slice(0, 4)
          .join(", ")}${buckets.length > 4 ? ", …" : ""}). They ride back untouched on every save from this form.`
      )}
    </p>
  );
}

function collectSizes(rows: Record<string, SizeRow>): {
  table: Record<string, EstimateSizeBand>;
  error: string | null;
} {
  const table: Record<string, EstimateSizeBand> = {};
  for (const size of ESTIMATE_SIZES) {
    const row = rows[size] ?? EMPTY_ROW;
    const min = parseHours(row.min);
    const max = parseHours(row.max);
    const typicalRaw = row.typical.trim();
    const typical = typicalRaw.length === 0 ? null : parseHours(typicalRaw);

    if (min === null || max === null) {
      return { table, error: `${size}: min and max need a positive number of hours.` };
    }
    if (typicalRaw.length > 0 && typical === null) {
      return { table, error: `${size}: typical needs a positive number, or leave it blank for the midpoint.` };
    }
    if (min > max) {
      return { table, error: `${size}: min ${row.min} exceeds max ${row.max}.` };
    }
    if (typical !== null && !(min <= typical && typical <= max)) {
      return { table, error: `${size}: expected min ≤ typical ≤ max, got ${row.min} / ${row.typical} / ${row.max}.` };
    }
    table[size] = { min, typical, max };
  }
  return { table, error: null };
}

function parseHours(value: string): number | null {
  const trimmed = value.trim();
  if (trimmed.length === 0) {
    return null;
  }
  const parsed = Number(trimmed);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : null;
}

function toRows(sizes: EstimateSizesResponse["sizes"]): Record<string, SizeRow> {
  const rows: Record<string, SizeRow> = {};
  for (const size of ESTIMATE_SIZES) {
    const band = sizes[size];
    rows[size] = band === undefined
      ? { ...EMPTY_ROW }
      : {
          min: String(band.min),
          typical: band.typical === null ? "" : String(band.typical),
          max: String(band.max),
        };
  }
  return rows;
}
