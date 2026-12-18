//! `UpdateClient` + `App.CheckForUpdatesAsync`: reads the release manifest shared with v1,
//! offers a newer version, downloads its installer, verifies its SHA-256 and its Authenticode
//! signature (pinned signer thumbprint), then starts it.
//!
//! The installer is a Windows executable: on other platforms the check stops after telling the
//! user that updates must be installed manually.

use std::cmp::Ordering;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering as AtomicOrdering};
use std::time::Duration;

use tauri::AppHandle;
use tauri_plugin_dialog::MessageDialogKind;

use super::{blocking_message, current_language};
#[cfg(windows)]
use crate::core::text::format;
use crate::core::text::text;

pub const METADATA_URL: &str = "https://certifbuddy.blob.core.windows.net/certifbuddy/latest.json";
pub const RELEASE_BASE_URL: &str = "https://certifbuddy.blob.core.windows.net/certifbuddy/releases/";
const METADATA_TIMEOUT: Duration = Duration::from_secs(5);
const INSTALLER_DOWNLOAD_TIMEOUT: Duration = Duration::from_secs(15 * 60);

/// Thumbprint of the certificate that signs the installers, given at build time like the v1
/// `AuthenticodeSignerThumbprint` property. Without it every download is refused.
const SIGNER_THUMBPRINT: Option<&str> = option_env!("CERTIFBUDDY_AUTHENTICODE_SIGNER_THUMBPRINT");

/// An official build: a release build made by the pipeline, which gives the signer thumbprint.
/// Other builds (development, local test executables) never touch what they share with v1: the
/// startup entry, and the update manifest, which would offer to install v1 over them.
pub fn is_official_build() -> bool {
    !cfg!(debug_assertions) && SIGNER_THUMBPRINT.is_some_and(|value| !value.trim().is_empty())
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct UpdateMetadata {
    pub version: String,
    pub url: String,
    pub sha256: String,
}

#[derive(Debug, PartialEq, Eq)]
pub enum UpdateResult {
    Ready(PathBuf),
    Failed(&'static str),
    Current,
    Cancelled,
}

/// `System.Version`: 2 to 4 non-negative numeric components; missing ones compare lower.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Version([i64; 4]);

impl Version {
    pub fn parse(value: &str) -> Option<Self> {
        let parts: Vec<&str> = value.trim().split('.').collect();
        if !(2..=4).contains(&parts.len()) {
            return None;
        }
        let mut components = [-1i64; 4];
        for (index, part) in parts.iter().enumerate() {
            let part = part.trim();
            if part.is_empty() || !part.bytes().all(|byte| byte.is_ascii_digit()) {
                return None;
            }
            let number: i64 = part.parse().ok()?;
            if number > i64::from(i32::MAX) {
                return None;
            }
            components[index] = number;
        }
        Some(Self(components))
    }

    /// `Version.Build`: the third component, -1 when absent.
    pub fn build(&self) -> i64 {
        self.0[2]
    }
}

impl PartialOrd for Version {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for Version {
    fn cmp(&self, other: &Self) -> Ordering {
        self.0.cmp(&other.0)
    }
}

/// `GetApplicationVersion`: the informational version without its `+metadata` suffix.
pub fn application_version(version: &str) -> &str {
    version.split('+').next().unwrap_or(version)
}

/// `JsonSerializer.Deserialize<UpdateMetadata>` with case-insensitive property names.
pub fn parse_metadata(json: &[u8]) -> Result<Option<UpdateMetadata>, ()> {
    let value: serde_json::Value = serde_json::from_slice(json).map_err(|_| ())?;
    let object = match value {
        serde_json::Value::Null => return Ok(None),
        serde_json::Value::Object(object) => object,
        _ => return Err(()),
    };
    let mut metadata = UpdateMetadata { version: String::new(), url: String::new(), sha256: String::new() };
    for (key, value) in object {
        let target = match key.to_ascii_lowercase().as_str() {
            "version" => &mut metadata.version,
            "url" => &mut metadata.url,
            "sha256" => &mut metadata.sha256,
            _ => continue,
        };
        match value {
            serde_json::Value::String(text) => *target = text,
            serde_json::Value::Null => target.clear(),
            _ => return Err(()),
        }
    }
    Ok(Some(metadata))
}

/// `IsValidMetadata`.
pub fn is_valid_metadata(metadata: &UpdateMetadata) -> bool {
    let Some(version) = Version::parse(&metadata.version) else {
        return false;
    };
    version.build() >= 0
        && metadata.url
            == format!(
                "{RELEASE_BASE_URL}{0}/CertifBuddy-{0}-Setup.exe",
                metadata.version
            )
        && metadata.sha256.len() == 64
        && metadata.sha256.bytes().all(|byte| byte.is_ascii_hexdigit())
}

fn sha256_hex(path: &Path) -> std::io::Result<String> {
    use sha2::{Digest, Sha256};
    use std::io::Read;
    let mut file = std::fs::File::open(path)?;
    let mut hasher = Sha256::new();
    let mut buffer = vec![0u8; 64 * 1024];
    loop {
        let count = file.read(&mut buffer)?;
        if count == 0 {
            break;
        }
        hasher.update(&buffer[..count]);
    }
    Ok(hasher.finalize().iter().map(|byte| format!("{byte:02x}")).collect())
}

fn io_failure(error: &std::io::Error) -> &'static str {
    if error.kind() == std::io::ErrorKind::PermissionDenied {
        "UpdateFailureAccess"
    } else {
        "UpdateFailureSave"
    }
}

fn http_failure(error: &reqwest::Error) -> &'static str {
    if error.is_timeout() {
        "UpdateFailureTimeout"
    } else {
        "UpdateFailureNetwork"
    }
}

fn client() -> Result<reqwest::blocking::Client, &'static str> {
    let mut headers = reqwest::header::HeaderMap::new();
    headers.insert(reqwest::header::CACHE_CONTROL, reqwest::header::HeaderValue::from_static("no-cache"));
    reqwest::blocking::Client::builder()
        .default_headers(headers)
        .timeout(None)
        .build()
        .map_err(|_| "UpdateFailureNetwork")
}

/// `CheckAndOfferAsync`.
pub fn check_and_offer(
    current_version: &str,
    download_directory: &Path,
    confirm: impl FnOnce(&UpdateMetadata) -> bool,
    verify_signature: impl FnOnce(&Path) -> bool,
) -> UpdateResult {
    let client = match client() {
        Ok(client) => client,
        Err(failure) => return UpdateResult::Failed(failure),
    };
    let response = match client.get(METADATA_URL).timeout(METADATA_TIMEOUT).send() {
        Ok(response) => response,
        Err(error) => return UpdateResult::Failed(http_failure(&error)),
    };
    if !response.status().is_success() {
        return UpdateResult::Failed("UpdateFailureMetadataUnavailable");
    }
    let body = match response.bytes() {
        Ok(body) => body,
        Err(error) => return UpdateResult::Failed(http_failure(&error)),
    };
    let metadata = match parse_metadata(&body) {
        Ok(Some(metadata)) if is_valid_metadata(&metadata) => metadata,
        _ => return UpdateResult::Failed("UpdateFailureMetadataInvalid"),
    };
    let Some(current) = Version::parse(application_version(current_version)) else {
        return UpdateResult::Failed("UpdateFailureCurrentVersion");
    };
    let Some(available) = Version::parse(&metadata.version) else {
        return UpdateResult::Failed("UpdateFailureMetadataInvalid");
    };
    if available <= current {
        return UpdateResult::Current;
    }
    if !confirm(&metadata) {
        return UpdateResult::Cancelled;
    }
    if let Err(error) = std::fs::create_dir_all(download_directory) {
        return UpdateResult::Failed(io_failure(&error));
    }
    let installer_path = download_directory.join(format!("CertifBuddy-{}-Setup.exe", metadata.version));
    match download_verified_installer(&client, &metadata, &installer_path, verify_signature) {
        Ok(()) => UpdateResult::Ready(installer_path),
        Err(failure) => UpdateResult::Failed(failure),
    }
}

/// `DownloadVerifiedInstallerAsync`: the temporary file is always removed.
fn download_verified_installer(
    client: &reqwest::blocking::Client,
    metadata: &UpdateMetadata,
    installer_path: &Path,
    verify_signature: impl FnOnce(&Path) -> bool,
) -> Result<(), &'static str> {
    let mut temporary_path = installer_path.as_os_str().to_owned();
    temporary_path.push(".download");
    let temporary_path = PathBuf::from(temporary_path);
    let result = (|| {
        let mut response = client
            .get(&metadata.url)
            .timeout(INSTALLER_DOWNLOAD_TIMEOUT)
            .send()
            .map_err(|error| http_failure(&error))?;
        if !response.status().is_success() {
            return Err("UpdateFailureDownload");
        }
        {
            let mut destination = std::fs::File::create(&temporary_path).map_err(|error| io_failure(&error))?;
            response.copy_to(&mut destination).map_err(|error| http_failure(&error))?;
            destination.sync_all().map_err(|error| io_failure(&error))?;
        }
        let actual = sha256_hex(&temporary_path).map_err(|error| io_failure(&error))?;
        if !actual.eq_ignore_ascii_case(&metadata.sha256) {
            return Err("UpdateFailureHash");
        }
        if !verify_signature(&temporary_path) {
            return Err("UpdateFailureSignature");
        }
        if installer_path.exists() {
            std::fs::remove_file(installer_path).map_err(|error| io_failure(&error))?;
        }
        std::fs::rename(&temporary_path, installer_path).map_err(|error| io_failure(&error))
    })();
    if temporary_path.exists() {
        let _ = std::fs::remove_file(&temporary_path);
    }
    result
}

static CHECK_RUNNING: AtomicBool = AtomicBool::new(false);

fn show(app: &AppHandle, kind: MessageDialogKind, title_key: &str, message: String) -> bool {
    let language = current_language(app);
    blocking_message(app, kind, text(title_key, &language), message, false)
}

/// `CheckForUpdatesAsync`: a single check at a time; blocks until the user has answered.
pub fn run_check(app: &AppHandle, user_initiated: bool) {
    let language = current_language(app);
    if CHECK_RUNNING.swap(true, AtomicOrdering::SeqCst) {
        if user_initiated {
            show(app, MessageDialogKind::Info, "ApplicationTitle", text("UpdateCheckInProgress", &language));
        }
        return;
    }
    check_for_updates_core(app, user_initiated, &language);
    CHECK_RUNNING.store(false, AtomicOrdering::SeqCst);
}

#[cfg(not(windows))]
fn check_for_updates_core(app: &AppHandle, user_initiated: bool, language: &str) {
    if user_initiated {
        show(app, MessageDialogKind::Info, "ApplicationTitle", text("UpdateUnsupportedPlatform", language));
    }
}

#[cfg(windows)]
fn check_for_updates_core(app: &AppHandle, user_initiated: bool, language: &str) {
    let download_directory = match std::env::var_os("LOCALAPPDATA") {
        Some(base) => PathBuf::from(base).join("CertifBuddy").join("Updates"),
        None => {
            show(app, MessageDialogKind::Warning, "UpdateCheckFailedTitle", text("UpdateFailureSave", language));
            return;
        }
    };
    let version = app.package_info().version.to_string();
    let result = check_and_offer(
        &version,
        &download_directory,
        |metadata| {
            blocking_message(
                app,
                MessageDialogKind::Info,
                text("ApplicationTitle", language),
                format("UpdateAvailablePrompt", language, &[&metadata.version]),
                true,
            )
        },
        |path| signature::verify(path, SIGNER_THUMBPRINT),
    );
    match result {
        UpdateResult::Failed(key) => {
            show(app, MessageDialogKind::Warning, "UpdateCheckFailedTitle", text(key, language));
        }
        UpdateResult::Current if user_initiated => {
            show(app, MessageDialogKind::Info, "ApplicationTitle", text("UpdateAlreadyCurrent", language));
        }
        UpdateResult::Ready(path) => {
            if let Err(error) = launch_installer(&path) {
                show(
                    app,
                    MessageDialogKind::Warning,
                    "ApplicationTitle",
                    format("UpdateLaunchFailed", language, &[&error]),
                );
            }
        }
        _ => {}
    }
}

/// `Process.Start` with `UseShellExecute = true`, so that the installer can ask for elevation.
#[cfg(windows)]
fn launch_installer(path: &Path) -> Result<(), String> {
    use windows::Win32::UI::Shell::ShellExecuteW;
    use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;
    use windows::core::{HSTRING, w};
    let result = unsafe { ShellExecuteW(None, w!("open"), &HSTRING::from(path.as_os_str()), None, None, SW_SHOWNORMAL) };
    if result.0 as isize > 32 {
        Ok(())
    } else {
        Err(windows::core::Error::from_thread().message())
    }
}

/// Startup check (`_ = CheckForUpdatesAsync(userInitiated: false)`), official builds only.
pub fn start_startup_check(app: AppHandle) {
    if !is_official_build() {
        return;
    }
    std::thread::Builder::new()
        .name("update-check".into())
        .spawn(move || run_check(&app, false))
        .expect("the update check thread starts");
}

#[tauri::command]
pub async fn check_for_updates(app: AppHandle, user_initiated: bool) {
    let _ = tauri::async_runtime::spawn_blocking(move || run_check(&app, user_initiated)).await;
}

/// `VerifyAuthenticodeSignature`: a valid Authenticode signature whose signer certificate has
/// the pinned thumbprint. A pinned self-signed signer is accepted for its own chain only.
#[cfg(windows)]
pub mod signature {
    use std::ffi::c_void;
    use std::path::Path;

    use windows::Win32::Foundation::HWND;
    use windows::Win32::Security::Cryptography::{
        CERT_CONTEXT, CERT_FIND_SUBJECT_CERT, CERT_INFO, CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED,
        CERT_QUERY_FORMAT_FLAG_BINARY, CERT_QUERY_OBJECT_FILE, CERT_SHA1_HASH_PROP_ID, CMSG_SIGNER_INFO,
        CMSG_SIGNER_INFO_PARAM, CRYPT_VERIFY_CERT_SIGN_ISSUER_CERT, CRYPT_VERIFY_CERT_SIGN_SUBJECT_CERT,
        CertCloseStore, CertCompareCertificateName, CertFindCertificateInStore, CertFreeCertificateContext,
        CertGetCertificateContextProperty, CertGetEnhancedKeyUsage, CertVerifyTimeValidity, CryptMsgClose,
        CryptMsgGetParam, CryptQueryObject, CryptVerifyCertificateSignatureEx, HCERTSTORE, PKCS_7_ASN_ENCODING,
        X509_ASN_ENCODING,
    };
    use windows::Win32::Security::WinTrust::{
        WINTRUST_ACTION_GENERIC_VERIFY_V2, WINTRUST_DATA, WINTRUST_DATA_0, WINTRUST_FILE_INFO, WTD_CHOICE_FILE,
        WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT, WTD_REVOKE_WHOLECHAIN, WTD_STATEACTION_IGNORE, WTD_UI_NONE,
        WinVerifyTrust,
    };
    use windows::core::{HSTRING, PCWSTR};

    const CERT_E_UNTRUSTEDROOT: i32 = 0x800B0109_u32 as i32;
    const CODE_SIGNING_OID: &str = "1.3.6.1.5.5.7.3.3";

    pub fn verify(path: &Path, expected_thumbprint: Option<&str>) -> bool {
        let Some(expected) = expected_thumbprint.map(str::trim).filter(|value| !value.is_empty()) else {
            return false;
        };
        let wide = HSTRING::from(path.as_os_str());
        let trust_result = win_verify_trust(&wide);
        if trust_result != 0 && trust_result != CERT_E_UNTRUSTEDROOT {
            return false;
        }
        unsafe { verify_signer(&wide, expected, trust_result == 0) }
    }

    fn win_verify_trust(path: &HSTRING) -> i32 {
        let mut file_info = WINTRUST_FILE_INFO {
            cbStruct: size_of::<WINTRUST_FILE_INFO>() as u32,
            pcwszFilePath: PCWSTR(path.as_ptr()),
            ..Default::default()
        };
        let mut data = WINTRUST_DATA {
            cbStruct: size_of::<WINTRUST_DATA>() as u32,
            dwUIChoice: WTD_UI_NONE,
            fdwRevocationChecks: WTD_REVOKE_WHOLECHAIN,
            dwUnionChoice: WTD_CHOICE_FILE,
            Anonymous: WINTRUST_DATA_0 { pFile: &mut file_info },
            dwStateAction: WTD_STATEACTION_IGNORE,
            dwProvFlags: WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT,
            ..Default::default()
        };
        let mut action = WINTRUST_ACTION_GENERIC_VERIFY_V2;
        unsafe { WinVerifyTrust(HWND::default(), &mut action, (&mut data as *mut WINTRUST_DATA).cast()) }
    }

    /// Finds the signer certificate of the embedded signature, compares its SHA-1 thumbprint and,
    /// when Windows did not trust its root, checks that it is the self-signed pinned certificate:
    /// its own signature, its validity period and the code signing usage (`X509Chain` in v1).
    unsafe fn verify_signer(path: &HSTRING, expected: &str, trusted: bool) -> bool {
        let encoding = X509_ASN_ENCODING | PKCS_7_ASN_ENCODING;
        let mut store = HCERTSTORE::default();
        let mut message: *mut c_void = std::ptr::null_mut();
        let queried = unsafe {
            CryptQueryObject(
                CERT_QUERY_OBJECT_FILE,
                path.as_ptr().cast(),
                CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED,
                CERT_QUERY_FORMAT_FLAG_BINARY,
                0,
                None,
                None,
                None,
                Some(&mut store),
                Some(&mut message),
                None,
            )
        };
        if queried.is_err() {
            return false;
        }
        let result = unsafe { verify_signer_in(store, message, encoding.0, expected, trusted) };
        unsafe {
            let _ = CryptMsgClose(Some(message));
            let _ = CertCloseStore(Some(store), 0);
        }
        result
    }

    unsafe fn verify_signer_in(
        store: HCERTSTORE,
        message: *mut c_void,
        encoding: u32,
        expected: &str,
        trusted: bool,
    ) -> bool {
        let mut size = 0u32;
        if unsafe { CryptMsgGetParam(message, CMSG_SIGNER_INFO_PARAM, 0, None, &mut size) }.is_err() {
            return false;
        }
        let mut buffer = vec![0u64; (size as usize).div_ceil(8)];
        if unsafe { CryptMsgGetParam(message, CMSG_SIGNER_INFO_PARAM, 0, Some(buffer.as_mut_ptr().cast()), &mut size) }
            .is_err()
        {
            return false;
        }
        let signer = unsafe { &*(buffer.as_ptr() as *const CMSG_SIGNER_INFO) };
        let search = CERT_INFO { Issuer: signer.Issuer, SerialNumber: signer.SerialNumber, ..Default::default() };
        let certificate = unsafe {
            CertFindCertificateInStore(
                store,
                windows::Win32::Security::Cryptography::CERT_QUERY_ENCODING_TYPE(encoding),
                0,
                CERT_FIND_SUBJECT_CERT,
                Some((&search as *const CERT_INFO).cast()),
                None,
            )
        };
        if certificate.is_null() {
            return false;
        }
        let result = unsafe { check_certificate(certificate, encoding, expected, trusted) };
        unsafe {
            let _ = CertFreeCertificateContext(Some(certificate));
        }
        result
    }

    unsafe fn check_certificate(certificate: *const CERT_CONTEXT, encoding: u32, expected: &str, trusted: bool) -> bool {
        let mut hash = [0u8; 20];
        let mut size = hash.len() as u32;
        if unsafe {
            CertGetCertificateContextProperty(certificate, CERT_SHA1_HASH_PROP_ID, Some(hash.as_mut_ptr().cast()), &mut size)
        }
        .is_err()
        {
            return false;
        }
        let thumbprint: String = hash[..size as usize].iter().map(|byte| format!("{byte:02X}")).collect();
        if !thumbprint.eq_ignore_ascii_case(expected) {
            return false;
        }
        if trusted {
            return true;
        }
        let info = unsafe { &*(*certificate).pCertInfo };
        let encoding_type = windows::Win32::Security::Cryptography::CERT_QUERY_ENCODING_TYPE(encoding);
        let self_issued = unsafe { CertCompareCertificateName(encoding_type, &info.Subject, &info.Issuer) }.as_bool();
        let self_signed = unsafe {
            CryptVerifyCertificateSignatureEx(
                None,
                encoding_type,
                CRYPT_VERIFY_CERT_SIGN_SUBJECT_CERT,
                certificate as *const c_void,
                CRYPT_VERIFY_CERT_SIGN_ISSUER_CERT,
                Some(certificate as *const c_void),
                windows::Win32::Security::Cryptography::CRYPT_VERIFY_CERT_FLAGS(0),
                None,
            )
        }
        .is_ok();
        let in_validity_period = unsafe { CertVerifyTimeValidity(None, info) } == 0;
        self_issued && self_signed && in_validity_period && unsafe { allows_code_signing(certificate) }
    }

    /// No enhanced key usage extension means every usage is allowed.
    unsafe fn allows_code_signing(certificate: *const CERT_CONTEXT) -> bool {
        use windows::Win32::Security::Cryptography::CTL_USAGE;
        let mut size = 0u32;
        if unsafe { CertGetEnhancedKeyUsage(certificate, 0, None, &mut size) }.is_err() {
            return false;
        }
        let mut buffer = vec![0u64; (size as usize).div_ceil(8)];
        if unsafe { CertGetEnhancedKeyUsage(certificate, 0, Some(buffer.as_mut_ptr().cast()), &mut size) }.is_err() {
            return false;
        }
        let usage = unsafe { &*(buffer.as_ptr() as *const CTL_USAGE) };
        if usage.cUsageIdentifier == 0 {
            // GetLastError is CRYPT_E_NOT_FOUND when the extension is absent (all usages).
            return windows::core::Error::from_thread().code().0 == 0x80092004_u32 as i32;
        }
        (0..usage.cUsageIdentifier as usize).any(|index| {
            let identifier = unsafe { *usage.rgpszUsageIdentifier.add(index) };
            unsafe { identifier.to_string() }.is_ok_and(|oid| oid == CODE_SIGNING_OID)
        })
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn metadata(version: &str) -> UpdateMetadata {
        UpdateMetadata {
            version: version.to_owned(),
            url: format!("{RELEASE_BASE_URL}{version}/CertifBuddy-{version}-Setup.exe"),
            sha256: "50f4e591b9d651ace2097d1787b46bbbd4dbcc49184ce5eaf354a988cc4b299c".to_owned(),
        }
    }

    #[test]
    fn versions_compare_like_system_version() {
        let parse = |value| Version::parse(value).unwrap();
        assert!(parse("1.3.0.4") > parse("1.3.0"));
        assert!(parse("1.3.0") > parse("1.3"));
        assert!(parse("1.10.0") > parse("1.9.9"));
        assert_eq!(parse("1.0.0"), parse("1.0.0"));
        assert!(Version::parse("1").is_none());
        assert!(Version::parse("1.2.3.4.5").is_none());
        assert!(Version::parse("1.2.x").is_none());
        assert!(Version::parse("1.-2.3").is_none());
        assert!(Version::parse("1.0.0-beta").is_none());
        assert_eq!(application_version("1.2.3+abc"), "1.2.3");
    }

    #[test]
    fn metadata_is_read_case_insensitively() {
        let json = br#"{"Version":"1.3.0.4","URL":"https://x","sha256":"ab","extra":1}"#;
        let parsed = parse_metadata(json).unwrap().unwrap();
        assert_eq!(parsed.version, "1.3.0.4");
        assert_eq!(parsed.url, "https://x");
        assert_eq!(parsed.sha256, "ab");
        assert_eq!(parse_metadata(b"null"), Ok(None));
        assert!(parse_metadata(b"[1]").is_err());
        assert!(parse_metadata(br#"{"version":1}"#).is_err());
        assert!(parse_metadata(b"not json").is_err());
    }

    #[test]
    fn metadata_validation_matches_v1() {
        assert!(is_valid_metadata(&metadata("1.3.0.4")));
        assert!(is_valid_metadata(&metadata("1.3.0")));
        // Two-component versions have no build number.
        assert!(!is_valid_metadata(&metadata("1.3")));
        let mut wrong_url = metadata("1.3.0");
        wrong_url.url = "https://example.com/CertifBuddy-1.3.0-Setup.exe".to_owned();
        assert!(!is_valid_metadata(&wrong_url));
        let mut short_hash = metadata("1.3.0");
        short_hash.sha256 = "abc".to_owned();
        assert!(!is_valid_metadata(&short_hash));
        let mut bad_hash = metadata("1.3.0");
        bad_hash.sha256 = "z".repeat(64);
        assert!(!is_valid_metadata(&bad_hash));
    }

    /// Run with `CERTIFBUDDY_TEST_SIGNED_FILE` and `CERTIFBUDDY_TEST_SIGNER_THUMBPRINT` set to a
    /// signed installer and its signer thumbprint: `cargo test -- --ignored signed_installer`.
    #[cfg(windows)]
    #[test]
    #[ignore]
    fn signed_installer_is_accepted_only_with_its_thumbprint() {
        let path = PathBuf::from(std::env::var("CERTIFBUDDY_TEST_SIGNED_FILE").unwrap());
        let thumbprint = std::env::var("CERTIFBUDDY_TEST_SIGNER_THUMBPRINT").unwrap();
        assert!(signature::verify(&path, Some(&thumbprint)));
        assert!(signature::verify(&path, Some(&thumbprint.to_lowercase())));
        assert!(!signature::verify(&path, Some(&"0".repeat(40))));
    }

    #[cfg(windows)]
    #[test]
    fn unsigned_file_is_refused() {
        let path = std::env::temp_dir().join(format!("certifbuddy-unsigned-{}.exe", uuid::Uuid::new_v4()));
        std::fs::write(&path, b"MZ not really an executable").unwrap();
        assert!(!signature::verify(&path, Some("00")));
        assert!(!signature::verify(&path, None));
        let _ = std::fs::remove_file(path);
    }
}
