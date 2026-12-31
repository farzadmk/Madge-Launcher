//! Measure real presents with a fixed scale. A scoped hint is consumed at
//! the next launch only. Recreating the render targets in play stalls for seconds.
use super::{DLSS, FSR, Relaxed, TAKEN, XESS};
use std::{
    fs::{self, File},
    io::{self, Write},
    path::Path,
    sync::{Mutex, OnceLock},
};

// The first seconds of world rendering still show mostly loading scenery.
// Let streaming settle before collecting a consecutive one-second sample set.
const WARMUP: usize = 30;
const WINDOW: usize = 24;

fn target(value: Option<&str>, benchmark: bool) -> Option<u32> {
    if benchmark {
        return None;
    }
    value?
        .parse()
        .ok()
        .filter(|fps| matches!(fps, 30 | 40 | 60))
}

fn requested() -> Option<u32> {
    static TARGET: OnceLock<Option<u32>> = OnceLock::new();
    *TARGET.get_or_init(|| {
        target(
            std::env::var("MADGE_FPS_TARGET").ok().as_deref(),
            std::env::var_os("MADGE_REFERENCE").is_some(),
        )
    })
}

pub(crate) fn enabled() -> bool {
    requested().is_some()
}

fn persist(dir: &Path, key: &str, choice: &str) -> io::Result<()> {
    if key.len() != 32 || !key.as_bytes().iter().all(u8::is_ascii_hexdigit) {
        return Err(io::Error::other("invalid GPU profile key"));
    }
    let name = format!("madge-gpu-{key}");
    let tmp = dir.join(format!("{name}.{}.tmp", std::process::id()));
    let mut file = File::create_new(&tmp)?;
    let result = (|| {
        file.write_all(choice.as_bytes())?;
        drop(file);
        fs::rename(&tmp, dir.join(format!("{name}.hint")))
    })();
    if result.is_err() {
        let _ = fs::remove_file(&tmp);
    }
    result
}

#[derive(Default)]
struct Tuner {
    warmed: usize,
    ratios: [f64; WINDOW],
    count: usize,
    slow: usize,
    selected: Option<u64>,
    finished: bool,
}

// Use the highest standard mode whose pixel cost could meet the goal.
// Performance is the automatic floor. Never raise a user's lower setting.
fn recommend(scale: f32, fraction: f64) -> &'static str {
    if fraction >= 0.93 || scale <= 0.51 {
        return "keep";
    }
    let budget = scale as f64 * fraction.sqrt();
    if scale > 0.68 && budget >= 2. / 3. {
        "quality"
    } else if scale > 0.59 && budget >= 0.58 {
        "balanced"
    } else {
        "performance"
    }
}

impl Tuner {
    fn observe(
        &mut self,
        selection: u64,
        fraction: f64,
        busy: f64,
        gameplay: bool,
    ) -> Option<&'static str> {
        if self.finished {
            return None;
        }
        if !gameplay || !busy.is_finite() || !fraction.is_finite() || fraction <= 0. {
            self.count = 0;
            self.slow = 0;
            return None;
        }
        if self.selected.is_some_and(|value| value != selection) {
            self.finished = true; // Respect manual in-game changes.
            return None;
        }
        self.selected = Some(selection);
        if self.warmed < WARMUP {
            self.warmed += 1;
            return None;
        }
        self.ratios[self.count] = fraction;
        self.count += 1;
        if busy >= 92. && fraction < 0.93 {
            self.slow += 1;
        }
        if self.count < WINDOW {
            return None;
        }
        self.finished = true;
        self.ratios.sort_unstable_by(f64::total_cmp);
        let median = (self.ratios[WINDOW / 2 - 1] + self.ratios[WINDOW / 2]) * 0.5;
        Some(if self.slow >= 18 {
            recommend(f32::from_bits(selection as u32), median)
        } else {
            "keep"
        })
    }
}

pub(crate) fn sample(fps: f64, busy: f64, draws: f64, seconds: f64) {
    let Some(target) = requested() else { return };
    static TUNER: Mutex<Option<Tuner>> = Mutex::new(None);
    let mut state = TUNER.lock().unwrap_or_else(|e| e.into_inner());
    let tuner = state.get_or_insert_with(Tuner::default);
    if tuner.finished {
        return;
    }
    let selected = TAKEN.load(Relaxed);
    let interval = crate::frame::interval_us();
    let goal = if interval == 0 {
        target as f64
    } else {
        (target as f64).min(1e6 / interval as f64)
    };
    let valid = selected == super::asked_for()
        && super::on()
        && matches!(super::upscaler_of(selected), DLSS | FSR | XESS)
        && super::dispatch_sizes().is_some()
        && draws >= 500.
        && seconds <= 1.25
        && !crate::pipeline::startup_active()
        && crate::pipeline::making() == 0
        && !crate::rr::menu();
    if let Some(choice) = tuner.observe(selected, fps / goal, busy, valid) {
        let median_fps = goal * (tuner.ratios[WINDOW / 2 - 1] + tuner.ratios[WINDOW / 2]) * 0.5;
        tracing::info!(
            goal,
            median_fps,
            slow_seconds = tuner.slow,
            choice,
            "Madge GPU recommendation for next launch"
        );
        if let (Some(root), Ok(key)) = (
            std::env::var_os("LARP_CACHE_DIR"),
            std::env::var("MADGE_TUNE_KEY"),
        ) {
            let _ = std::thread::Builder::new()
                .name("madge-gpu-hint".into())
                .spawn(move || {
                    if let Err(error) = persist(Path::new(&root), &key, choice) {
                        tracing::warn!(%error, "could not save GPU recommendation");
                    }
                });
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    const Q: u64 = super::super::QUALITY.to_bits() as u64;
    #[test]
    fn opt_in_and_fixed_reference() {
        assert_eq!(target(Some("30"), false), Some(30));
        for key in [None, Some("0"), Some("29"), Some("120")] {
            assert_eq!(target(key, false), None);
        }
        assert_eq!(target(Some("60"), true), None);
    }
    #[test]
    fn only_sustained_gpu_load_counts() {
        for (busy, ratio, expected) in [
            (98., 0.52, "performance"),
            (98., 0.85, "balanced"),
            (60., 0.5, "keep"),
            (99., 0.99, "keep"),
        ] {
            let mut t = Tuner::default();
            for _ in 0..WARMUP + 16 {
                assert_eq!(t.observe(Q, 0.5, 98., true), None);
            }
            assert_eq!(t.observe(Q, 0.5, 98., false), None);
            for _ in 0..WINDOW - 1 {
                assert_eq!(t.observe(Q, ratio, busy, true), None);
            }
            assert_eq!(t.observe(Q, 0.2, 100., true), Some(expected));
            assert_eq!(t.observe(Q, ratio, busy, true), None);
        }
    }
    #[test]
    fn skip_loading_scenery_before_picking_a_mode() {
        let mut t = Tuner::default();
        for _ in 0..WARMUP {
            assert_eq!(t.observe(Q, 23. / 30., 98., true), None);
            assert_eq!(t.observe(Q, 1., 0., false), None);
        }
        assert_eq!((t.count, t.slow), (0, 0));
        for _ in 0..WINDOW - 1 {
            assert_eq!(t.observe(Q, 16. / 30., 98., true), None);
        }
        assert_eq!(t.observe(Q, 16. / 30., 98., true), Some("performance"));
    }
    #[test]
    fn respects_floor_and_manual_overrides() {
        assert_eq!(recommend(0.5, 0.4), "keep");
        assert_eq!(recommend(0.333, 0.4), "keep");
        assert_eq!(recommend(1., 0.55), "quality");
        let mut t = Tuner::default();
        t.observe(Q, 0.6, 99., true);
        t.observe(0.58f32.to_bits().into(), 0.6, 99., true);
        assert!(t.finished);
    }
    #[test]
    fn only_writes_scoped_hints() {
        let root = std::env::temp_dir().join(format!("madge-hint-{}", std::process::id()));
        fs::create_dir(&root).unwrap();
        assert!(persist(&root, "../test", "keep").is_err());
        let key = "a".repeat(32);
        persist(&root, &key, "keep").unwrap();
        persist(&root, &key, "balanced").unwrap();
        assert_eq!(
            fs::read_to_string(root.join(format!("madge-gpu-{key}.hint"))).unwrap(),
            "balanced"
        );
        fs::remove_dir_all(root).unwrap();
    }
}
