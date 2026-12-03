import React, { useCallback, useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { avatarPresets, getPreset } from './avatars.js';
import { PixelCompanion } from './PixelCompanion.jsx';
import { Screenshot } from './Screenshot.jsx';
import { Sparkles, SplitWords, useDesktopIntro } from './motion.jsx';
import { ArrowRight, Check, DownloadIcon, PixelIcon, WindowsMark } from './icons.jsx';
import { WindowFrame, WindowManagerProvider, useWindowManager, useWindows } from './desktop/windowManager.jsx';
import { OwlWanderer } from './desktop/OwlWanderer.jsx';
import { Taskbar } from './desktop/Taskbar.jsx';
import { Wallpaper } from './desktop/Wallpaper.jsx';
import { getLatestInstaller } from './release.js';
import './styles.css';

const APPS = [
  { id: 'accueil', label: 'Certif Buddy', file: 'Certif Buddy', icon: <PixelCompanion presetId="preset-owl" /> },
  { id: 'methode', label: 'Méthode', file: 'methode.txt', icon: <PixelIcon name="notepad" /> },
  { id: 'compagnons', label: 'Compagnons', file: 'Compagnons', icon: <PixelCompanion presetId="preset-fox" /> },
  { id: 'apercu', label: 'Aperçu', file: 'Captures', icon: <PixelIcon name="picture" /> },
  { id: 'confidentialite', label: 'Confidentialité', file: 'Confidentialité', icon: <PixelIcon name="shield" /> },
  { id: 'faq', label: 'Aide', file: 'Aide', icon: <PixelIcon name="help" /> },
  { id: 'telecharger', label: 'Installer', file: 'setup.exe', icon: <PixelIcon name="installer" /> },
];

const APP_IDS = APPS.map((app) => app.id);

function DownloadButton({ onDownload, downloading, variant = '', children = 'Télécharger pour Windows' }) {
  return (
    <button type="button" className={`pushable ${variant}`.trim()} onClick={onDownload} disabled={downloading}>
      <span className="pushable-shadow" aria-hidden="true" />
      <span className="pushable-edge" aria-hidden="true" />
      <span className="pushable-front">
        <WindowsMark /> {children} <DownloadIcon />
      </span>
    </button>
  );
}

function WindowHeading({ id, children }) {
  return <h2 className="window-heading" id={id}><SplitWords text={children} /></h2>;
}

/* ---------- Desktop (hero) ---------- */

function Toast({ onAnswer }) {
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    const show = window.setTimeout(() => setVisible(true), 3200);
    const hide = window.setTimeout(() => setVisible(false), 16000);
    return () => {
      window.clearTimeout(show);
      window.clearTimeout(hide);
    };
  }, []);

  return (
    <div className={`toast${visible ? ' is-visible' : ''}`} role="status">
      {visible && (
        <>
          <div className="toast-head">
            <PixelCompanion presetId="preset-owl" />
            <span>Certif Buddy</span>
            <span className="toast-time">maintenant</span>
            <button type="button" className="toast-close" onClick={() => setVisible(false)} aria-label="Fermer la notification">×</button>
          </div>
          <strong>Une question vous attend.</strong>
          <p>La chouette a préparé trois cartes. Ça prend dix secondes.</p>
          <button
            type="button"
            className="win-button win-button-primary"
            onClick={() => {
              setVisible(false);
              onAnswer();
            }}
          >
            Répondre
          </button>
        </>
      )}
    </div>
  );
}

function DesktopIcons() {
  const manager = useWindows();
  return (
    <nav className="desktop-icons" aria-label="Raccourcis du bureau">
      {APPS.map((app) => (
        <button
          type="button"
          className="desktop-icon"
          key={app.id}
          onClick={(event) => manager.open(app.id, event.currentTarget)}
        >
          <span className="desktop-icon-image" data-boop="-10" aria-hidden="true">{app.icon}</span>
          <span className="desktop-icon-label">{app.file}</span>
        </button>
      ))}
    </nav>
  );
}

function HomeWindow({ onAskOwl, onDownload, downloading }) {
  return (
    <WindowFrame
      id="accueil"
      className="hero-window"
      title="Certif Buddy"
      icon={<PixelCompanion presetId="preset-owl" />}
      labelledBy="hero-title"
      statusBar={<><span>Windows 64 bits</span><span>Sans compte</span><span>100&nbsp;% local</span><span>FR · EN</span></>}
    >
      <p className="hero-kicker">Votre allié de révision, posé sur le bureau</p>
      <h1 id="hero-title">
        <SplitWords text={'La prochaine certification\u00a0?'} />{' '}
        <Sparkles className="headline-accent"><SplitWords text="Elle se prépare." /></Sparkles>
      </h1>
      <p className="hero-description">
        Une chouette pixelisée vit en bas de votre écran. De temps en temps, elle vous tend une question.
        Vous répondez, vous vous évaluez, et la carte revient au bon moment.
      </p>
      <div className="hero-actions">
        <DownloadButton onDownload={onDownload} downloading={downloading} />
        <button className="win-button" type="button" onClick={onAskOwl}>
          Essayer avec la chouette <ArrowRight />
        </button>
      </div>
      <p className="hero-hint">Ouvrez les icônes du bureau pour découvrir l’application.</p>
    </WindowFrame>
  );
}

/* ---------- Méthode : Bloc-notes ---------- */

const STEPS = [
  {
    title: 'Choisissez un paquet',
    text: 'Des paquets de questions sont fournis à l’installation. Importez-en d’autres ou créez vos propres cartes, avec du texte mis en forme et des images.',
  },
  {
    title: 'Réglez votre rythme',
    text: '« 3 questions toutes les 27 minutes » : le compagnon vous sollicite à la cadence choisie. Besoin d’une question tout de suite ? Un clic sur lui suffit.',
  },
  {
    title: 'Répondez, puis évaluez-vous',
    text: 'À revoir, Difficile, Correct ou Facile : votre réponse décide du moment où la carte reviendra. Ce que vous maîtrisez s’espace, le reste revient plus vite.',
  },
];

function MethodWindow() {
  return (
    <WindowFrame
      id="methode"
      className="window-notepad"
      title="methode.txt — Bloc-notes"
      icon={<PixelIcon name="notepad" />}
      labelledBy="methode-title"
      toolbar={<><span>Fichier</span><span>Modifier</span><span>Affichage</span></>}
      statusBar={<><span>Ln 9, Col 42</span><span>100 %</span><span>Windows (CRLF)</span><span>UTF-8</span></>}
    >
      <WindowHeading id="methode-title">Trois gestes, puis l’habitude s’installe.</WindowHeading>
      <p className="window-lead">Pas de longues sessions à planifier : de courtes révisions glissées dans votre journée.</p>
      <ol className="notepad-steps">
        {STEPS.map((step, index) => (
          <li key={step.title} data-reveal>
            <span className="notepad-number" data-boop="-8">{index + 1}.</span>
            <div>
              <h3>{step.title}</h3>
              <p>{step.text}</p>
            </div>
          </li>
        ))}
      </ol>
      <span className="notepad-caret" aria-hidden="true" />
    </WindowFrame>
  );
}

/* ---------- Compagnons : Paramètres ---------- */

const COMPANION_MOODS = [
  ['idle', 'Au repos'],
  ['request', 'Une question\u00a0!'],
  ['think', 'Réflexion'],
  ['celebrate', 'Bravo'],
  ['move', 'Promenade'],
  ['sleep', 'Sieste'],
];

function CompanionsWindow() {
  const [presetId, setPresetId] = useState('preset-owl');
  const [mood, setMood] = useState('idle');
  const preset = getPreset(presetId);
  const resetMood = useCallback(() => setMood('idle'), []);
  const moodIsLoop = preset.animations[mood]?.loop ?? true;

  return (
    <WindowFrame
      id="compagnons"
      className="window-settings"
      title="Paramètres"
      icon={<PixelCompanion presetId="preset-owl" />}
      labelledBy="compagnons-title"
    >
      <div className="settings-layout">
        <div className="settings-nav" aria-hidden="true">
          <span>Accueil</span>
          <span>Rythme</span>
          <span className="is-active">Apparence</span>
          <span>Réunions</span>
          <span>Langue</span>
        </div>
        <div className="settings-main">
          <p className="settings-breadcrumb" aria-hidden="true">Paramètres › Apparence</p>
          <WindowHeading id="compagnons-title">Un petit voisin de bureau, à votre image.</WindowHeading>
          <p className="window-lead">
            Il se promène sur votre écran, vous tend une question, fête vos progrès et fait la sieste
            quand vous êtes absent. Choisissez l’apparence qui vous ressemble.
          </p>

          <div className="companions-layout">
            <div className="companion-showcase" data-reveal>
              <div className="showcase-stage">
                <PixelCompanion
                  key={preset.id}
                  presetId={preset.id}
                  animation={mood}
                  onEnd={moodIsLoop ? undefined : resetMood}
                  label={`${preset.name}, animation ${COMPANION_MOODS.find(([id]) => id === mood)?.[1] ?? ''}`}
                />
              </div>
              <div className="showcase-name">{preset.name}</div>
              <div className="mood-picker" role="group" aria-label="Animations du compagnon">
                {COMPANION_MOODS.map(([id, label]) => (
                  <button
                    key={id}
                    type="button"
                    className={`mood-button${mood === id ? ' is-selected' : ''}`}
                    aria-pressed={mood === id}
                    onClick={() => setMood(id)}
                  >
                    {label}
                  </button>
                ))}
              </div>
            </div>

            <div className="preset-grid" data-reveal role="radiogroup" aria-label="Apparence du compagnon">
              {avatarPresets.map((item) => (
                <button
                  key={item.id}
                  type="button"
                  role="radio"
                  aria-checked={item.id === presetId}
                  className={`preset-tile${item.id === presetId ? ' is-selected' : ''}`}
                  onClick={() => {
                    setPresetId(item.id);
                    setMood('appear');
                  }}
                >
                  <PixelCompanion presetId={item.id} />
                  <span>{item.name}</span>
                </button>
              ))}
            </div>
          </div>
        </div>
      </div>
    </WindowFrame>
  );
}

/* ---------- Aperçu : Explorateur ---------- */

const SCREENSHOTS = [
  {
    file: 'accueil.png',
    title: 'Un accueil qui va à l’essentiel',
    text: 'Vos paquets actifs, les cartes à revoir aujourd’hui et le rythme du compagnon, sur un seul écran.',
  },
  {
    file: 'revision.png',
    title: 'La question vient à vous',
    text: 'Le compagnon affiche la question à côté de lui, vous révélez la réponse et vous vous évaluez en un clic.',
  },
  {
    file: 'statistiques.png',
    title: 'Des progrès visibles',
    text: 'Activité quotidienne, répartition des réponses et évolution des niveaux de vos cartes.',
  },
  {
    file: 'bibliotheque.png',
    title: 'Vos paquets, vos cartes',
    text: 'Parcourez la bibliothèque, importez un paquet et éditez vos cartes avec un aperçu immédiat.',
  },
];

function TourWindow() {
  const [selected, setSelected] = useState(0);
  const shot = SCREENSHOTS[selected];

  return (
    <WindowFrame
      id="apercu"
      className="window-explorer"
      title="Captures — Explorateur de fichiers"
      icon={<PixelIcon name="picture" />}
      labelledBy="apercu-title"
      toolbar={<span className="explorer-path">Ce PC › Images › Certif Buddy</span>}
      statusBar={<><span>{SCREENSHOTS.length} éléments</span><span>1 élément sélectionné</span></>}
    >
      <WindowHeading id="apercu-title">L’application, en un coup d’œil.</WindowHeading>
      <div className="explorer-layout">
        <ul className="explorer-files" aria-label="Captures disponibles" data-reveal>
          {SCREENSHOTS.map((item, index) => (
            <li key={item.file}>
              <button
                type="button"
                className={`explorer-file${index === selected ? ' is-selected' : ''}`}
                aria-pressed={index === selected}
                onClick={() => setSelected(index)}
              >
                <PixelIcon name="picture" />
                <span>
                  <strong>{item.file}</strong>
                  <small>{item.title}</small>
                </span>
              </button>
            </li>
          ))}
        </ul>
        <div className="explorer-preview" data-reveal aria-live="polite">
          <Screenshot key={shot.file} file={shot.file} alt={shot.title} />
          <h3>{shot.title}</h3>
          <p>{shot.text}</p>
        </div>
      </div>
    </WindowFrame>
  );
}

/* ---------- Confidentialité : Propriétés ---------- */

const PROPERTIES = [
  ['Compte', 'Aucun', 'Pas d’inscription ni d’adresse e-mail.'],
  ['Emplacement des données', 'Ce PC', 'Paquets, progression et statistiques restent sur votre poste.'],
  ['Synchronisation', 'Aucune', 'Votre progression n’est envoyée nulle part.'],
];

function PrivacyWindow() {
  return (
    <WindowFrame
      id="confidentialite"
      className="window-properties"
      title="Propriétés de Certif Buddy"
      icon={<PixelIcon name="shield" />}
      labelledBy="confidentialite-title"
    >
      <div className="properties-tabs" aria-hidden="true">
        <span>Général</span>
        <span className="is-active">Confidentialité</span>
        <span>Compatibilité</span>
      </div>
      <div className="properties-panel">
        <div className="properties-intro">
          <PixelIcon name="shield" className="properties-shield" />
          <div>
            <WindowHeading id="confidentialite-title">Vos révisions ne regardent que vous.</WindowHeading>
            <p className="window-lead">Certif Buddy fonctionne entièrement en local.</p>
          </div>
        </div>
        <dl className="properties-list">
          {PROPERTIES.map(([term, value, detail]) => (
            <div key={term} data-reveal>
              <dt>{term}</dt>
              <dd><strong>{value}</strong> <span>{detail}</span></dd>
            </div>
          ))}
        </dl>
        <div className="properties-check" data-reveal>
          <span className="fake-checkbox" aria-hidden="true"><Check /></span>
          <span>Masquer et mettre en pause l’assistant pendant les réunions Teams</span>
        </div>
      </div>
      <div className="properties-actions">
        <PropertiesOkButton />
      </div>
    </WindowFrame>
  );
}

function PropertiesOkButton() {
  const manager = useWindows();
  return (
    <button type="button" className="win-button win-button-primary" onClick={() => manager.close('confidentialite')}>
      OK
    </button>
  );
}

/* ---------- FAQ : Aide ---------- */

const FAQ = [
  [
    'Sur quel système fonctionne Certif Buddy ?',
    'Sur Windows 64 bits. L’installeur fournit le runtime .NET nécessaire : rien à installer avant.',
  ],
  [
    'Puis-je réviser mes propres contenus ?',
    'Oui. Créez et modifiez vos cartes directement dans l’application, ou importez des paquets de questions existants.',
  ],
  [
    'Le compagnon ne va-t-il pas me déranger ?',
    'Promis que non. Vous réglez la fréquence, vous pouvez me mettre en pause quand vous voulez, et je me cache pendant vos réunions Teams.',
  ],
  [
    'Quelles langues sont disponibles ?',
    'Français et anglais, avec un thème clair, sombre ou calé sur Windows.',
  ],
  [
    'Où sont stockées mes données ?',
    'Sur votre PC uniquement. Ni compte, ni synchronisation, ni envoi de votre progression.',
  ],
];

function HelpWindow() {
  return (
    <WindowFrame
      id="faq"
      className="window-help"
      title="Aide — Demandez à la chouette"
      icon={<PixelIcon name="help" />}
      labelledBy="faq-title"
    >
      <WindowHeading id="faq-title">Bon à savoir.</WindowHeading>
      <div className="chat">
        {FAQ.map(([question, answer]) => (
          <details className="chat-item" key={question} data-reveal>
            <summary><span className="chat-bubble chat-bubble-user">{question}</span></summary>
            <div className="chat-answer">
              <PixelCompanion presetId="preset-owl" />
              <p className="chat-bubble chat-bubble-owl">{answer}</p>
            </div>
          </details>
        ))}
      </div>
    </WindowFrame>
  );
}

/* ---------- Téléchargement : Assistant d’installation ---------- */

function InstallerWindow({ onDownload, downloading }) {
  return (
    <WindowFrame
      id="telecharger"
      className="window-installer"
      title="Installation de Certif Buddy"
      icon={<PixelIcon name="installer" />}
      labelledBy="telecharger-title"
    >
      <div className="installer-layout">
        <div className="installer-banner" aria-hidden="true">
          {['preset-fox', 'preset-owl', 'preset-axolotl'].map((id) => (
            <PixelCompanion key={id} presetId={id} />
          ))}
          <span className="installer-wordmark">certif<span>buddy</span></span>
        </div>
        <div className="installer-main">
          <p className="installer-step">Assistant d’installation</p>
          <WindowHeading id="telecharger-title">Votre compagnon vous attend.</WindowHeading>
          <p className="window-lead">Installez Certif Buddy, choisissez un paquet et laissez-le vous poser la première question.</p>
          <div className="installer-progress" aria-hidden="true">
            <div className="installer-progress-track"><span className="installer-progress-fill" /></div>
            <span>Prêt à installer</span>
          </div>
          <div className="installer-actions">
            <DownloadButton onDownload={onDownload} downloading={downloading}>Installer Certif Buddy</DownloadButton>
          </div>
        </div>
      </div>
    </WindowFrame>
  );
}

function App() {
  const scopeRef = useRef(null);
  const manager = useWindowManager(APP_IDS, ['accueil']);
  const [owlOpen, setOwlOpen] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const [downloadError, setDownloadError] = useState(false);
  const openOwl = useCallback(() => setOwlOpen(true), []);
  const download = useCallback(async () => {
    setDownloading(true);
    setDownloadError(false);
    try {
      const url = await getLatestInstaller();
      window.location.assign(url);
    } catch (error) {
      console.error('Unable to retrieve the latest Certif Buddy release:', error);
      setDownloadError(true);
    } finally {
      setDownloading(false);
    }
  }, []);
  useDesktopIntro(scopeRef);

  // Deep links such as /#compagnons open the matching window on load.
  useEffect(() => {
    const id = window.location.hash.slice(1);
    if (APP_IDS.includes(id) && id !== 'accueil') manager.open(id, null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return (
    <WindowManagerProvider value={manager}>
      <div className="site-shell" ref={scopeRef}>
        <a className="skip-link" href="#contenu">Aller au bureau</a>
        <Wallpaper />
        <main className="desktop-area" id="contenu" tabIndex={-1}>
          <DesktopIcons />
          <HomeWindow onAskOwl={openOwl} onDownload={download} downloading={downloading} />
          <MethodWindow />
          <CompanionsWindow />
          <TourWindow />
          <PrivacyWindow />
          <HelpWindow />
          <InstallerWindow onDownload={download} downloading={downloading} />
          <OwlWanderer open={owlOpen} onOpenChange={setOwlOpen} />
          <Toast onAnswer={openOwl} />
        </main>
        {downloadError && <p className="download-error" role="alert">Téléchargement indisponible. Veuillez réessayer.</p>}
        <Taskbar apps={APPS} onDownload={download} downloading={downloading} />
      </div>
    </WindowManagerProvider>
  );
}

createRoot(document.getElementById('root')).render(<App />);
