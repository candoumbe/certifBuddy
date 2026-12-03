const RELEASE_BASE_URL = 'https://certifbuddy.blob.core.windows.net/certifbuddy/releases/';
const METADATA_URL = 'https://certifbuddy.blob.core.windows.net/certifbuddy/latest.json';

export async function getLatestInstaller() {
  const response = await fetch(METADATA_URL, { cache: 'no-store' });
  if (!response.ok) throw new Error('Release metadata is unavailable.');

  const metadata = await response.json();
  if (!metadata || typeof metadata.version !== 'string' ||
      !/^\d+\.\d+\.\d+\.\d+$/.test(metadata.version) ||
      metadata.url !== `${RELEASE_BASE_URL}${metadata.version}/CertifBuddy-${metadata.version}-Setup.exe` ||
      typeof metadata.sha256 !== 'string' || !/^[a-f0-9]{64}$/i.test(metadata.sha256)) {
    throw new Error('Release metadata is invalid.');
  }
  return metadata.url;
}
