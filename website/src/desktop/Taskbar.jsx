import { useEffect, useState } from 'react';
import { PixelCompanion } from '../PixelCompanion.jsx';
import { DownloadIcon } from '../icons.jsx';
import { useWindows } from './windowManager.jsx';

function useClock() {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 15000);
    return () => window.clearInterval(timer);
  }, []);
  return now;
}

/** Windows-like taskbar: one button per window, reflecting whether it is open, minimized or active. */
export function Taskbar({ apps, onDownload, downloading }) {
  const manager = useWindows();
  const now = useClock();
  const time = now.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' });
  const date = now.toLocaleDateString('fr-FR', { day: '2-digit', month: '2-digit', year: 'numeric' });

  const stateClass = (id) => {
    const state = manager.windows[id];
    const running = state.status !== 'closed';
    const active = state.status === 'open' && manager.focused === id;
    return `${running ? ' is-running' : ''}${active ? ' is-active' : ''}`;
  };

  const [home, ...others] = apps;

  return (
    <nav className="taskbar" aria-label="Barre des tâches">
      <button
        type="button"
        className={`taskbar-start${stateClass(home.id)}`}
        data-taskbar-for={home.id}
        aria-label="Certif Buddy"
        aria-pressed={manager.focused === home.id && manager.windows[home.id].status === 'open'}
        onClick={(event) => manager.taskbarActivate(home.id, event.currentTarget)}
      >
        <span data-boop="-14"><PixelCompanion presetId="preset-owl" /></span>
      </button>
      <ul className="taskbar-apps">
        {others.map((app) => (
          <li key={app.id}>
            <button
              type="button"
              className={`taskbar-app${stateClass(app.id)}`}
              data-taskbar-for={app.id}
              aria-pressed={manager.focused === app.id && manager.windows[app.id].status === 'open'}
              onClick={(event) => manager.taskbarActivate(app.id, event.currentTarget)}
              title={app.label}
              aria-label={app.label}
            >
              <span className="taskbar-app-icon" aria-hidden="true">{app.icon}</span>
              <span className="taskbar-app-label">{app.label}</span>
            </button>
          </li>
        ))}
      </ul>
      <div className="taskbar-tray">
        <button type="button" className="taskbar-download" onClick={onDownload} disabled={downloading}>
          <DownloadIcon /> <span>Télécharger</span>
        </button>
        <span className="taskbar-lang" aria-hidden="true">FRA</span>
        <time className="taskbar-clock" dateTime={now.toISOString()} aria-hidden="true">
          <span>{time}</span>
          <span>{date}</span>
        </time>
      </div>
    </nav>
  );
}
