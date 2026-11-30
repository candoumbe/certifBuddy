import { useState } from 'react';

const SCREENSHOT_DIR = './screenshots/';

/**
 * Shows public/screenshots/<file> when it exists; otherwise an empty, labelled frame
 * that tells the maintainer which file to drop in.
 */
export function Screenshot({ file, alt, ratio = '16 / 10' }) {
  const [missing, setMissing] = useState(false);

  return (
    <figure className={`screenshot-frame${missing ? ' is-empty' : ''}`} style={{ aspectRatio: ratio }}>
      <div className="screenshot-chrome" aria-hidden="true">
        <span /><span /><span />
      </div>
      {missing ? (
        <div className="screenshot-placeholder" role="img" aria-label={`Capture à venir : ${alt}`}>
          <span className="placeholder-file">screenshots/{file}</span>
        </div>
      ) : (
        <img src={`${SCREENSHOT_DIR}${file}`} alt={alt} loading="lazy" onError={() => setMissing(true)} />
      )}
    </figure>
  );
}
