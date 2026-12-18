import { useEffect, useRef, useState, type PointerEvent } from "react";
import { invoke } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";
import type { Snapshot } from "../api";
import { useI18n } from "../i18n";
import {
  CompanionAnimationStateMachine,
  CompanionCharacterStateMachine,
  Storyboard,
  loadPreset,
  type AvatarSequence,
  type LoadedPreset,
} from "./avatar";
import "./overlays.css";

function mirrorRow(row: number): number {
  let mirrored = 0;
  for (let x = 0; x < 32; x++) if (row & (1 << x)) mirrored |= 1 << (31 - x);
  return mirrored >>> 0;
}

/** Port of `PixelArtCharacterControl`: plays one sequence at a time on a 32×32 canvas. */
export class CharacterPlayer {
  preset: LoadedPreset | null = null;
  animationId: string = Storyboard.idle;
  private sequence: AvatarSequence | null = null;
  private startedAt = 0;
  private timer: number | undefined;
  private completed = false;
  private movingLeft = false;
  private lastMask = "";
  onCompleted: (animationId: string) => void = () => {};
  onMask: (rows: number[]) => void = () => {};
  private readonly canvas: HTMLCanvasElement;

  constructor(canvas: HTMLCanvasElement) {
    this.canvas = canvas;
  }

  setPreset(preset: LoadedPreset | null): void {
    this.preset = preset;
    this.play(this.animationId);
  }

  setMovingLeft(currentToLeft: boolean): void {
    this.movingLeft = currentToLeft;
    this.applyDirection();
  }

  play(animationId: string): void {
    this.animationId = animationId;
    this.sequence = this.preset?.sequences.get(animationId) ?? null;
    this.completed = false;
    this.startedAt = performance.now();
    this.applyDirection();
    this.refresh();
  }

  dispose(): void {
    window.clearTimeout(this.timer);
  }

  private get mirrored(): boolean {
    return this.preset?.mirrorMoveWhenGoingLeft === true && this.animationId === Storyboard.move && this.movingLeft;
  }

  private applyDirection(): void {
    this.canvas.style.transform = this.mirrored ? "scaleX(-1)" : "";
  }

  private refresh = (): void => {
    window.clearTimeout(this.timer);
    const context = this.canvas.getContext("2d");
    if (!context) return;
    context.clearRect(0, 0, 32, 32);
    if (!this.sequence) {
      this.sendMask(new Array<number>(32).fill(0));
      return;
    }
    const position = this.sequence.timeline.position(performance.now() - this.startedAt);
    context.drawImage(this.sequence.frames[position.frameIndex], 0, 0);
    const mask = this.sequence.masks[position.frameIndex];
    this.sendMask(this.mirrored ? mask.map(mirrorRow) : mask);
    if (position.isCompleted) {
      this.complete();
      return;
    }
    if (position.untilNextFrame !== null) this.timer = window.setTimeout(this.refresh, Math.max(1, position.untilNextFrame));
  };

  private complete(): void {
    if (this.completed) return;
    this.completed = true;
    const completedId = this.animationId;
    this.onCompleted(completedId);
    // Standalone behavior when no coordinator replaced the completed sequence.
    if (this.completed && this.animationId === completedId && completedId !== Storyboard.disappear) this.play(Storyboard.idle);
  }

  private sendMask(rows: number[]): void {
    const key = rows.join(",");
    if (key === this.lastMask) return;
    this.lastMask = key;
    this.onMask(rows);
  }
}

/** Port of `CompanionWindow`: transparent overlay with the animated character. */
export function CompanionWindow({ snapshot }: { snapshot: Snapshot }) {
  const { t } = useI18n();
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const machine = useRef<CompanionAnimationStateMachine | null>(null);
  const player = useRef<CharacterPlayer | null>(null);
  const pointerFrame = useRef<number | null>(null);
  const pressed = useRef(false);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    document.title = t("CompanionName");
  }, [t]);

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const character = new CharacterPlayer(canvas);
    const animation = new CompanionAnimationStateMachine(
      (animationId) => {
        character.play(animationId);
        if (!character.preset) animation.animationCompleted(animationId);
      },
      () => void invoke("companion_hidden"),
    );
    character.onCompleted = (animationId) => animation.animationCompleted(animationId);
    character.onMask = (rows) => void invoke("companion_hit_mask", { rows });
    const characterStates = new CompanionCharacterStateMachine((state) => animation.setReviewState(state));
    player.current = character;
    machine.current = animation;
    const stopCharacter = listen<{ type: string; solicitation_id: string; outcome?: string | null }>("character", (event) => {
      if (event.payload.type === "beginQuestion") characterStates.beginQuestion(event.payload.solicitation_id);
      else characterStates.completeSolicitation(event.payload.solicitation_id, event.payload.outcome ?? null);
    });
    const stopMotion = listen<{ moving: boolean; movingLeft: boolean }>("companion-motion", (event) => {
      character.setMovingLeft(event.payload.movingLeft);
      animation.setMoving(event.payload.moving);
    });
    return () => {
      character.dispose();
      void stopCharacter.then((stop) => stop());
      void stopMotion.then((stop) => stop());
      machine.current = null;
      player.current = null;
    };
  }, []);

  const presetId = snapshot.avatarPresetId;
  useEffect(() => {
    let cancelled = false;
    loadPreset(presetId).then(
      (preset) => {
        if (cancelled) return;
        player.current?.setPreset(preset);
        setReady(true);
      },
      (error: unknown) => {
        if (cancelled) return;
        // `ShowLoadError`: no fallback sprite, the diagnostic is exposed to assistive technologies.
        canvasRef.current?.setAttribute("aria-description", String(error));
        player.current?.setPreset(null);
        setReady(true);
      },
    );
    return () => {
      cancelled = true;
    };
  }, [presetId]);

  const companion = snapshot.companion;
  useEffect(() => {
    const animation = machine.current;
    if (!animation || !ready) return;
    animation.setPaused(!companion.isAssistantActive);
    animation.setContinuousReviewActive(companion.isContinuousReviewActive);
    animation.setQuestionDisplayed(companion.isQuestionDisplayed);
    animation.setInvitationDisplayed(companion.isInvitationDisplayed);
    animation.setVisible(companion.visible);
  }, [companion.isAssistantActive, companion.isContinuousReviewActive, companion.isQuestionDisplayed, companion.isInvitationDisplayed, companion.visible, ready]);

  function onPointerDown(event: PointerEvent<HTMLDivElement>) {
    if (event.button !== 0) return;
    event.currentTarget.setPointerCapture(event.pointerId);
    pressed.current = true;
    void invoke("companion_pointer_down");
  }

  function onPointerMove() {
    if (!pressed.current || pointerFrame.current !== null) return;
    pointerFrame.current = requestAnimationFrame(() => {
      pointerFrame.current = null;
      if (pressed.current) void invoke("companion_pointer_move");
    });
  }

  function onPointerUp(event: PointerEvent<HTMLDivElement>) {
    if (!pressed.current) return;
    pressed.current = false;
    if (event.currentTarget.hasPointerCapture(event.pointerId)) event.currentTarget.releasePointerCapture(event.pointerId);
    void invoke("companion_pointer_up");
  }

  return (
    <div
      className="companion-surface"
      title={t("CompanionDragHint")}
      onPointerDown={onPointerDown}
      onPointerMove={onPointerMove}
      onPointerUp={onPointerUp}
      onPointerCancel={onPointerUp}
      onContextMenu={(event) => {
        event.preventDefault();
        void invoke("companion_context_menu");
      }}
    >
      <canvas ref={canvasRef} className="companion-character" width={32} height={32} role="img" aria-label={t("CompanionName")} />
    </div>
  );
}
