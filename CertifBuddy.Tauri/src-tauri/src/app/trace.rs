//! Development aid for freezes: each thread records the sections it is in, and a watchdog
//! prints them when the main thread stops answering. Compiled out of release builds.

use std::collections::BTreeMap;
use std::sync::Mutex;
use std::time::Duration;

use tauri::AppHandle;

static OPEN: Mutex<BTreeMap<String, Vec<&'static str>>> = Mutex::new(BTreeMap::new());

fn thread_label() -> String {
    let current = std::thread::current();
    format!("{} {:?}", current.name().unwrap_or("unnamed"), current.id())
}

pub struct Section;

impl Section {
    pub fn enter(label: &'static str) -> Self {
        if cfg!(debug_assertions) {
            OPEN.lock().unwrap_or_else(|poisoned| poisoned.into_inner()).entry(thread_label()).or_default().push(label);
        }
        Section
    }
}

impl Drop for Section {
    fn drop(&mut self) {
        if cfg!(debug_assertions) {
            let mut open = OPEN.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
            let key = thread_label();
            if let Some(stack) = open.get_mut(&key) {
                stack.pop();
                if stack.is_empty() {
                    open.remove(&key);
                }
            }
        }
    }
}

/// Prints the open sections of every thread whenever the main thread has not run a task for
/// 3 seconds.
pub fn start_watchdog(app: AppHandle) {
    if !cfg!(debug_assertions) {
        return;
    }
    std::thread::Builder::new()
        .name("freeze-watchdog".into())
        .spawn(move || loop {
            std::thread::sleep(Duration::from_secs(1));
            let (sender, receiver) = std::sync::mpsc::channel();
            if app.run_on_main_thread(move || {
                let _ = sender.send(());
            })
            .is_err()
            {
                return;
            }
            if receiver.recv_timeout(Duration::from_secs(3)).is_err() {
                let open = OPEN.lock().unwrap_or_else(|poisoned| poisoned.into_inner()).clone();
                eprintln!("[freeze] main thread blocked; open sections:");
                for (thread, stack) in open {
                    eprintln!("[freeze]   {thread}: {}", stack.join(" > "));
                }
                // Wait for the main thread before probing again.
                let _ = receiver.recv();
                eprintln!("[freeze] main thread answered again");
            }
        })
        .expect("the watchdog thread starts");
}
