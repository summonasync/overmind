"use client";

import { useState, type ReactNode } from "react";
import {
  DndContext,
  DragOverlay,
  KeyboardSensor,
  PointerSensor,
  closestCenter,
  pointerWithin,
  useSensor,
  useSensors,
  type Announcements,
  type CollisionDetection,
} from "@dnd-kit/core";
import { ROADMAP_DND_CARD } from "@/features/planning/lib/roadmap-dnd-data";
import { parseRoadmapFeatureDrag, parseRoadmapDropTarget, describeRoadmapDropTarget } from "@/features/planning/lib/roadmap-dnd-data";
import type { RoadmapDropTargetData, RoadmapFeatureDragData } from "@/features/planning/lib/roadmap-dnd-data";
import { RoadmapDragGhost } from "./roadmap-drag-ghost";
import type { RoadmapDragGhostCard } from "./roadmap-drag-ghost";

interface RoadmapDndProviderProps {
  children: ReactNode;
  onDrop?: (drag: RoadmapFeatureDragData, target: RoadmapDropTargetData | null) => void;
  onDragChange?: (drag: RoadmapFeatureDragData | null) => void;
  onOverChange?: (drag: RoadmapFeatureDragData | null, target: RoadmapDropTargetData | null) => void;
  resolveGhostCard?: (slug: string) => RoadmapDragGhostCard | null;
}

const ROADMAP_DND_INSTRUCTIONS =
  "To pick up a feature card, focus it and press Space or Enter. While dragging, use the arrow keys to move it between epic columns, press Space or Enter to drop it, or press Escape to cancel.";

const targetName = (target: RoadmapDropTargetData | null): string =>
  target === null ? "no column" : describeRoadmapDropTarget(target);

const announcements: Announcements = {
  onDragStart: ({ active }) => {
    const drag = parseRoadmapFeatureDrag(active.data.current);
    if (drag === null) {
      return "Picked up a draggable item.";
    }
    const origin = drag.fromEpicName ?? "No epic";
    return `Picked up feature ${drag.slug} from ${origin}.`;
  },
  onDragOver: ({ active, over }) => {
    const drag = parseRoadmapFeatureDrag(active.data.current);
    if (drag === null) {
      return "Dragging an item.";
    }
    const target = over === null ? null : parseRoadmapDropTarget(over.data.current);
    return `Feature ${drag.slug} is over ${targetName(target)}.`;
  },
  onDragEnd: ({ active, over }) => {
    const drag = parseRoadmapFeatureDrag(active.data.current);
    if (drag === null) {
      return "Drag finished.";
    }
    const target = over === null ? null : parseRoadmapDropTarget(over.data.current);
    return target === null
      ? `Feature ${drag.slug} was dropped outside any column and stays where it was.`
      : `Feature ${drag.slug} dropped onto ${describeRoadmapDropTarget(target)}.`;
  },
  onDragCancel: ({ active }) => {
    const drag = parseRoadmapFeatureDrag(active.data.current);
    return drag === null
      ? "Drag cancelled."
      : `Drag cancelled, feature ${drag.slug} stays where it was.`;
  },
};

/**
 * A card droppable sits inside its column droppable, so both contain the pointer at once — the
 * card wins whenever one is under it, and the column keeps the empty-space and keyboard tails.
 */
const cardOverColumnFirst: CollisionDetection = (args) => {
  const within = pointerWithin(args);
  const collisions = within.length > 0 ? within : closestCenter(args);
  const cards = collisions.filter((entry) => parseRoadmapDropTarget(entry.data)?.kind === ROADMAP_DND_CARD);
  return cards.length > 0 ? cards : collisions;
};

export function RoadmapDndProvider({
  children,
  onDrop,
  onDragChange,
  onOverChange,
  resolveGhostCard,
}: RoadmapDndProviderProps) {
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 6 } }),
    useSensor(KeyboardSensor),
  );
  const [dragActive, setDragActive] = useState(false);
  const [ghost, setGhost] = useState<RoadmapDragGhostCard | null>(null);

  return (
    <DndContext
      sensors={sensors}
      collisionDetection={cardOverColumnFirst}
      accessibility={{ announcements, screenReaderInstructions: { draggable: ROADMAP_DND_INSTRUCTIONS } }}
      onDragStart={(event) => {
        const drag = parseRoadmapFeatureDrag(event.active.data.current);
        if (drag !== null) {
          setDragActive(true);
          setGhost(resolveGhostCard?.(drag.slug) ?? null);
          onDragChange?.(drag);
          onOverChange?.(drag, null);
        }
      }}
      onDragOver={(event) => {
        const drag = parseRoadmapFeatureDrag(event.active.data.current);
        if (drag === null) {
          return;
        }
        const over = event.over;
        onOverChange?.(drag, over === null ? null : parseRoadmapDropTarget(over.data.current));
      }}
      onDragEnd={(event) => {
        const drag = parseRoadmapFeatureDrag(event.active.data.current);
        setDragActive(false);
        setGhost(null);
        onDragChange?.(null);
        onOverChange?.(null, null);
        if (drag === null) {
          return;
        }
        const over = event.over;
        const target = over === null ? null : parseRoadmapDropTarget(over.data.current);
        onDrop?.(drag, target);
      }}
      onDragCancel={() => {
        setDragActive(false);
        setGhost(null);
        onDragChange?.(null);
        onOverChange?.(null, null);
      }}
    >
      <div className={dragActive ? "cursor-grabbing" : undefined}>{children}</div>
      <DragOverlay dropAnimation={null}>
        {ghost === null ? null : <RoadmapDragGhost card={ghost} />}
      </DragOverlay>
    </DndContext>
  );
}
