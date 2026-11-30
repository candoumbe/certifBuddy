const manifests = import.meta.glob('../../assets/avatars/*/manifest.json', { eager: true, import: 'default' });
const frameUrls = import.meta.glob('../../assets/avatars/*/*/*.png', { eager: true, query: '?url', import: 'default' });

// Same display names as the desktop app (CertifBuddy.Core/UiText.cs).
const displayNames = {
  'preset-owl': 'Chouette',
  'preset-fox': 'Renard',
  'preset-axolotl': 'Axolotl',
  'preset-sun': 'Esquie',
  'preset-cat': 'Chat',
  'preset-dog': 'Chien',
  'preset-panda': 'Panda',
  'preset-gibbon': 'Gibbon',
};

const order = Object.keys(displayNames);

function buildPreset(manifest) {
  const animations = {};
  for (const animation of manifest.animations) {
    animations[animation.id] = {
      loop: animation.loop,
      frames: animation.frames.map((frame) => ({
        src: frameUrls[`../../assets/avatars/${manifest.presetId}/${frame.path}`],
        durationMs: frame.durationMs,
      })),
    };
  }

  return {
    id: manifest.presetId,
    name: displayNames[manifest.presetId] ?? manifest.presetId,
    animations,
  };
}

export const avatarPresets = Object.values(manifests)
  .map(buildPreset)
  .sort((a, b) => order.indexOf(a.id) - order.indexOf(b.id));

export function getPreset(id) {
  return avatarPresets.find((preset) => preset.id === id) ?? avatarPresets[0];
}
