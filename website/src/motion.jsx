import { Fragment, useEffect, useState } from 'react';
import gsap from 'gsap';
import { Draggable } from 'gsap/Draggable';
import { useGSAP } from '@gsap/react';

gsap.registerPlugin(Draggable, useGSAP);

const MOTION_OK = '(prefers-reduced-motion: no-preference)';
const BOOP_SELECTOR = '[data-boop]';

export function prefersReducedMotion() {
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

/** Wraps each word so it can be revealed independently (masked slide). */
export function SplitWords({ text }) {
  const words = text.split(' ');
  return words.map((word, index) => (
    <Fragment key={`${word}-${index}`}>
      <span className="word"><span className="word-inner">{word}</span></span>
      {index < words.length - 1 ? ' ' : null}
    </Fragment>
  ));
}

function randomBetween(min, max) {
  return Math.floor(Math.random() * (max - min)) + min;
}

function createSparkle() {
  return {
    id: `${Date.now()}-${Math.random()}`,
    createdAt: Date.now(),
    size: randomBetween(10, 22),
    style: { top: `${randomBetween(-10, 90)}%`, left: `${randomBetween(-4, 100)}%` },
    color: Math.random() > 0.3 ? '#ffc33c' : '#8c9fff',
  };
}

/** Sparkles that pop in and out around their children, in the spirit of Josh Comeau's whimsical UI. */
export function Sparkles({ children, className = '' }) {
  const [sparkles, setSparkles] = useState([]);

  useEffect(() => {
    if (!window.matchMedia(MOTION_OK).matches) return undefined;

    let timer;
    const schedule = () => {
      timer = window.setTimeout(() => {
        const now = Date.now();
        setSparkles((current) => [
          ...current.filter((sparkle) => now - sparkle.createdAt < 750),
          createSparkle(),
        ]);
        schedule();
      }, randomBetween(260, 620));
    };
    schedule();
    return () => window.clearTimeout(timer);
  }, []);

  return (
    <span className={`sparkle-wrap ${className}`.trim()}>
      {sparkles.map((sparkle) => (
        <span className="sparkle" key={sparkle.id} style={sparkle.style} aria-hidden="true">
          <svg width={sparkle.size} height={sparkle.size} viewBox="0 0 68 68" fill="none">
            <path
              d="M26.5 25.5C19.07 33.38 0 34 0 34s19.13.31 26.5 8.5C33.23 49.98 34 68 34 68s.18-17.6 7.5-25.5C49.32 34.07 68 34 68 34s-18.75-.46-26.5-8.5C34.25 17.98 34 0 34 0s-.31 17.98-7.5 25.5Z"
              fill={sparkle.color}
            />
          </svg>
        </span>
      ))}
      <span className="sparkle-content">{children}</span>
    </span>
  );
}

function setupBoops(root) {
  const onEnter = (event) => {
    const element = event.target.closest?.(BOOP_SELECTOR);
    if (!element || element.contains(event.relatedTarget)) return;
    const rotation = Number(element.dataset.boop || 12);
    gsap.timeline({ overwrite: true })
      .to(element, { rotation, scale: 1.12, duration: 0.14, ease: 'power2.out' })
      .to(element, { rotation: 0, scale: 1, duration: 0.9, ease: 'elastic.out(1.1, 0.28)' });
  };

  // Delegated so icons inside windows opened later boop too.
  root.addEventListener('pointerover', onEnter);
  return () => root.removeEventListener('pointerover', onEnter);
}

/** Boot sequence of the desktop: taskbar slides up, icons pop in. */
export function useDesktopIntro(scopeRef) {
  useGSAP(() => {
    const mm = gsap.matchMedia();
    mm.add(MOTION_OK, () => {
      gsap.timeline()
        .from('.taskbar', { yPercent: 110, duration: 0.6, ease: 'power3.out' })
        .from('.desktop-icon', { y: 24, scale: 0.4, opacity: 0, duration: 0.55, stagger: 0.06, ease: 'back.out(2.2)' }, 0.1)
        .from('.wallpaper-sun', { y: 30, duration: 1.6, ease: 'power2.out' }, 0);
      return setupBoops(scopeRef.current);
    });
    return () => mm.revert();
  }, { scope: scopeRef });
}

function centerDelta(element, rect) {
  const box = element.getBoundingClientRect();
  return {
    dx: rect.left + rect.width / 2 - (box.left + box.width / 2),
    dy: rect.top + rect.height / 2 - (box.top + box.height / 2),
  };
}

/** Grows a window out of the icon or taskbar button that launched it. */
export function animateOpen(element, fromRect) {
  gsap.killTweensOf(element);
  gsap.set(element, { opacity: 1, scale: 1 });
  if (!fromRect || prefersReducedMotion()) return;

  const x = gsap.getProperty(element, 'x');
  const y = gsap.getProperty(element, 'y');
  const { dx, dy } = centerDelta(element, fromRect);
  gsap.fromTo(
    element,
    { x: x + dx, y: y + dy, scale: 0.1, opacity: 0 },
    { x, y, scale: 1, opacity: 1, duration: 0.5, ease: 'back.out(1.15)' },
  );
}

export function animateClose(element, done) {
  if (prefersReducedMotion()) {
    done();
    return;
  }
  const y = gsap.getProperty(element, 'y');
  gsap.to(element, {
    scale: 0.9,
    opacity: 0,
    y: y + 18,
    duration: 0.2,
    ease: 'power2.in',
    onComplete: () => {
      gsap.set(element, { y, scale: 1 });
      done();
    },
  });
}

/** Shrinks a window into its taskbar button. */
export function animateMinimize(element, toRect, done) {
  if (!toRect || prefersReducedMotion()) {
    done();
    return;
  }
  const x = gsap.getProperty(element, 'x');
  const y = gsap.getProperty(element, 'y');
  const { dx, dy } = centerDelta(element, toRect);
  gsap.to(element, {
    x: x + dx,
    y: y + dy,
    scale: 0.08,
    opacity: 0,
    duration: 0.38,
    ease: 'power3.in',
    onComplete: () => {
      gsap.set(element, { x, y, scale: 1 });
      done();
    },
  });
}

/** Little bounce when the user launches a window that is already open. */
export function animateAttention(element) {
  if (prefersReducedMotion()) return;
  gsap.fromTo(element, { scale: 1 }, { scale: 1.025, duration: 0.12, yoyo: true, repeat: 1, ease: 'power1.inOut' });
}

/** Reveals the window content each time it opens. */
export function animateContent(element) {
  if (prefersReducedMotion()) return;
  const words = element.querySelectorAll('.window-heading .word-inner, h1 .word-inner');
  const items = element.querySelectorAll('[data-reveal]');
  if (words.length) {
    gsap.fromTo(words, { yPercent: 110, rotate: 6 }, { yPercent: 0, rotate: 0, duration: 0.6, stagger: 0.05, delay: 0.15, ease: 'back.out(1.6)' });
  }
  if (items.length) {
    gsap.fromTo(items, { y: 28, opacity: 0 }, { y: 0, opacity: 1, duration: 0.55, stagger: 0.07, delay: 0.25, ease: 'back.out(1.5)' });
  }
  const accent = element.querySelector('.headline-accent');
  if (accent) gsap.fromTo(accent, { '--underline-scale': 0 }, { '--underline-scale': 1, duration: 0.6, delay: 0.6, ease: 'power3.out' });
}

export function animateMaximize(element, to, done) {
  gsap.to(element, { ...to, duration: prefersReducedMotion() ? 0 : 0.32, ease: 'power3.inOut', onComplete: done });
}

/** First window shown when the page loads. */
export function animateBoot(element) {
  if (prefersReducedMotion()) return;
  gsap.from(element, { y: '+=50', scale: 0.92, opacity: 0, duration: 0.7, delay: 0.25, ease: 'back.out(1.4)' });
}

export { gsap, Draggable };
