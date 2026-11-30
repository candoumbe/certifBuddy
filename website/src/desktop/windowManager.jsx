import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import {
  Draggable,
  animateAttention,
  animateBoot,
  animateClose,
  animateContent,
  animateMaximize,
  animateMinimize,
  animateOpen,
  gsap,
} from '../motion.jsx';

const COMPACT_QUERY = '(max-width: 760px)';
const WindowManagerContext = createContext(null);

export const WindowManagerProvider = WindowManagerContext.Provider;

export function useWindows() {
  return useContext(WindowManagerContext);
}

function isCompact() {
  return window.matchMedia(COMPACT_QUERY).matches;
}

function useCompact() {
  const [compact, setCompact] = useState(isCompact);
  useEffect(() => {
    const query = window.matchMedia(COMPACT_QUERY);
    const onChange = () => setCompact(query.matches);
    query.addEventListener('change', onChange);
    return () => query.removeEventListener('change', onChange);
  }, []);
  return compact;
}

function replaceHash(id) {
  const url = id && id !== 'accueil' ? `#${id}` : window.location.pathname + window.location.search;
  window.history.replaceState(null, '', url);
}

/**
 * Desktop window manager: open/minimized/closed state, stacking order, focus and geometry.
 * Animations run imperatively on the registered DOM nodes; React only owns the state.
 */
export function useWindowManager(ids, initialOpen) {
  const [windows, setWindows] = useState(() => {
    const state = Object.fromEntries(ids.map((id) => [id, { status: 'closed', z: 0, maximized: false }]));
    initialOpen.forEach((id, index) => {
      state[id] = { ...state[id], status: 'open', z: index + 1 };
    });
    return state;
  });
  const [focused, setFocused] = useState(initialOpen.at(-1) ?? null);

  const stateRef = useRef(windows);
  stateRef.current = windows;
  const focusedRef = useRef(focused);
  focusedRef.current = focused;
  const zRef = useRef(initialOpen.length);
  const elements = useRef(new Map());
  const refCallbacks = useRef(new Map());
  const launchers = useRef(new Map());
  const openFrom = useRef(new Map());
  const restoreGeometry = useRef(new Map());
  const placements = useRef(0);

  const update = useCallback((id, patch) => {
    setWindows((previous) => ({ ...previous, [id]: { ...previous[id], ...patch } }));
  }, []);

  const topmostOpen = useCallback((exclude) => (
    Object.entries(stateRef.current)
      .filter(([id, state]) => id !== exclude && state.status === 'open')
      .sort((a, b) => b[1].z - a[1].z)[0]?.[0] ?? null
  ), []);

  const register = useCallback((id) => {
    if (!refCallbacks.current.has(id)) {
      refCallbacks.current.set(id, (element) => {
        if (element) elements.current.set(id, element);
        else elements.current.delete(id);
      });
    }
    return refCallbacks.current.get(id);
  }, []);

  const focusWindow = useCallback((id) => {
    if (focusedRef.current === id && stateRef.current[id].z === zRef.current) return;
    zRef.current += 1;
    update(id, { z: zRef.current });
    setFocused(id);
    replaceHash(id);
  }, [update]);

  const place = useCallback((element) => {
    const area = element.offsetParent;
    if (!area) return;
    if (isCompact()) {
      gsap.set(element, { x: 0, y: 0 });
      return;
    }
    const areaWidth = area.clientWidth;
    const areaHeight = area.clientHeight;
    const width = element.offsetWidth;
    const height = element.offsetHeight;
    const count = placements.current;
    placements.current += 1;
    // Cascade successive windows like a real desktop, around the visual center.
    const offset = count === 0 ? 0 : (((count - 1) % 5) - 2) * 36;
    const iconColumn = areaWidth > 1000 ? 110 : 0;
    const x = iconColumn + (areaWidth - iconColumn - width) / 2 + offset;
    const y = (areaHeight - height) / 2 - 30 + offset;
    gsap.set(element, {
      x: Math.round(gsap.utils.clamp(8, Math.max(8, areaWidth - width - 8), x)),
      y: Math.round(gsap.utils.clamp(12, Math.max(12, areaHeight - height - 12), y)),
    });
  }, []);

  const afterShow = useCallback((id, previousStatus) => {
    const element = elements.current.get(id);
    if (!element) return;

    if (previousStatus !== 'minimized') place(element);
    if (previousStatus === undefined) {
      animateBoot(element);
      animateContent(element);
      return;
    }

    animateOpen(element, openFrom.current.get(id));
    openFrom.current.delete(id);
    if (previousStatus === 'closed') animateContent(element);
    element.focus({ preventScroll: true });
  }, [place]);

  const open = useCallback((id, launcher) => {
    if (launcher) launchers.current.set(id, launcher);
    const element = elements.current.get(id);

    if (stateRef.current[id].status === 'open') {
      focusWindow(id);
      if (element) {
        animateAttention(element);
        element.focus({ preventScroll: true });
      }
      return;
    }

    openFrom.current.set(id, launcher?.getBoundingClientRect() ?? null);
    zRef.current += 1;
    update(id, { status: 'open', z: zRef.current });
    setFocused(id);
    replaceHash(id);
  }, [focusWindow, update]);

  const handFocusAfterHide = useCallback((id, preferred) => {
    const next = topmostOpen(id);
    setFocused(next);
    replaceHash(next);
    if (preferred?.isConnected && preferred.offsetParent) preferred.focus();
    else if (next) elements.current.get(next)?.focus({ preventScroll: true });
  }, [topmostOpen]);

  const close = useCallback((id) => {
    const element = elements.current.get(id);
    if (!element) return;
    animateClose(element, () => {
      gsap.set(element, { clearProps: 'width,height' });
      update(id, { status: 'closed', maximized: false });
      handFocusAfterHide(id, launchers.current.get(id));
    });
  }, [handFocusAfterHide, update]);

  const minimize = useCallback((id) => {
    const element = elements.current.get(id);
    const button = document.querySelector(`[data-taskbar-for="${id}"]`);
    if (!element) return;
    animateMinimize(element, button?.getBoundingClientRect(), () => {
      update(id, { status: 'minimized' });
      handFocusAfterHide(id, button);
    });
  }, [handFocusAfterHide, update]);

  const toggleMaximize = useCallback((id) => {
    const element = elements.current.get(id);
    const area = element?.offsetParent;
    if (!element || !area) return;
    focusWindow(id);

    if (!stateRef.current[id].maximized) {
      restoreGeometry.current.set(id, {
        x: gsap.getProperty(element, 'x'),
        y: gsap.getProperty(element, 'y'),
        width: element.offsetWidth,
        height: element.offsetHeight,
      });
      update(id, { maximized: true });
      animateMaximize(element, { x: 0, y: 0, width: area.clientWidth, height: area.clientHeight });
    } else {
      update(id, { maximized: false });
      const geometry = restoreGeometry.current.get(id);
      animateMaximize(element, geometry, () => gsap.set(element, { clearProps: 'width,height' }));
    }
  }, [focusWindow, update]);

  // Windows-like taskbar: minimize the active window, focus a background one, or (re)open it.
  const taskbarActivate = useCallback((id, button) => {
    const state = stateRef.current[id];
    if (state.status === 'open' && focusedRef.current === id) {
      minimize(id);
    } else if (state.status === 'open') {
      focusWindow(id);
      elements.current.get(id)?.focus({ preventScroll: true });
    } else {
      open(id, button);
    }
  }, [focusWindow, minimize, open]);

  useEffect(() => {
    const onResize = () => {
      Object.entries(stateRef.current).forEach(([id, state]) => {
        const element = elements.current.get(id);
        const area = element?.offsetParent;
        if (state.status !== 'open' || !area) return;
        if (state.maximized) {
          gsap.set(element, { width: area.clientWidth, height: area.clientHeight });
        } else if (isCompact()) {
          gsap.set(element, { x: 0, y: 0 });
        } else {
          gsap.set(element, {
            x: gsap.utils.clamp(8 - element.offsetWidth + 120, area.clientWidth - 120, gsap.getProperty(element, 'x')),
            y: gsap.utils.clamp(0, Math.max(0, area.clientHeight - 44), gsap.getProperty(element, 'y')),
          });
        }
      });
    };
    window.addEventListener('resize', onResize);
    return () => window.removeEventListener('resize', onResize);
  }, []);

  return useMemo(() => ({
    windows,
    focused,
    register,
    open,
    close,
    minimize,
    toggleMaximize,
    focusWindow,
    taskbarActivate,
    afterShow,
  }), [windows, focused, register, open, close, minimize, toggleMaximize, focusWindow, taskbarActivate, afterShow]);
}

function ControlIcon({ type }) {
  const paths = {
    minimize: <path d="M1 5h8" />,
    maximize: <rect x="1.5" y="1.5" width="7" height="7" />,
    restore: <><rect x="1.5" y="3" width="5.5" height="5.5" /><path d="M3 3V1.5h5.5V7H7" /></>,
    close: <path d="m1.5 1.5 7 7m0-7-7 7" />,
  };
  return <svg viewBox="0 0 10 10" aria-hidden="true">{paths[type]}</svg>;
}

/** A draggable desktop window driven by the window manager. */
export function WindowFrame({ id, title, icon, className = '', labelledBy, toolbar, statusBar, children }) {
  const manager = useWindows();
  const state = manager.windows[id];
  const compact = useCompact();
  const elementRef = useRef(null);
  const titlebarRef = useRef(null);
  const dragRef = useRef(null);
  const previousStatus = useRef(undefined);
  const managerRef = useRef(manager);
  managerRef.current = manager;
  const registerRef = manager.register(id);

  const setElement = useCallback((element) => {
    elementRef.current = element;
    registerRef(element);
  }, [registerRef]);

  useLayoutEffect(() => {
    const previous = previousStatus.current;
    previousStatus.current = state.status;
    if (state.status === 'open' && previous !== 'open') managerRef.current.afterShow(id, previous);
  }, [id, state.status]);

  useEffect(() => {
    const [drag] = Draggable.create(elementRef.current, {
      trigger: titlebarRef.current,
      type: 'x,y',
      dragClickables: false,
      zIndexBoost: false,
      onPress() {
        managerRef.current.focusWindow(id);
        const area = elementRef.current.offsetParent;
        if (!area) return;
        this.applyBounds({
          minX: -(elementRef.current.offsetWidth - 120),
          maxX: area.clientWidth - 120,
          minY: 0,
          maxY: area.clientHeight - 44,
        });
      },
    });
    dragRef.current = drag;
    return () => drag.kill();
  }, [id]);

  useEffect(() => {
    const drag = dragRef.current;
    if (!drag) return;
    if (state.maximized || compact) drag.disable();
    else drag.enable();
  }, [state.maximized, compact]);

  const isFocused = manager.focused === id;

  return (
    <section
      ref={setElement}
      id={id}
      className={`app-window ${className}${isFocused ? ' is-focused' : ''}${state.maximized ? ' is-maximized' : ''}`}
      role="dialog"
      aria-labelledby={labelledBy}
      hidden={state.status !== 'open'}
      tabIndex={-1}
      style={{ zIndex: 10 + state.z }}
      onPointerDown={() => manager.focusWindow(id)}
      onKeyDown={(event) => {
        if (event.key === 'Escape') {
          event.stopPropagation();
          manager.close(id);
        }
      }}
    >
      <div
        className="window-titlebar"
        ref={titlebarRef}
        onDoubleClick={(event) => {
          if (!compact && !event.target.closest('button')) manager.toggleMaximize(id);
        }}
      >
        <span className="window-icon" aria-hidden="true">{icon}</span>
        <span className="window-title" aria-hidden="true">{title}</span>
        <span className="window-controls">
          <button type="button" className="window-control" onClick={() => manager.minimize(id)} aria-label="Réduire la fenêtre">
            <ControlIcon type="minimize" />
          </button>
          <button
            type="button"
            className="window-control window-control-maximize"
            onClick={() => manager.toggleMaximize(id)}
            aria-label={state.maximized ? 'Restaurer la fenêtre' : 'Agrandir la fenêtre'}
          >
            <ControlIcon type={state.maximized ? 'restore' : 'maximize'} />
          </button>
          <button type="button" className="window-control window-control-close" onClick={() => manager.close(id)} aria-label="Fermer la fenêtre">
            <ControlIcon type="close" />
          </button>
        </span>
      </div>
      {toolbar && <div className="window-toolbar" aria-hidden="true">{toolbar}</div>}
      <div className="window-body">{children}</div>
      {statusBar && <div className="window-statusbar" aria-hidden="true">{statusBar}</div>}
    </section>
  );
}
