//! Optional sequential mirror for rotating disks. The loose cache remains
//! authoritative. A miss or changed file takes the original code path.
use std::collections::{HashMap, HashSet};
use std::fs::{self, File};
use std::io::{self, BufReader, BufWriter, Read, Write};
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicU64, Ordering::Relaxed};
use std::sync::{Mutex, OnceLock, RwLock};
use std::time::{Instant, UNIX_EPOCH};

const FILE: &str = "madge-startup.pack";
const HISTORY: &str = "madge-startup.used";
const MAGIC: &[u8; 8] = b"MDGPK001";
const LIMIT: u64 = 640 << 20;
const MAX_ITEM: usize = 8 << 20;
const MAX_COUNT: usize = 65536;
const BLOCK: usize = 2 << 20;

fn invalid() -> io::Error {
    io::Error::new(io::ErrorKind::InvalidData, "invalid cache pack")
}

fn stamp(meta: &fs::Metadata) -> Option<u64> {
    meta.modified()
        .ok()?
        .duration_since(UNIX_EPOCH)
        .ok()?
        .as_nanos()
        .try_into()
        .ok()
}

fn key_valid(bytes: &[u8], width: usize) -> bool {
    bytes.len() == width && bytes.iter().all(u8::is_ascii_hexdigit)
}

// Cache keys change across shader builds and graphics profiles. A scan in
// filename order can exhaust the memory cap on entries we never request.
// Index only keys, never user paths. This is an optional packing hint.
struct WorkingSet {
    root: PathBuf,
    keys: HashSet<String>,
}

impl WorkingSet {
    fn save(&self) -> io::Result<()> {
        if self.keys.len() < 128 || self.keys.len() >= MAX_COUNT {
            return Ok(());
        }
        let tmp = self
            .root
            .join(format!("{HISTORY}.{}.tmp", std::process::id()));
        let mut writer = BufWriter::new(File::create_new(&tmp)?);
        let result = (|| {
            for key in &self.keys {
                writeln!(writer, "{key}")?;
            }
            writer.flush()?;
            drop(writer);
            fs::rename(&tmp, self.root.join(HISTORY))
        })();
        if result.is_err() {
            let _ = fs::remove_file(tmp);
        }
        result
    }

    fn load(dir: &Path, width: usize) -> Option<HashSet<String>> {
        let file = File::open(dir.join(HISTORY)).ok()?;
        let len = file.metadata().ok()?.len() as usize;
        if len > MAX_COUNT * (width + 1) || len < 128 * (width + 1) {
            return None;
        }
        let mut text = String::new();
        file.take(len as u64).read_to_string(&mut text).ok()?;
        if text.len() != len || !text.ends_with('\n') {
            return None;
        }
        let mut keys = HashSet::new();
        for key in text.lines() {
            if !key_valid(key.as_bytes(), width) || !keys.insert(key.to_owned()) {
                return None;
            }
        }
        Some(keys)
    }
}

fn write_pack(dir: &Path, width: usize, output: File) -> io::Result<usize> {
    let used = WorkingSet::load(dir, width);
    let mut out = BufWriter::with_capacity(BLOCK, output);
    out.write_all(MAGIC)?;
    let mut size = MAGIC.len() as u64;
    let mut count = 0;
    for shard in fs::read_dir(dir)? {
        let shard = shard?;
        let prefix = shard.file_name();
        let Some(prefix) = prefix.to_str() else {
            continue;
        };
        if !key_valid(prefix.as_bytes(), 2) || !shard.file_type()?.is_dir() {
            continue;
        }
        for item in fs::read_dir(shard.path())? {
            let item = item?;
            let key = format!("{prefix}{}", item.file_name().to_string_lossy());
            if used.as_ref().is_some_and(|keys| !keys.contains(&key)) {
                continue;
            }
            if !key_valid(key.as_bytes(), width) || !item.file_type()?.is_file() {
                continue;
            }
            let meta = item.metadata()?;
            let Some(time) = stamp(&meta) else { continue };
            if meta.len() == 0 || meta.len() > MAX_ITEM as u64 {
                continue;
            }
            size += width as u64 + 28 + meta.len();
            if size > LIMIT || count == MAX_COUNT {
                break;
            }
            let mut data = Vec::with_capacity(meta.len() as usize);
            File::open(item.path())?
                .take(meta.len() + 1)
                .read_to_end(&mut data)?;
            if data.len() as u64 != meta.len() {
                return Err(invalid());
            }
            out.write_all(key.as_bytes())?;
            out.write_all(&time.to_le_bytes())?;
            out.write_all(&(data.len() as u32).to_le_bytes())?;
            out.write_all(
                &blake3::Hasher::new()
                    .update(key.as_bytes())
                    .update(&data)
                    .finalize()
                    .as_bytes()[..16],
            )?;
            out.write_all(&data)?;
            count += 1;
        }
        if size > LIMIT || count == MAX_COUNT {
            break;
        }
    }
    out.flush()?;
    Ok(count)
}

/// Called explicitly from the launcher with the game closed.
pub fn build(root: &Path) -> io::Result<usize> {
    let mut total = 0;
    for (name, width) in [("shaders", 64), ("pipelines/blobs", 32)] {
        let dir = root.join(name);
        if !dir.is_dir() {
            continue;
        }
        let tmp = dir.join(format!("{FILE}.{}.tmp", std::process::id()));
        let output = File::create_new(&tmp)?;
        let result = write_pack(&dir, width, output).and_then(|n| {
            if n == 0 {
                fs::remove_file(&tmp)?;
            } else {
                fs::rename(&tmp, dir.join(FILE))?;
            }
            Ok(n)
        });
        if result.is_err() {
            let _ = fs::remove_file(&tmp);
        }
        total += result?;
    }
    Ok(total)
}

struct Entry {
    time: u64,
    data: Vec<u8>,
}
struct Pack {
    dir: PathBuf,
    items: HashMap<String, Entry>,
}

impl Pack {
    fn load(dir: &Path, width: usize) -> io::Result<Self> {
        let file = File::open(dir.join(FILE))?;
        let size = file.metadata()?.len();
        if !(8..=LIMIT).contains(&size) {
            return Err(invalid());
        }
        let room = crate::pipeline::avail_memory_headroom();
        if !room.is_some_and(|(commit, ram)| commit.min(ram) >= (4 << 30) + size) {
            return Err(io::Error::other("low memory"));
        }
        let start = Instant::now();
        let mut reader = BufReader::with_capacity(BLOCK, file.take(size));
        let mut magic = [0; 8];
        reader.read_exact(&mut magic)?;
        if &magic != MAGIC {
            return Err(invalid());
        }
        let mut left = size - 8;
        let mut items = HashMap::new();
        while left > 0 {
            let mut key = vec![0; width];
            let mut time = [0; 8];
            let mut len = [0; 4];
            reader.read_exact(&mut key)?;
            reader.read_exact(&mut time)?;
            reader.read_exact(&mut len)?;
            let len = u32::from_le_bytes(len) as usize;
            if !key_valid(&key, width) || !(1..=MAX_ITEM).contains(&len) || items.len() >= MAX_COUNT
            {
                return Err(invalid());
            }
            left = left
                .checked_sub((width + 28 + len) as u64)
                .ok_or_else(invalid)?;
            let mut digest = [0; 16];
            reader.read_exact(&mut digest)?;
            let mut data = vec![0; len];
            reader.read_exact(&mut data)?;
            if digest
                != blake3::Hasher::new()
                    .update(&key)
                    .update(&data)
                    .finalize()
                    .as_bytes()[..16]
            {
                return Err(invalid());
            }
            let key = String::from_utf8(key).map_err(|_| invalid())?;
            if items
                .insert(
                    key,
                    Entry {
                        time: u64::from_le_bytes(time),
                        data,
                    },
                )
                .is_some()
            {
                return Err(invalid());
            }
        }
        tracing::info!(
            entries = items.len(),
            mib = size >> 20,
            ms = start.elapsed().as_millis() as u64,
            "sequential cache loaded"
        );
        Ok(Self {
            dir: dir.into(),
            items,
        })
    }

    fn lookup(&self, path: &Path) -> Option<Vec<u8>> {
        let shard = path.parent()?;
        if shard.parent()? != self.dir {
            return None;
        }
        let key = format!(
            "{}{}",
            shard.file_name()?.to_str()?,
            path.file_name()?.to_str()?
        );
        let entry = self.items.get(&key)?;
        let meta = fs::symlink_metadata(path).ok()?;
        if !meta.is_file() || meta.len() != entry.data.len() as u64 || stamp(&meta)? != entry.time {
            return None;
        }
        Some(entry.data.clone())
    }
}

pub(crate) struct Startup {
    pack: OnceLock<RwLock<Option<Pack>>>,
    hits: AtomicU64,
    used: OnceLock<Mutex<Option<WorkingSet>>>,
}

impl Startup {
    const fn new() -> Self {
        Self {
            pack: OnceLock::new(),
            hits: AtomicU64::new(0),
            used: OnceLock::new(),
        }
    }
    pub(crate) fn read(&self, path: &Path, width: usize) -> Option<Vec<u8>> {
        let root = path.parent()?.parent()?;
        let working = self.used.get_or_init(|| {
            Mutex::new(Some(WorkingSet {
                root: root.to_owned(),
                keys: HashSet::new(),
            }))
        });
        if let Ok(mut slot) = working.lock()
            && let Some(set) = slot.as_mut()
            && set.root == root
            && set.keys.len() < MAX_COUNT
            && let Some(shard) = path.parent()?.file_name()?.to_str()
            && let Some(name) = path.file_name()?.to_str()
            && key_valid(shard.as_bytes(), 2)
            && key_valid(name.as_bytes(), width - 2)
        {
            set.keys.insert(format!("{shard}{name}"));
        }
        let data = self
            .pack
            .get_or_init(|| RwLock::new(Pack::load(root, width).ok()))
            .read()
            .ok()?
            .as_ref()?
            .lookup(path)?;
        self.hits.fetch_add(1, Relaxed);
        Some(data)
    }
    fn finish(&self) {
        let set = self
            .used
            .get_or_init(|| Mutex::new(None))
            .lock()
            .unwrap_or_else(|e| e.into_inner())
            .take();
        if let Some(set) = set
            && let Err(error) = set.save()
        {
            tracing::debug!(%error, "could not record cache packing hint");
        }
        let lock = self.pack.get_or_init(|| RwLock::new(None));
        let old = lock.write().unwrap_or_else(|e| e.into_inner()).take();
        if old.is_some() {
            tracing::info!(hits = self.hits.load(Relaxed), "sequential cache released");
        }
    }
}

pub(crate) static SHADERS: Startup = Startup::new();
pub(crate) static BLOBS: Startup = Startup::new();

pub(crate) fn finish() {
    SHADERS.finish();
    BLOBS.finish();
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn pack_excludes_inactive_profiles_and_ignores_bad_hints() {
        let root = std::env::temp_dir().join(format!("madge-keys-{}", std::process::id()));
        fs::create_dir(&root).unwrap();
        let dir = root.join("pipelines/blobs");
        let shard = dir.join("00");
        fs::create_dir_all(&shard).unwrap();
        for i in 0..150 {
            fs::write(shard.join(format!("{i:030x}")), [1]).unwrap();
        }
        let set = WorkingSet {
            root: dir.clone(),
            keys: (0..128).map(|i| format!("{i:032x}")).collect(),
        };
        set.save().unwrap();
        assert_eq!(build(&root).unwrap(), 128);
        fs::write(dir.join(HISTORY), "../bad\n".repeat(800)).unwrap();
        assert_eq!(build(&root).unwrap(), 150);
        fs::remove_dir_all(&root).unwrap();
    }

    #[test]
    fn pack_retains_loose_cache_authority_and_releases_memory() {
        let root = std::env::temp_dir().join(format!("madge-pack-{}", std::process::id()));
        fs::create_dir(&root).unwrap();
        let dir = root.join("shaders");
        let shard = dir.join("ab");
        fs::create_dir_all(&shard).unwrap();
        let path = shard.join("c".repeat(62));
        fs::write(&path, b"example").unwrap();
        fs::write(shard.join("ignored.tmp"), b"skip").unwrap();
        assert_eq!(build(&root).unwrap(), 1);
        assert_eq!(build(&root).unwrap(), 1);
        let startup = Startup::new();
        assert_eq!(startup.read(&path, 64).unwrap(), b"example");
        fs::write(&path, b"other-size").unwrap();
        assert!(startup.read(&path, 64).is_none());
        fs::remove_file(&path).unwrap();
        assert!(startup.read(&path, 64).is_none());
        startup.finish();
        assert!(startup.pack.get().unwrap().read().unwrap().is_none());
        let file = dir.join(FILE);
        let mut bytes = fs::read(&file).unwrap();
        bytes[8] = b'f';
        fs::write(&file, &bytes).unwrap();
        assert!(Pack::load(&dir, 64).is_err());
        fs::write(&file, &bytes[..12]).unwrap();
        assert!(Pack::load(&dir, 64).is_err());
        fs::remove_dir_all(&root).unwrap();
    }
}
