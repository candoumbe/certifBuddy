/** Ports of `AvatarStoryboard`, `AvatarAnimationTimeline`, `CompanionAnimationStateMachine` and `CompanionCharacterStateMachine`. */

export const Storyboard = {
  idle: "idle",
  move: "move",
  appear: "appear",
  disappear: "disappear",
  request: "request",
  think: "think",
  celebrate: "celebrate",
  sleep: "sleep",
} as const;

const requiredAnimations = Object.values(Storyboard);

export type CharacterState = "idle" | "question" | "needsReview" | "difficult" | "correct" | "easy";

export type FramePosition = { frameIndex: number; isCompleted: boolean; untilNextFrame: number | null };

export class AnimationTimeline {
  private readonly frameEnds: number[];
  readonly loop: boolean;

  constructor(durations: number[], loop: boolean) {
    if (durations.length === 0) throw new Error("Une animation contient au moins une frame.");
    let end = 0;
    this.frameEnds = durations.map((duration) => {
      if (!(duration > 0)) throw new Error("Durée de frame non positive.");
      end += duration;
      return end;
    });
    this.loop = loop;
  }

  get frameCount(): number {
    return this.frameEnds.length;
  }

  position(elapsedMs: number): FramePosition {
    let ticks = Math.max(0, elapsedMs);
    const total = this.frameEnds[this.frameEnds.length - 1];
    if (this.loop) ticks %= total;
    else if (ticks >= total) return { frameIndex: this.frameCount - 1, isCompleted: true, untilNextFrame: null };
    const index = this.frameEnds.findIndex((end) => ticks < end);
    return { frameIndex: index, isCompleted: false, untilNextFrame: this.frameEnds[index] - ticks };
  }
}

export type AvatarSequence = { id: string; timeline: AnimationTimeline; frames: HTMLImageElement[]; masks: number[][] };

export type LoadedPreset = { presetId: string; mirrorMoveWhenGoingLeft: boolean; sequences: Map<string, AvatarSequence> };

type ManifestFrame = { path: string; durationMs: number; rgbaSha256: string };
type Manifest = {
  contractVersion: string;
  presetId: string;
  logicalWidth: number;
  logicalHeight: number;
  animations: { id: string; loop: boolean; frames: ManifestFrame[] }[];
  mirrorMoveWhenGoingLeft?: boolean;
};

function loadImage(url: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const image = new Image();
    image.onload = () => resolve(image);
    image.onerror = () => reject(new Error(`Frame absente ou illisible : ${url}`));
    image.src = url;
  });
}

/** Opaque pixels of a 32×32 frame, one bit per column, used for click-through. */
function opacityMask(image: HTMLImageElement): number[] {
  const canvas = document.createElement("canvas");
  canvas.width = 32;
  canvas.height = 32;
  const context = canvas.getContext("2d", { willReadFrequently: true });
  if (!context) return new Array<number>(32).fill(0xffffffff);
  context.drawImage(image, 0, 0);
  const pixels = context.getImageData(0, 0, 32, 32).data;
  const rows: number[] = [];
  for (let y = 0; y < 32; y++) {
    let row = 0;
    for (let x = 0; x < 32; x++) {
      if (pixels[(y * 32 + x) * 4 + 3] > 0) row |= 1 << x;
    }
    rows.push(row >>> 0);
  }
  return rows;
}

/** Port of `AvatarPresetLoader.Load` and `AvatarManifestReader.Validate` (except the pixel hashes). */
export async function loadPreset(presetId: string): Promise<LoadedPreset> {
  if (!/^[a-z](?:[a-z0-9]|-(?=[a-z0-9]))*$/.test(presetId)) throw new Error(`Identifiant de preset invalide : « ${presetId} ».`);
  const base = `/avatars/${presetId}/`;
  const response = await fetch(`${base}manifest.json`);
  if (!response.ok) throw new Error(`Manifeste illisible ou absent : ${base}manifest.json`);
  const manifest = (await response.json()) as Manifest;
  const problems: string[] = [];
  if (manifest.contractVersion !== "1.0.0") problems.push(`version de contrat non prise en charge (${manifest.contractVersion})`);
  if (manifest.presetId !== presetId) problems.push(`identifiant de preset « ${manifest.presetId} » au lieu de « ${presetId} »`);
  if (manifest.logicalWidth !== 32 || manifest.logicalHeight !== 32)
    problems.push(`dimensions ${manifest.logicalWidth}x${manifest.logicalHeight} au lieu de 32x32`);
  for (const id of requiredAnimations) {
    if (!manifest.animations.some((animation) => animation.id === id)) problems.push(`animation requise absente « ${id} »`);
  }
  if (problems.length > 0) throw new Error(`Manifeste du preset « ${presetId} » invalide : ${problems.join(" ; ")}`);
  const sequences = new Map<string, AvatarSequence>();
  for (const animation of manifest.animations) {
    const frames = await Promise.all(animation.frames.map((frame) => loadImage(base + frame.path)));
    sequences.set(animation.id, {
      id: animation.id,
      timeline: new AnimationTimeline(
        animation.frames.map((frame) => frame.durationMs),
        animation.loop,
      ),
      frames,
      masks: frames.map(opacityMask),
    });
  }
  return { presetId, mirrorMoveWhenGoingLeft: manifest.mirrorMoveWhenGoingLeft === true, sequences };
}

export function animationFor(state: CharacterState): string {
  switch (state) {
    case "idle":
      return Storyboard.idle;
    case "question":
      return Storyboard.request;
    case "needsReview":
    case "difficult":
      return Storyboard.think;
    default:
      return Storyboard.celebrate;
  }
}

export class CompanionAnimationStateMachine {
  private visible = false;
  private appearing = false;
  private disappearing = false;
  private paused = false;
  private continuousReview = false;
  private questionDisplayed = false;
  private invitationDisplayed = false;
  private moving = false;
  private requestPending = false;
  private reaction: string | null = null;
  currentAnimationId: string | null = null;
  private readonly onAnimationRequested: (animationId: string) => void;
  private readonly onHidden: () => void;

  constructor(onAnimationRequested: (animationId: string) => void, onHidden: () => void) {
    this.onAnimationRequested = onAnimationRequested;
    this.onHidden = onHidden;
  }

  get isVisible(): boolean {
    return this.visible;
  }

  setVisible(visible: boolean): void {
    if (visible) {
      if (this.visible && !this.disappearing) return;
      this.visible = true;
      this.appearing = true;
      this.disappearing = false;
      this.resolve(true);
      return;
    }
    if (!this.visible || this.disappearing) return;
    this.appearing = false;
    this.disappearing = true;
    this.resolve(true);
  }

  setPaused(paused: boolean): void {
    if (this.paused === paused) return;
    this.paused = paused;
    if (paused) this.reaction = null;
    this.resolve();
  }

  setContinuousReviewActive(active: boolean): void {
    if (this.continuousReview === active) return;
    this.continuousReview = active;
    this.resolve();
  }

  setQuestionDisplayed(displayed: boolean): void {
    if (this.questionDisplayed === displayed) return;
    this.questionDisplayed = displayed;
    this.requestPending = displayed || this.invitationDisplayed;
    this.resolve(displayed);
  }

  setInvitationDisplayed(displayed: boolean): void {
    if (this.invitationDisplayed === displayed) return;
    this.invitationDisplayed = displayed;
    this.requestPending = displayed || this.questionDisplayed;
    this.resolve(displayed);
  }

  setMoving(moving: boolean): void {
    this.moving = moving;
    this.resolve();
  }

  setReviewState(state: CharacterState): void {
    this.reaction =
      state === "needsReview" || state === "difficult" ? Storyboard.think : state === "correct" || state === "easy" ? Storyboard.celebrate : null;
    this.resolve();
  }

  animationCompleted(animationId: string): void {
    if (this.currentAnimationId !== animationId) return;
    switch (animationId) {
      case Storyboard.appear:
        this.appearing = false;
        break;
      case Storyboard.disappear:
        this.disappearing = false;
        this.visible = false;
        this.currentAnimationId = null;
        this.onHidden();
        return;
      case Storyboard.request:
        this.requestPending = false;
        break;
      case Storyboard.think:
      case Storyboard.celebrate:
        if (this.reaction === animationId) this.reaction = null;
        break;
      default:
        return;
    }
    this.resolve();
  }

  private resolve(forceRestart = false): void {
    if (!this.visible) return;
    const speaking = this.questionDisplayed || this.invitationDisplayed;
    const animationId = this.disappearing
      ? Storyboard.disappear
      : this.appearing
        ? Storyboard.appear
        : this.paused && speaking && this.requestPending
          ? Storyboard.request
          : (this.reaction ??
            (this.paused
              ? speaking || this.continuousReview
                ? Storyboard.idle
                : Storyboard.sleep
              : this.requestPending
                ? Storyboard.request
                : this.moving
                  ? Storyboard.move
                  : Storyboard.idle));
    if (!forceRestart && this.currentAnimationId === animationId) return;
    this.currentAnimationId = animationId;
    this.onAnimationRequested(animationId);
  }
}

const outcomeStates: Record<string, CharacterState> = {
  again: "needsReview",
  hard: "difficult",
  good: "correct",
  easy: "easy",
};

export class CompanionCharacterStateMachine {
  private readonly completed = new Set<string>();
  private active: string | null = null;
  state: CharacterState = "idle";
  private readonly onStateChanged: (state: CharacterState) => void;

  constructor(onStateChanged: (state: CharacterState) => void) {
    this.onStateChanged = onStateChanged;
  }

  beginQuestion(solicitationId: string): boolean {
    if (this.active !== null || this.completed.has(solicitationId)) return false;
    this.active = solicitationId;
    this.setState("question");
    return true;
  }

  completeSolicitation(solicitationId: string, outcome: string | null): boolean {
    if (this.active !== solicitationId || this.completed.has(solicitationId)) return false;
    this.completed.add(solicitationId);
    this.active = null;
    this.setState((outcome && outcomeStates[outcome]) || "idle");
    return true;
  }

  private setState(state: CharacterState): void {
    if (this.state === state) return;
    this.state = state;
    this.onStateChanged(state);
  }
}
