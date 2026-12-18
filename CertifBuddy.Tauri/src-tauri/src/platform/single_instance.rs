//! `SingleInstanceCoordinator`: one Certif Buddy per user session.
//!
//! On Windows the v2 application shares the v1 database, so it uses exactly the v1 objects:
//! the named mutex `Local\CertifBuddy-{userSid}-{sessionId}` decides the primary instance and the
//! named pipe `CertifBuddy-{userSid}-{sessionId}` receives the line `ACTIVATE` from a second
//! instance. A v1 instance therefore activates a running v2 instance and vice versa.
//!
//! On macOS and Linux, `tauri-plugin-single-instance` (registered in `lib.rs`) provides the same
//! behavior: the second process forwards its launch to the first one, which shows its main window.

use tauri::AppHandle;

pub const ACTIVATION_COMMAND: &str = "ACTIVATE";

/// Names of the v1 mutex and pipe (without the `\\.\pipe\` prefix).
pub fn object_names(user_sid: &str, session_id: u32) -> (String, String) {
    (
        format!(r"Local\CertifBuddy-{user_sid}-{session_id}"),
        format!("CertifBuddy-{user_sid}-{session_id}"),
    )
}

/// `StreamReader.ReadLine` on the received bytes, compared ordinally with `ACTIVATE`.
pub fn is_activation_request(data: &[u8]) -> bool {
    let data = data.strip_prefix(&[0xEF, 0xBB, 0xBF]).unwrap_or(data);
    if data.is_empty() {
        return false;
    }
    let end = data
        .iter()
        .position(|byte| *byte == b'\r' || *byte == b'\n')
        .unwrap_or(data.len());
    &data[..end] == ACTIVATION_COMMAND.as_bytes()
}

pub enum Acquisition {
    Primary(Instance),
    Secondary(Secondary),
}

#[cfg(windows)]
pub use windows_impl::{Instance, Secondary, acquire, acquire_named, current_user_sid, startup_message_box};

#[cfg(not(windows))]
pub struct Instance;

#[cfg(not(windows))]
pub struct Secondary;

#[cfg(not(windows))]
impl Secondary {
    pub fn notify_existing_instance(&self) -> bool {
        true
    }
}

/// Other platforms rely on `tauri-plugin-single-instance`, which exits the second process itself.
#[cfg(not(windows))]
pub fn acquire() -> Result<Acquisition, String> {
    Ok(Acquisition::Primary(Instance))
}

/// `StartActivationListener` + `ObserveActivationListenerAsync`: activation requests show the
/// main window; a listener failure is reported then ends the application.
#[cfg(windows)]
pub fn start_activation_listener(app: AppHandle, instance: Instance) {
    std::thread::Builder::new()
        .name("activation-listener".into())
        .spawn(move || {
            let activated = app.clone();
            let Err(error) = instance.listen(move || crate::app::runtime::show_main_window(&activated));
            let language = super::current_language(&app);
            let message = format!(
                "{}\n{}",
                crate::core::text::text("ActivationServiceFailure", &language),
                crate::core::text::format("StorageDiagnostic", &language, &[&error])
            );
            super::blocking_message(
                &app,
                tauri_plugin_dialog::MessageDialogKind::Error,
                crate::core::text::text("ApplicationTitle", &language),
                message,
                false,
            );
            crate::app::runtime::exit_application(&app);
        })
        .expect("the activation listener thread starts");
}

#[cfg(not(windows))]
pub fn start_activation_listener(_app: AppHandle, _instance: Instance) {}

#[cfg(windows)]
mod windows_impl {
    use std::fs::{File, OpenOptions};
    use std::io::{Read, Write};
    use std::os::windows::io::FromRawHandle;
    use std::time::{Duration, Instant};

    use windows::Win32::Foundation::{
        CloseHandle, ERROR_ALREADY_EXISTS, ERROR_FILE_NOT_FOUND, ERROR_NO_DATA, ERROR_PIPE_BUSY,
        ERROR_PIPE_CONNECTED, GetLastError, HANDLE, HLOCAL, INVALID_HANDLE_VALUE, LocalFree,
    };
    use windows::Win32::Security::Authorization::{
        ConvertSidToStringSidW, ConvertStringSecurityDescriptorToSecurityDescriptorW, SDDL_REVISION_1,
    };
    use windows::Win32::Security::{
        GetTokenInformation, PSECURITY_DESCRIPTOR, SECURITY_ATTRIBUTES, TOKEN_QUERY, TOKEN_USER, TokenUser,
    };
    use windows::Win32::Storage::FileSystem::{FILE_FLAG_FIRST_PIPE_INSTANCE, PIPE_ACCESS_INBOUND};
    use windows::Win32::System::Pipes::{
        ConnectNamedPipe, CreateNamedPipeW, PIPE_READMODE_BYTE, PIPE_REJECT_REMOTE_CLIENTS, PIPE_TYPE_BYTE,
        PIPE_WAIT,
    };
    use windows::Win32::System::RemoteDesktop::ProcessIdToSessionId;
    use windows::Win32::System::Threading::{CreateMutexW, GetCurrentProcess, GetCurrentProcessId, OpenProcessToken};
    use windows::Win32::UI::WindowsAndMessaging::{MB_ICONERROR, MB_ICONWARNING, MB_OK, MessageBoxW};
    use windows::core::{HSTRING, PWSTR};

    use super::{ACTIVATION_COMMAND, Acquisition, is_activation_request, object_names};

    const CONNECTION_ATTEMPTS: u32 = 20;
    const CONNECTION_TIMEOUT: Duration = Duration::from_millis(500);
    const RETRY_DELAY: Duration = Duration::from_millis(100);

    /// The primary instance: owns the mutex for the whole process lifetime.
    pub struct Instance {
        _mutex: OwnedHandle,
        pipe_name: String,
        user_sid: String,
    }

    pub struct Secondary {
        _mutex: OwnedHandle,
        pipe_name: String,
    }

    struct OwnedHandle(HANDLE);

    // The handle is only closed when dropped; it is never used concurrently.
    unsafe impl Send for OwnedHandle {}

    impl Drop for OwnedHandle {
        fn drop(&mut self) {
            unsafe {
                let _ = CloseHandle(self.0);
            }
        }
    }

    fn pipe_path(pipe_name: &str) -> String {
        format!(r"\\.\pipe\{pipe_name}")
    }

    pub fn current_user_sid() -> Result<String, String> {
        unsafe {
            let mut token = HANDLE::default();
            OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token).map_err(|error| error.message())?;
            let token = OwnedHandle(token);
            let mut size = 0u32;
            let _ = GetTokenInformation(token.0, TokenUser, None, 0, &mut size);
            // `u64` elements keep the `TOKEN_USER` structure pointer-aligned.
            let mut buffer = vec![0u64; (size as usize).div_ceil(8).max(1)];
            GetTokenInformation(token.0, TokenUser, Some(buffer.as_mut_ptr().cast()), size, &mut size)
                .map_err(|error| error.message())?;
            let user = &*(buffer.as_ptr() as *const TOKEN_USER);
            let mut text = PWSTR::null();
            ConvertSidToStringSidW(user.User.Sid, &mut text).map_err(|error| error.message())?;
            let sid = text.to_string().map_err(|error| error.to_string());
            let _ = LocalFree(Some(HLOCAL(text.0.cast())));
            sid
        }
    }

    fn current_session_id() -> Result<u32, String> {
        let mut session_id = 0u32;
        unsafe { ProcessIdToSessionId(GetCurrentProcessId(), &mut session_id) }.map_err(|error| error.message())?;
        Ok(session_id)
    }

    /// Creates or opens the v1 mutex for the current user session.
    pub fn acquire() -> Result<Acquisition, String> {
        let (mutex_name, pipe_name) = object_names(&current_user_sid()?, current_session_id()?);
        acquire_named(&mutex_name, &pipe_name)
    }

    pub fn acquire_named(mutex_name: &str, pipe_name: &str) -> Result<Acquisition, String> {
        let name = HSTRING::from(mutex_name);
        let handle = unsafe { CreateMutexW(None, true, &name) }.map_err(|error| error.message())?;
        let created_new = unsafe { GetLastError() } != ERROR_ALREADY_EXISTS;
        let mutex = OwnedHandle(handle);
        Ok(if created_new {
            Acquisition::Primary(Instance {
                _mutex: mutex,
                pipe_name: pipe_name.to_owned(),
                user_sid: current_user_sid()?,
            })
        } else {
            Acquisition::Secondary(Secondary {
                _mutex: mutex,
                pipe_name: pipe_name.to_owned(),
            })
        })
    }

    impl Secondary {
        /// `NotifyExistingInstanceAsync`: 20 attempts of 500 ms, 100 ms apart.
        pub fn notify_existing_instance(&self) -> bool {
            let path = pipe_path(&self.pipe_name);
            for attempt in 0..CONNECTION_ATTEMPTS {
                if let Ok(mut client) = connect(&path, CONNECTION_TIMEOUT) {
                    if client
                        .write_all(format!("{ACTIVATION_COMMAND}\r\n").as_bytes())
                        .and_then(|()| client.flush())
                        .is_ok()
                    {
                        return true;
                    }
                }
                if attempt + 1 < CONNECTION_ATTEMPTS {
                    std::thread::sleep(RETRY_DELAY);
                }
            }
            false
        }
    }

    fn connect(path: &str, timeout: Duration) -> std::io::Result<File> {
        let deadline = Instant::now() + timeout;
        loop {
            match OpenOptions::new().write(true).open(path) {
                Ok(file) => return Ok(file),
                Err(error)
                    if error.raw_os_error() == Some(ERROR_PIPE_BUSY.0 as i32)
                        || error.raw_os_error() == Some(ERROR_FILE_NOT_FOUND.0 as i32) =>
                {
                    if Instant::now() >= deadline {
                        return Err(std::io::Error::from(std::io::ErrorKind::TimedOut));
                    }
                    std::thread::sleep(Duration::from_millis(10));
                }
                Err(error) => return Err(error),
            }
        }
    }

    impl Instance {
        /// `ListenForActivationAsync`: serves one connection at a time and calls `on_activated`
        /// for each `ACTIVATE` line. Only returns when the pipe cannot be served any more.
        pub fn listen(&self, mut on_activated: impl FnMut()) -> Result<std::convert::Infallible, String> {
            let path = HSTRING::from(pipe_path(&self.pipe_name));
            // `PipeOptions.CurrentUserOnly`: only the current user may connect.
            let sddl = HSTRING::from(format!("D:P(A;;GA;;;{})", self.user_sid));
            loop {
                let server = unsafe {
                    let mut descriptor = PSECURITY_DESCRIPTOR::default();
                    ConvertStringSecurityDescriptorToSecurityDescriptorW(
                        &sddl,
                        SDDL_REVISION_1,
                        &mut descriptor,
                        None,
                    )
                    .map_err(|error| error.message())?;
                    let attributes = SECURITY_ATTRIBUTES {
                        nLength: size_of::<SECURITY_ATTRIBUTES>() as u32,
                        lpSecurityDescriptor: descriptor.0,
                        bInheritHandle: false.into(),
                    };
                    let handle = CreateNamedPipeW(
                        &path,
                        PIPE_ACCESS_INBOUND | FILE_FLAG_FIRST_PIPE_INSTANCE,
                        PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS,
                        1,
                        0,
                        4096,
                        0,
                        Some(&attributes),
                    );
                    let error = GetLastError();
                    let _ = LocalFree(Some(HLOCAL(descriptor.0)));
                    if handle == INVALID_HANDLE_VALUE || handle.is_invalid() {
                        return Err(windows::core::Error::from(error.to_hresult()).message());
                    }
                    File::from_raw_handle(handle.0)
                };
                let connected = unsafe {
                    ConnectNamedPipe(HANDLE(std::os::windows::io::AsRawHandle::as_raw_handle(&server)), None)
                };
                if let Err(error) = connected {
                    let code = error.code();
                    if code != ERROR_PIPE_CONNECTED.to_hresult() && code != ERROR_NO_DATA.to_hresult() {
                        return Err(error.message());
                    }
                }
                if is_activation_request(&read_line(server)) {
                    on_activated();
                }
            }
        }
    }

    fn read_line(mut server: File) -> Vec<u8> {
        let mut data = Vec::new();
        let mut chunk = [0u8; 256];
        while let Ok(count) = server.read(&mut chunk) {
            if count == 0 {
                break;
            }
            data.extend_from_slice(&chunk[..count]);
            if data.len() > 4096 || chunk[..count].iter().any(|byte| *byte == b'\n' || *byte == b'\r') {
                break;
            }
        }
        data
    }

    /// `MessageBox.Show` before the Tauri runtime exists (second instance, startup failure).
    pub fn startup_message_box(title: &str, message: &str, error: bool) {
        let icon = if error { MB_ICONERROR } else { MB_ICONWARNING };
        unsafe {
            MessageBoxW(None, &HSTRING::from(message), &HSTRING::from(title), MB_OK | icon);
        }
    }

    #[cfg(test)]
    mod tests {
        use super::*;
        use std::sync::mpsc;

        #[test]
        fn second_instance_notifies_and_activates_primary_instance() {
            let suffix = uuid::Uuid::new_v4().simple().to_string();
            let mutex_name = format!(r"Local\CertifBuddyTests-{suffix}");
            let pipe_name = format!("CertifBuddyTests-{suffix}");
            let Acquisition::Primary(primary) = acquire_named(&mutex_name, &pipe_name).unwrap() else {
                panic!("the first instance must be primary");
            };
            let (sender, receiver) = mpsc::channel();
            std::thread::spawn(move || {
                let _ = primary.listen(move || {
                    let _ = sender.send(());
                });
            });

            let Acquisition::Secondary(secondary) = acquire_named(&mutex_name, &pipe_name).unwrap() else {
                panic!("the second instance must not be primary");
            };
            assert!(secondary.notify_existing_instance());
            assert!(receiver.recv_timeout(Duration::from_secs(5)).is_ok());
        }

        #[test]
        fn current_user_sid_is_a_string_sid() {
            assert!(current_user_sid().unwrap().starts_with("S-1-"));
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn object_names_match_v1() {
        assert_eq!(
            object_names("S-1-5-21-1-2-3-1001", 2),
            (
                r"Local\CertifBuddy-S-1-5-21-1-2-3-1001-2".to_owned(),
                "CertifBuddy-S-1-5-21-1-2-3-1001-2".to_owned()
            )
        );
    }

    #[test]
    fn activation_request_reads_the_first_line_ordinally() {
        assert!(is_activation_request(b"ACTIVATE\r\n"));
        assert!(is_activation_request(b"ACTIVATE\n"));
        assert!(is_activation_request(b"ACTIVATE"));
        assert!(is_activation_request(b"\xEF\xBB\xBFACTIVATE\r\n"));
        assert!(!is_activation_request(b"activate\r\n"));
        assert!(!is_activation_request(b"ACTIVATE NOW\r\n"));
        assert!(!is_activation_request(b""));
        assert!(!is_activation_request(b"\r\nACTIVATE"));
    }
}
