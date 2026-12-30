//! Startup only. The launcher owns the artwork. Never wait for its UI thread.
use super::*;
use std::time::{Duration, Instant};

const PROGRESS: u32 = WM_APP + 0x327;
static FINISHED: AtomicBool = AtomicBool::new(false);
static STARTED: AtomicBool = AtomicBool::new(false);
static DETACHED: AtomicBool = AtomicBool::new(false);

#[derive(Clone, Copy)]
struct Loader {
    handle: usize,
    pid: u32,
}

impl Loader {
    fn parse(value: &str) -> Option<Self> {
        let (pid, handle) = value.split_once(':')?;
        let loader = Self {
            pid: pid.parse().ok()?,
            handle: handle.parse().ok()?,
        };
        (loader.pid != 0 && loader.handle != 0).then_some(loader)
    }

    fn hwnd(self) -> HWND {
        HWND(self.handle as *mut _)
    }

    fn alive(self) -> bool {
        let mut pid = 0;
        // SAFETY: query only. A stale HWND fails or belongs to a different process.
        unsafe { GetWindowThreadProcessId(self.hwnd(), Some(&mut pid)) };
        pid == self.pid
    }

    fn send(self, made: usize, total: isize) -> bool {
        // SAFETY: private message with two integers, never pointers.
        self.alive()
            && unsafe {
                PostMessageW(Some(self.hwnd()), PROGRESS, WPARAM(made), LPARAM(total)).is_ok()
            }
    }
}

fn loader() -> Option<Loader> {
    static LOADER: OnceLock<Option<Loader>> = OnceLock::new();
    *LOADER.get_or_init(|| Loader::parse(&std::env::var("MADGE_SPLASH").ok()?))
}

pub(super) fn pending() -> bool {
    !FINISHED.load(Ordering::Acquire)
        && !DETACHED.load(Ordering::Acquire)
        && loader().is_some_and(Loader::alive)
}

pub(crate) fn update(finished: u64, waiting: u64, compiling: bool) {
    if let Some(ui) = loader().filter(|_| pending()) {
        STARTED.store(true, Ordering::Release);
        let total = finished.saturating_add(waiting).min(i32::MAX as u64) as isize;
        if !ui.send(finished as usize, if compiling { -total } else { total }) {
            DETACHED.store(true, Ordering::Release);
        }
    }
}

pub(crate) fn ready() {
    FINISHED.store(true, Ordering::Release);
    if let Some(ui) = loader().filter(|_| !DETACHED.load(Ordering::Acquire)) {
        ui.send(0, isize::MIN);
    }
}

// One short-lived observer per launch. If the launcher closes, the window
// must become usable even if no more pipeline notifications will arrive.
pub(super) fn defer(hwnd: HWND, borderless: bool) -> bool {
    let Some(ui) = loader() else { return false };
    static ATTACHED: AtomicBool = AtomicBool::new(false);
    if ATTACHED.swap(true, Ordering::AcqRel) {
        return false;
    }
    let raw = hwnd.0 as usize;
    // SAFETY: if a mod supplied the title's visible window, only hide it
    // when it is the hooked game window. Leave unrelated mod UI alone.
    unsafe {
        if pending()
            && IsWindowVisible(hwnd).as_bool()
            && !GetPropW(hwnd, w!("larp.wndproc")).0.is_null()
        {
            let _ = ShowWindowAsync(hwnd, SW_HIDE);
        }
    }
    let start = Instant::now();
    if std::thread::Builder::new()
        .name("madge-loader".into())
        .spawn(move || {
            while pending()
                && (STARTED.load(Ordering::Acquire) || start.elapsed() < Duration::from_secs(45))
            {
                std::thread::sleep(Duration::from_millis(100));
            }
            DETACHED.store(true, Ordering::Release);
            let game = HWND(raw as *mut _);
            let mut pid = 0;
            // SAFETY: only the original local swap chain window is eligible.
            // Schedule all changes on its owning thread.
            unsafe {
                GetWindowThreadProcessId(game, Some(&mut pid));
                if pid == std::process::id() && SHOWN_IN.load(Ordering::Acquire) == raw {
                    if borderless {
                        let _ = PostMessageW(
                            Some(game),
                            WM_APP_BORDERLESS,
                            WPARAM(usize::from(ASKED_BORDERLESS)),
                            LPARAM(0),
                        );
                    }
                    let _ = ShowWindowAsync(game, SW_SHOW);
                    tracing::info!("launcher: showing the game window after shader preparation");
                }
            }
            ui.send(0, isize::MIN);
        })
        .is_ok()
    {
        tracing::info!("launcher: deferring the game window for shader preparation");
        true
    } else {
        ready();
        // SAFETY: the observer failed to start. Show the newly created window immediately.
        unsafe {
            let _ = ShowWindowAsync(hwnd, SW_SHOW);
        }
        false
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn only_a_valid_pid_and_window_can_request_a_loader() {
        for s in ["", "0:5", "4:0", "44", "55:xx", "1:2:3", "-1:4"] {
            assert!(Loader::parse(s).is_none());
        }
        let target = Loader::parse("23:123456").unwrap();
        assert_eq!((target.pid, target.handle), (23, 123456));
    }
}
