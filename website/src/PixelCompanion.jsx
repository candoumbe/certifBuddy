import { useEffect, useRef, useState } from 'react';
import { getPreset } from './avatars.js';

const reduceMotionQuery = typeof window !== 'undefined'
  ? window.matchMedia('(prefers-reduced-motion: reduce)')
  : null;

/**
 * Plays a sprite animation from the desktop app's avatar presets.
 * Non-looping animations call onEnd once their last frame has been shown.
 */
export function PixelCompanion({ presetId, animation = 'idle', onEnd, className = '', label }) {
  const preset = getPreset(presetId);
  const clipId = preset.animations[animation] ? animation : 'idle';
  const clip = preset.animations[clipId];
  const clipKey = `${preset.id}:${clipId}`;
  const [playhead, setPlayhead] = useState({ key: clipKey, index: 0 });
  const frameIndex = playhead.key === clipKey ? playhead.index : 0;
  const onEndRef = useRef(onEnd);
  onEndRef.current = onEnd;

  useEffect(() => {
    if (reduceMotionQuery?.matches) {
      if (!clip.loop) onEndRef.current?.();
      return undefined;
    }

    const isLast = frameIndex >= clip.frames.length - 1;
    const timer = window.setTimeout(() => {
      if (!isLast) {
        setPlayhead({ key: clipKey, index: frameIndex + 1 });
      } else if (clip.loop) {
        setPlayhead({ key: clipKey, index: 0 });
      } else {
        onEndRef.current?.();
      }
    }, clip.frames[frameIndex].durationMs);

    return () => window.clearTimeout(timer);
  }, [clip, clipKey, frameIndex]);

  return (
    <img
      className={`pixel-companion ${className}`.trim()}
      src={clip.frames[frameIndex].src}
      alt={label ?? ''}
      draggable="false"
      width="32"
      height="32"
    />
  );
}
