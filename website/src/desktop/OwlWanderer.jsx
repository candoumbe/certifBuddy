import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import { PixelCompanion } from '../PixelCompanion.jsx';
import { ArrowRight, Check, RatingIcon } from '../icons.jsx';

const QUESTIONS = [
  {
    question: 'Que fait la répétition espacée\u00a0?',
    answer: 'Elle vous fait revoir chaque carte juste avant que vous ne l’oubliiez.',
  },
  {
    question: 'Pourquoi s’autoévaluer après chaque réponse\u00a0?',
    answer: 'Votre note décide quand la carte reviendra\u00a0: plus tôt si c’était difficile, plus tard si c’était facile.',
  },
  {
    question: 'Combien de temps prend une question\u00a0?',
    answer: 'Quelques secondes\u00a0: on répond, on s’évalue, on retourne à son travail.',
  },
];

const RATINGS = [
  ['retry', 'À revoir', 'Elle reviendra très vite.'],
  ['hard', 'Difficile', 'Elle reviendra bientôt.'],
  ['good', 'Correct', 'Elle reviendra un peu plus tard.'],
  ['easy', 'Facile', 'Elle peut attendre plus longtemps.'],
];

const NEXT_ANIMATION = { appear: 'idle', request: 'think', think: 'idle', celebrate: 'idle' };
const WALK_SPEED = 75;

function prefersReducedMotion() {
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

function QuizBubble({ side, onClose, onRated }) {
  const [index, setIndex] = useState(0);
  const [revealed, setRevealed] = useState(false);
  const [rating, setRating] = useState(null);
  const bubbleRef = useRef(null);
  const firstRatingRef = useRef(null);
  const nextRef = useRef(null);
  const card = QUESTIONS[index];

  useEffect(() => {
    bubbleRef.current?.focus();
  }, [index]);

  // The reveal button disappears on click, so hand focus to the first rating to keep keyboard users in the bubble.
  useEffect(() => {
    if (revealed) firstRatingRef.current?.focus();
  }, [revealed]);

  useEffect(() => {
    if (rating) nextRef.current?.focus();
  }, [rating]);

  useEffect(() => {
    const onKeyDown = (event) => {
      const active = document.activeElement;
      const focusInBubble = bubbleRef.current?.contains(active) || active === document.body;
      if (event.key === 'Escape' && focusInBubble) onClose();
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, [onClose]);

  const next = () => {
    setIndex((index + 1) % QUESTIONS.length);
    setRevealed(false);
    setRating(null);
  };

  return (
    <div
      className={`owl-bubble owl-bubble-${side}`}
      id="owl-bubble"
      role="dialog"
      aria-labelledby="owl-bubble-question"
      tabIndex={-1}
      ref={bubbleRef}
    >
      <div className="owl-bubble-head">
        <span>Question {index + 1} / {QUESTIONS.length}</span>
        <button type="button" className="owl-bubble-close" onClick={onClose} aria-label="Fermer la question">×</button>
      </div>
      <p className="owl-bubble-question" id="owl-bubble-question">{card.question}</p>

      {!revealed ? (
        <button type="button" className="owl-bubble-reveal" onClick={() => setRevealed(true)}>
          Afficher la réponse <ArrowRight />
        </button>
      ) : (
        <>
          <p className="owl-bubble-answer"><Check /> {card.answer}</p>
          {rating ? (
            <div className="owl-bubble-done" aria-live="polite">
              <strong>{rating[1]}</strong> — {rating[2]}
              <button type="button" className="owl-bubble-next" onClick={next} ref={nextRef}>
                Question suivante <ArrowRight />
              </button>
            </div>
          ) : (
            <div className="owl-bubble-ratings" role="group" aria-label="Comment l’avez-vous trouvée ?">
              {RATINGS.map((item, ratingIndex) => (
                <button
                  type="button"
                  key={item[0]}
                  ref={ratingIndex === 0 ? firstRatingRef : undefined}
                  onClick={() => {
                    setRating(item);
                    onRated();
                  }}
                >
                  <RatingIcon type={item[0]} /> {item[1]}
                </button>
              ))}
            </div>
          )}
        </>
      )}
    </div>
  );
}

/** The owl strolls along the bottom of the desktop like the real companion and asks questions when clicked. */
export function OwlWanderer({ open, onOpenChange }) {
  const trackRef = useRef(null);
  const walkerRef = useRef(null);
  const buttonRef = useRef(null);
  const [animation, setAnimation] = useState('appear');
  const [facingLeft, setFacingLeft] = useState(false);
  const [bubbleSide, setBubbleSide] = useState('right');

  const maxX = useCallback(
    () => Math.max(0, (trackRef.current?.clientWidth ?? 0) - (walkerRef.current?.offsetWidth ?? 0)),
    [],
  );

  useLayoutEffect(() => {
    gsap.set(walkerRef.current, { x: maxX() * 0.72 });
    const onResize = () => {
      gsap.set(walkerRef.current, { x: Math.min(gsap.getProperty(walkerRef.current, 'x'), maxX()) });
    };
    window.addEventListener('resize', onResize);
    return () => window.removeEventListener('resize', onResize);
  }, [maxX]);

  useEffect(() => {
    const walker = walkerRef.current;

    if (open) {
      gsap.killTweensOf(walker);
      setBubbleSide(gsap.getProperty(walker, 'x') > maxX() / 2 ? 'right' : 'left');
      setAnimation('request');
      return undefined;
    }

    if (prefersReducedMotion()) return undefined;

    let timer;
    let tween;
    const rest = () => {
      setAnimation(Math.random() < 0.2 ? 'sleep' : 'idle');
      timer = window.setTimeout(walk, gsap.utils.random(1800, 4200));
    };
    const walk = () => {
      const max = maxX();
      const from = gsap.getProperty(walker, 'x');
      let to = gsap.utils.random(0, max);
      if (Math.abs(to - from) < 160) to = from > max / 2 ? from - 220 : from + 220;
      to = gsap.utils.clamp(0, max, to);
      setFacingLeft(to < from);
      setAnimation('move');
      tween = gsap.to(walker, { x: to, duration: Math.abs(to - from) / WALK_SPEED, ease: 'none', onComplete: rest });
    };

    timer = window.setTimeout(walk, 2600);
    return () => {
      window.clearTimeout(timer);
      tween?.kill();
    };
  }, [open, maxX]);

  const close = () => {
    onOpenChange(false);
    buttonRef.current?.focus();
  };

  return (
    <div className="owl-track" ref={trackRef}>
      <div className="owl-walker" ref={walkerRef}>
        {open && (
          <QuizBubble side={bubbleSide} onClose={close} onRated={() => setAnimation('celebrate')} />
        )}
        <button
          type="button"
          className="owl-button"
          ref={buttonRef}
          aria-expanded={open}
          aria-controls={open ? 'owl-bubble' : undefined}
          aria-label="Demander une question à la chouette"
          onClick={() => onOpenChange(!open)}
        >
          <span className={`owl-sprite${facingLeft ? ' is-flipped' : ''}`}>
            <PixelCompanion
              presetId="preset-owl"
              animation={animation}
              onEnd={() => setAnimation((current) => NEXT_ANIMATION[current] ?? 'idle')}
            />
          </span>
          <span className="owl-shadow" aria-hidden="true" />
        </button>
      </div>
    </div>
  );
}
