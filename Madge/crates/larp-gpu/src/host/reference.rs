//! Opt-in local reference run. Count title presents, never interpolated frames.
//! This is a timing tool. It cannot certify image quality or a player's route.
use crate::{console, dlss};

const WARM_US: u64 = 30_000_000;
const MEASURE_US: u64 = 60_000_000;
const MAX_FRAMES: usize = 32_768;

#[derive(Default)]
pub(super) struct Capture {
    backend: Option<u32>,
    warmed: u64,
    elapsed: u64,
    light: u64,
    peak: u64,
    intervals: Vec<u32>,
}

#[derive(Debug, PartialEq)]
struct ResultLine {
    backend: u32,
    frames: usize,
    elapsed: u64,
    slow_us: u64,
    slow_n: usize,
    p95: u32,
    longest: u32,
    peak: u64,
}

fn eligible(sizes: Option<[u32; 4]>, backend: u32, series_x: bool, generated: bool, rt: bool) -> bool {
    sizes == Some([2560, 1440, 3840, 2160])
        && matches!(backend, dlss::DLSS | dlss::FSR)
        && series_x && !generated && rt
}

impl Capture {
    pub(super) fn requested() -> Option<Box<Self>> {
        (std::env::var_os("MADGE_REFERENCE").as_deref() == Some(std::ffi::OsStr::new("1")))
            .then(|| Box::new(Self { intervals: Vec::with_capacity(8192), ..Self::default() }))
    }

    pub(super) fn progress(&self) -> String {
        if self.warmed < WARM_US {
            format!("4K warm-up {}/30 s", self.warmed / 1_000_000)
        } else {
            format!("4K capture {}/60 s", self.elapsed / 1_000_000)
        }
    }

    pub(super) fn frame(&mut self, us: u32, draws: u64) -> bool {
        let backend = dlss::upscaler();
        let valid = eligible(
            dlss::dispatch_sizes(), backend, console::current() == console::Console::SeriesX,
            crate::dlssfg::generated_each() > 0 || crate::xefg::status().is_some(),
            crate::rt::lighting() == crate::rt::Lighting::Healthy,
        );
        let used = super::card_memory_seen().map_or(0, |[_, used]| used);
        if let Some(r) = self.step(us, draws, valid.then_some(backend), used) {
            // Fixed integer fields only. No raw log, player ID or path is needed
            // by the launcher. Complete once, even if a faster scene follows.
            tracing::info!(
                "MADGE_REFERENCE_V1 {} {} {} {} {} {} {} {}",
                r.backend, r.frames, r.elapsed, r.slow_us, r.slow_n, r.p95, r.longest, r.peak >> 20,
            );
            return true;
        }
        false
    }

    fn reset(&mut self) {
        self.intervals.clear();
        self.elapsed = 0;
        self.warmed = 0;
        self.light = 0;
        self.peak = 0;
        self.backend = None;
    }

    fn step(&mut self, us: u32, draws: u64, active: Option<u32>, used: u64) -> Option<ResultLine> {
        if active.is_none() || self.backend != active || self.intervals.len() >= MAX_FRAMES {
            self.reset();
            self.backend = active;
            return None;
        }
        let dt = u64::from(us);
        // Ignore screens with very few draws. A single light frame or a slow
        // frame within gameplay is still part of the measured interval.
        if draws >= 500 {
            self.light = 0;
        } else {
            self.light += dt;
            if self.light >= 2_000_000 {
                self.reset();
                return None;
            }
        }
        if self.warmed < WARM_US {
            if draws >= 500 {
                self.warmed += dt.min(250_000);
            }
            return None;
        }
        self.elapsed += dt;
        self.intervals.push(us);
        self.peak = self.peak.max(used);
        if self.elapsed < MEASURE_US {
            return None;
        }
        let frames = self.intervals.len();
        self.intervals.sort_unstable();
        let slow_n = frames.div_ceil(100);
        Some(ResultLine {
            backend: active?,
            frames,
            elapsed: self.elapsed,
            slow_us: self.intervals[frames - slow_n..].iter().map(|&n| u64::from(n)).sum(),
            slow_n,
            p95: self.intervals[(95 * frames).div_ceil(100) - 1],
            longest: self.intervals[frames - 1],
            peak: self.peak,
        })
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_reference_settings_can_start() {
        let sizes = Some([2560, 1440, 3840, 2160]);
        for mode in [dlss::DLSS, dlss::FSR] {
            assert!(eligible(sizes, mode, true, false, true));
            assert!(!eligible(None, mode, true, false, true));
            assert!(!eligible(Some([1920, 1080, 3840, 2160]), mode, true, false, true));
            assert!(!eligible(sizes, mode, false, false, true));
            assert!(!eligible(sizes, mode, true, true, true));
            assert!(!eligible(sizes, mode, true, false, false));
        }
        assert!(!eligible(sizes, 0, true, false, true));
    }

    #[test]
    fn excludes_loading_and_restarts_after_a_mode_change() {
        let mut c = Capture::default();
        for _ in 0..4000 {
            assert!(c.step(25_000, 13, Some(dlss::DLSS), 100).is_none());
        }
        assert_eq!(c.warmed, 0);
        for _ in 0..1800 {
            assert!(c.step(25_000, 3000, Some(dlss::DLSS), 100).is_none());
        }
        assert!(c.elapsed > 0);
        c.step(25_000, 3000, Some(dlss::FSR), 100);
        assert!(c.intervals.is_empty());
        assert_eq!(c.warmed, 0);
        for _ in 0..1500 {
            c.step(25_000, 3000, Some(dlss::FSR), 100);
        }
        for _ in 0..80 {
            c.step(25_000, 0, Some(dlss::FSR), 100);
        }
        assert_eq!(c.elapsed, 0);
        assert_eq!(c.warmed, 0);
    }

    #[test]
    fn includes_slow_frames_and_uses_actual_duration() {
        let mut c = Capture::default();
        let mut step = |us, draws, used| c.step(us, draws, Some(dlss::DLSS), used);
        for _ in 0..1201 {
            assert!(step(25_000, 2500, 500).is_none());
        }
        for _ in 0..2398 {
            assert!(step(25_000, 2500, 100).is_none());
        }
        assert_eq!(step(90_000, 100, 300), Some(ResultLine {
            backend: dlss::DLSS, frames: 2399, elapsed: 60_040_000,
            slow_us: 665_000, slow_n: 24, p95: 25_000, longest: 90_000, peak: 300,
        }));
    }
}
