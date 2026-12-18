//! `StartupRegistration`: starts Certif Buddy in the background when the user session opens.
//!
//! - Windows: the v1 entry, value `CertifBuddy` of `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`,
//!   set to `"<exe path>" --startup` (shared with v1, which writes the same value).
//! - macOS: a LaunchAgent, Linux: an XDG autostart entry, both written by `tauri-plugin-autostart`
//!   with the `--startup` argument.

use tauri::AppHandle;

/// Command-line argument used by the startup entry to start without the main window.
pub const BACKGROUND_ARGUMENT: &str = "--startup";

pub fn is_background_start<I, S>(arguments: I) -> bool
where
    I: IntoIterator<Item = S>,
    S: AsRef<str>,
{
    arguments
        .into_iter()
        .any(|argument| argument.as_ref().eq_ignore_ascii_case(BACKGROUND_ARGUMENT))
}

/// Command written in the startup entry.
pub fn startup_command(executable_path: &str) -> String {
    format!("\"{executable_path}\" {BACKGROUND_ARGUMENT}")
}

/// `StartupRegistration.Apply`: adds (rewrites) or removes the entry; the error is the system message.
#[cfg(windows)]
pub fn apply(_app: &AppHandle, enabled: bool) -> Result<(), String> {
    let executable = std::env::current_exe().map_err(|error| error.to_string())?;
    windows_impl::StartupRegistration::new(
        windows_impl::DEFAULT_RUN_KEY_PATH,
        windows_impl::DEFAULT_VALUE_NAME,
        &executable.to_string_lossy(),
    )
    .apply(enabled)
}

#[cfg(not(windows))]
pub fn apply(app: &AppHandle, enabled: bool) -> Result<(), String> {
    use tauri_plugin_autostart::ManagerExt;
    let launcher = app.autolaunch();
    if enabled {
        // Rewritten on each call so that the entry follows the executable location.
        launcher.enable().map_err(|error| error.to_string())
    } else if launcher.is_enabled().map_err(|error| error.to_string())? {
        launcher.disable().map_err(|error| error.to_string())
    } else {
        Ok(())
    }
}

#[cfg(windows)]
pub mod windows_impl {
    use windows::Win32::Foundation::{ERROR_FILE_NOT_FOUND, WIN32_ERROR};
    use windows::Win32::System::Registry::{
        HKEY, HKEY_CURRENT_USER, KEY_READ, KEY_SET_VALUE, KEY_WRITE, REG_OPTION_NON_VOLATILE, REG_SZ, REG_VALUE_TYPE,
        RegCloseKey, RegCreateKeyExW, RegDeleteValueW, RegOpenKeyExW, RegQueryValueExW, RegSetValueExW,
    };
    use windows::core::HSTRING;

    pub const DEFAULT_RUN_KEY_PATH: &str = r"Software\Microsoft\Windows\CurrentVersion\Run";
    pub const DEFAULT_VALUE_NAME: &str = "CertifBuddy";

    pub struct StartupRegistration {
        run_key_path: String,
        value_name: String,
        executable_path: String,
    }

    struct Key(HKEY);

    impl Drop for Key {
        fn drop(&mut self) {
            unsafe {
                let _ = RegCloseKey(self.0);
            }
        }
    }

    fn check(status: WIN32_ERROR) -> Result<(), String> {
        status.ok().map_err(|error| error.message())
    }

    impl StartupRegistration {
        pub fn new(run_key_path: &str, value_name: &str, executable_path: &str) -> Self {
            Self {
                run_key_path: run_key_path.to_owned(),
                value_name: value_name.to_owned(),
                executable_path: executable_path.to_owned(),
            }
        }

        pub fn command(&self) -> String {
            super::startup_command(&self.executable_path)
        }

        fn open(&self, access: windows::Win32::System::Registry::REG_SAM_FLAGS) -> Result<Option<Key>, String> {
            let mut key = HKEY::default();
            let status =
                unsafe { RegOpenKeyExW(HKEY_CURRENT_USER, &HSTRING::from(&self.run_key_path), None, access, &mut key) };
            if status == ERROR_FILE_NOT_FOUND {
                return Ok(None);
            }
            check(status)?;
            Ok(Some(Key(key)))
        }

        fn read(&self, key: &Key) -> Result<Option<String>, String> {
            let name = HSTRING::from(&self.value_name);
            let mut kind = REG_VALUE_TYPE::default();
            let mut size = 0u32;
            let status = unsafe { RegQueryValueExW(key.0, &name, None, Some(&mut kind), None, Some(&mut size)) };
            if status == ERROR_FILE_NOT_FOUND {
                return Ok(None);
            }
            check(status)?;
            if kind != REG_SZ {
                return Ok(None);
            }
            let mut buffer = vec![0u16; (size as usize).div_ceil(2) + 1];
            let mut size = (buffer.len() * 2) as u32;
            check(unsafe {
                RegQueryValueExW(
                    key.0,
                    &name,
                    None,
                    Some(&mut kind),
                    Some(buffer.as_mut_ptr().cast()),
                    Some(&mut size),
                )
            })?;
            let length = buffer.iter().position(|unit| *unit == 0).unwrap_or(buffer.len());
            Ok(Some(String::from_utf16_lossy(&buffer[..length])))
        }

        /// `ReadRegisteredCommand`: the registered command, or `None` when absent.
        pub fn read_registered_command(&self) -> Result<Option<String>, String> {
            match self.open(KEY_READ)? {
                Some(key) => self.read(&key),
                None => Ok(None),
            }
        }

        /// `Apply`: the entry is rewritten when it differs so that it follows the executable.
        pub fn apply(&self, enabled: bool) -> Result<(), String> {
            let name = HSTRING::from(&self.value_name);
            if enabled {
                let mut key = HKEY::default();
                check(unsafe {
                    RegCreateKeyExW(
                        HKEY_CURRENT_USER,
                        &HSTRING::from(&self.run_key_path),
                        None,
                        None,
                        REG_OPTION_NON_VOLATILE,
                        KEY_READ | KEY_WRITE,
                        None,
                        &mut key,
                        None,
                    )
                })?;
                let key = Key(key);
                let command = self.command();
                if self.read(&key)?.as_deref() == Some(command.as_str()) {
                    return Ok(());
                }
                let data: Vec<u8> = command
                    .encode_utf16()
                    .chain(std::iter::once(0))
                    .flat_map(u16::to_le_bytes)
                    .collect();
                return check(unsafe { RegSetValueExW(key.0, &name, None, REG_SZ, Some(&data)) });
            }
            let Some(key) = self.open(KEY_SET_VALUE)? else {
                return Ok(());
            };
            let status = unsafe { RegDeleteValueW(key.0, &name) };
            if status == ERROR_FILE_NOT_FOUND {
                return Ok(());
            }
            check(status)
        }
    }

    #[cfg(test)]
    mod tests {
        use super::*;
        use windows::Win32::System::Registry::RegDeleteTreeW;

        const EXECUTABLE_PATH: &str = r"C:\Apps\Certif Buddy\CertifBuddy.Desktop.exe";

        /// A unique key under `HKCU\Software\CertifBuddyTests`, deleted when dropped.
        struct TestKey(String);

        impl TestKey {
            fn new() -> Self {
                Self(format!(r"Software\CertifBuddyTests\{}", uuid::Uuid::new_v4().simple()))
            }

            fn run_key_path(&self) -> String {
                format!(r"{}\Run", self.0)
            }
        }

        impl Drop for TestKey {
            fn drop(&mut self) {
                unsafe {
                    let _ = RegDeleteTreeW(HKEY_CURRENT_USER, &HSTRING::from(&self.0));
                }
            }
        }

        #[test]
        fn apply_when_enabled_registers_quoted_executable_with_background_argument() {
            let test_key = TestKey::new();
            let registration = StartupRegistration::new(&test_key.run_key_path(), "CertifBuddy", EXECUTABLE_PATH);

            registration.apply(true).unwrap();

            assert_eq!(
                registration.read_registered_command().unwrap().as_deref(),
                Some("\"C:\\Apps\\Certif Buddy\\CertifBuddy.Desktop.exe\" --startup")
            );
        }

        #[test]
        fn apply_when_enabled_rewrites_an_entry_pointing_to_an_old_location() {
            let test_key = TestKey::new();
            StartupRegistration::new(&test_key.run_key_path(), "CertifBuddy", r"C:\Old\CertifBuddy.Desktop.exe")
                .apply(true)
                .unwrap();
            let registration = StartupRegistration::new(&test_key.run_key_path(), "CertifBuddy", EXECUTABLE_PATH);

            registration.apply(true).unwrap();

            assert_eq!(registration.read_registered_command().unwrap(), Some(registration.command()));
        }

        #[test]
        fn apply_when_disabled_removes_only_the_certif_buddy_entry() {
            let test_key = TestKey::new();
            let registration = StartupRegistration::new(&test_key.run_key_path(), "CertifBuddy", EXECUTABLE_PATH);
            registration.apply(true).unwrap();
            let other = StartupRegistration::new(&test_key.run_key_path(), "OtherApplication", "other.exe");
            other.apply(true).unwrap();

            registration.apply(false).unwrap();
            registration.apply(false).unwrap();

            assert_eq!(registration.read_registered_command().unwrap(), None);
            assert_eq!(other.read_registered_command().unwrap(), Some(other.command()));
        }

        #[test]
        fn apply_when_disabled_without_run_key_does_nothing() {
            let test_key = TestKey::new();
            let registration = StartupRegistration::new(&test_key.run_key_path(), "CertifBuddy", EXECUTABLE_PATH);

            registration.apply(false).unwrap();

            assert_eq!(registration.read_registered_command().unwrap(), None);
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn is_background_start_detects_the_startup_argument() {
        assert!(is_background_start(["--startup"]));
        assert!(is_background_start(["certifbuddy.exe", "--STARTUP"]));
        assert!(!is_background_start(Vec::<String>::new()));
        assert!(!is_background_start(["--other"]));
    }
}
