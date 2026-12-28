"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Ellipsis } from "lucide-react";
import { cn } from "@/shared/lib/cn";
import { Button } from "@/shared/ui/button";
import { ErrorText } from "@/shared/ui/error-text";
import { Input } from "@/shared/ui/input";
import { Modal } from "@/shared/ui/modal";
import { Textarea } from "@/shared/ui/textarea";
import {
  EPIC_DESCRIPTION_MAX_LENGTH,
  EPIC_NAME_MAX_LENGTH,
  epicFormPayload,
  validateEpicForm,
} from "@/features/planning/lib/epic-form";
import type { RoadmapGroup } from "@/features/planning/lib/roadmap-groups";
import { useEpicMutations } from "@/features/planning/lib/use-planning";
import type { EpicFormPayload } from "@/features/planning/lib/epic-form";
import { RoadmapGroupHeader } from "./roadmap-group-header";

interface RoadmapEpicHeaderProps {
  group: RoadmapGroup;
  projectId: string;
}

const menuItemClasses = cn(
  "block w-full px-3 py-1.5 text-left text-xs text-foreground transition-colors",
  "hover:bg-primary/10 hover:text-primary",
  "focus-visible:outline-none focus-visible:bg-primary/10 focus-visible:text-primary",
);

export function RoadmapEpicHeader({ group, projectId }: RoadmapEpicHeaderProps) {
  const epicId = group.epicId;
  const { renameEpic, archiveEpic } = useEpicMutations(projectId);
  const [editing, setEditing] = useState(false);
  const [archivePromptOpen, setArchivePromptOpen] = useState(false);

  if (epicId === null || group.archived) {
    return <RoadmapGroupHeader group={group} />;
  }

  return (
    <>
      {editing ? (
        <EpicHeaderEdit
          group={group}
          pending={renameEpic.isPending}
          error={renameEpic.error as Error | null}
          onSave={(values) => renameEpic.mutate({ epicId, values }, { onSuccess: () => setEditing(false) })}
          onCancel={() => setEditing(false)}
        />
      ) : (
        <>
          <RoadmapGroupHeader
            group={group}
            actions={
              <EpicColumnMenu
                epicName={group.name}
                onRename={() => setEditing(true)}
                onArchive={() => setArchivePromptOpen(true)}
              />
            }
          />
          <ErrorText error={archiveEpic.error as Error | null} />
        </>
      )}
      <Modal title="Archive epic" open={archivePromptOpen} onClose={() => setArchivePromptOpen(false)}>
        <div className="space-y-4">
          <p className="text-sm text-foreground">
            Archive epic &quot;{group.name}&quot;? Its column moves to the archived section below the
            roadmap and its features keep the assignment. Nothing brings it back yet — restoring one
            means asking for it explicitly.
          </p>
          <ErrorText error={archiveEpic.error as Error | null} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setArchivePromptOpen(false)}>
              Cancel
            </Button>
            <Button
              variant="danger"
              disabled={archiveEpic.isPending}
              onClick={() => archiveEpic.mutate(epicId, { onSuccess: () => setArchivePromptOpen(false) })}
            >
              {archiveEpic.isPending ? "Archiving…" : "Archive"}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}

interface EpicHeaderEditProps {
  group: RoadmapGroup;
  pending: boolean;
  error: Error | null;
  onSave: (values: EpicFormPayload) => void;
  onCancel: () => void;
}

function EpicHeaderEdit({ group, pending, error, onSave, onCancel }: EpicHeaderEditProps) {
  const [name, setName] = useState(group.name);
  const [description, setDescription] = useState(group.description ?? "");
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
    onSave(epicFormPayload(draft));
  };

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-2">
      <Input
        aria-label="Epic name"
        value={name}
        onChange={(event) => setName(event.target.value)}
        maxLength={EPIC_NAME_MAX_LENGTH}
      />
      <Textarea
        aria-label="Epic description"
        value={description}
        onChange={(event) => setDescription(event.target.value)}
        maxLength={EPIC_DESCRIPTION_MAX_LENGTH}
        rows={2}
        placeholder="Description"
      />
      <ErrorText error={validationError ?? error} />
      <div className="flex justify-end gap-1.5">
        <Button variant="secondary" size="sm" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" size="sm" disabled={pending}>
          {pending ? "Saving…" : "Save"}
        </Button>
      </div>
    </form>
  );
}

interface EpicColumnMenuProps {
  epicName: string;
  onRename: () => void;
  onArchive: () => void;
}

function EpicColumnMenu({ epicName, onRename, onArchive }: EpicColumnMenuProps) {
  const [open, setOpen] = useState(false);
  const zoneRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!open) {
      return;
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setOpen(false);
      }
    };
    const handlePointerDown = (event: PointerEvent) => {
      if (
        zoneRef.current !== null &&
        event.target instanceof Node &&
        !zoneRef.current.contains(event.target)
      ) {
        setOpen(false);
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    window.addEventListener("pointerdown", handlePointerDown);
    return () => {
      window.removeEventListener("keydown", handleKeyDown);
      window.removeEventListener("pointerdown", handlePointerDown);
    };
  }, [open]);

  const label = `Epic actions for ${epicName}`;

  return (
    <span ref={zoneRef} className="relative shrink-0 self-center">
      <button
        type="button"
        aria-label={label}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((current) => !current)}
        className={cn(
          "rounded p-0.5 text-muted transition-colors",
          "hover:bg-primary/10 hover:text-primary",
          "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40",
          open && "bg-primary/10 text-primary",
        )}
      >
        <Ellipsis size={12} aria-hidden />
      </button>
      {open ? (
        <div
          role="menu"
          aria-label={label}
          className="absolute right-0 top-full z-30 mt-1 w-44 rounded-md border border-border-strong bg-surface-raised py-1 shadow-lg"
        >
          <button
            type="button"
            role="menuitem"
            className={menuItemClasses}
            onClick={() => {
              setOpen(false);
              onRename();
            }}
          >
            Rename
          </button>
          <button
            type="button"
            role="menuitem"
            className={menuItemClasses}
            onClick={() => {
              setOpen(false);
              onArchive();
            }}
          >
            Archive epic…
          </button>
        </div>
      ) : null}
    </span>
  );
}
