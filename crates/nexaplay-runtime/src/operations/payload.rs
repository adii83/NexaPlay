//! Local transport implements the ordered provider contract without contacting live services.
use super::*;
use serde_json::Value;
use std::{
    collections::BTreeMap,
    io::{Cursor, Read},
};
const MIB: usize = 1 << 20;
type Files = Vec<(String, Vec<u8>)>;
pub(super) fn unpack(bytes: &[u8], token: &CancellationToken) -> Result<Files> {
    unpack_archive(bytes, token, false)
}
pub(super) fn unpack_plugin(bytes: &[u8], token: &CancellationToken) -> Result<Files> {
    unpack_archive(bytes, token, true)
}
fn unpack_archive(bytes: &[u8], token: &CancellationToken, plugin: bool) -> Result<Files> {
    if bytes.len() > 128 * MIB {
        return Err(Error::Invalid);
    }
    let mut zip = zip::ZipArchive::new(Cursor::new(bytes)).map_err(|_| Error::Invalid)?;
    if zip.len() > 10000 {
        return Err(Error::Invalid);
    }
    let mut files = Vec::new();
    let mut total = 0;
    for i in 0..zip.len() {
        check(token)?;
        let mut entry = zip.by_index(i).map_err(|_| Error::Invalid)?;
        if plugin
            && (entry.is_dir()
                || entry.name().contains('\\')
                || entry.name().starts_with("__MACOSX/"))
        {
            return Err(Error::Invalid);
        }
        let name = entry.name().replace('\\', "/");
        let normalized = name.strip_suffix('/').unwrap_or(&name);
        if normalized.len() > 1024
            || normalized.split('/').count() > 64
            || !normalized.split('/').all(valid_name)
            || entry.encrypted()
            || !matches!(
                entry.compression(),
                zip::CompressionMethod::Stored | zip::CompressionMethod::Deflated
            )
            || !matches!(entry.unix_mode().unwrap_or(0) & 0xf000, 0 | 0x4000 | 0x8000)
        {
            return Err(Error::Invalid);
        }
        if entry.is_dir() || name.starts_with("__MACOSX/") {
            continue;
        }
        let size = entry.size();
        if size > 64 * MIB as u64 {
            return Err(Error::Invalid);
        }
        total += size;
        if total > 256 * MIB as u64 {
            return Err(Error::Invalid);
        }
        let mut data = Vec::new();
        let mut buf = [0u8; 65536];
        loop {
            check(token)?;
            let n = entry.read(&mut buf).map_err(|_| Error::Invalid)?;
            if n == 0 {
                break;
            }
            if (data.len() + n) as u64 > size {
                return Err(Error::Invalid);
            }
            data.extend_from_slice(&buf[..n]);
        }
        if data.len() as u64 != size {
            return Err(Error::Invalid);
        }
        files.push((name, data))
    }
    Ok(files)
}
fn process(data: &[u8], mode: &str) -> Result<Vec<u8>> {
    let text = String::from_utf8_lossy(data);
    let mut out = Vec::new();
    let mut kept = false;
    let mut lines = text.split('\n').peekable();
    while let Some(raw) = lines.next() {
        let raw = if lines.peek().is_some() {
            raw.strip_suffix('\r').unwrap_or(raw)
        } else {
            raw
        };
        let line =
            raw.trim_start_matches(|c: char| c == '\u{feff}' || c.is_whitespace() && c != '\u{85}');
        if mode == "spin0zai"
            && !["addappid(", "adddlc(", "setManifestid("]
                .iter()
                .any(|p| line.starts_with(p))
        {
            continue;
        }
        if kept {
            out.push(b'\n')
        }
        kept = true;
        out.extend_from_slice(raw.as_bytes());
        if out.len() > 64 * MIB {
            return Err(Error::Invalid);
        }
    }
    if kept {
        out.push(b'\n')
    }
    out.extend_from_slice("\n-- Made with love by NexaPlay ID \u{1f5a4}\u{1f90d}".as_bytes());
    if out.len() > 64 * MIB {
        return Err(Error::Invalid);
    }
    Ok(out)
}
fn walk(root: &Path, files: &mut Vec<PathBuf>) -> Result<()> {
    for entry in fs::read_dir(root)? {
        let entry = entry?;
        if !safe(&entry.metadata()?) {
            return Err(Error::Invalid);
        }
        if entry.file_type()?.is_dir() {
            walk(&entry.path(), files)?
        } else {
            files.push(entry.path())
        }
    }
    Ok(())
}
pub(super) struct Payload {
    pub lua: Vec<u8>,
    pub manifests: BTreeMap<String, Vec<u8>>,
}
pub(super) fn prepare(
    id: u32,
    bytes: &[u8],
    mode: Option<&str>,
    token: &CancellationToken,
) -> Result<Payload> {
    let mut files = unpack(bytes, token)?;
    if let Some(mode) = mode {
        // Mirror native directory order including case collisions on Windows.
        let temp = tempfile::tempdir()?;
        for (name, data) in files {
            check(token)?;
            let dest = path(temp.path(), &name)?;
            fs::create_dir_all(dest.parent().ok_or(Error::Invalid)?)?;
            fs::write(dest, data)?;
        }
        let mut paths = vec![];
        walk(temp.path(), &mut paths)?;
        let mut flat = BTreeMap::new();
        let mut total = 0;
        for file in paths {
            check(token)?;
            let name = file
                .file_name()
                .ok_or(Error::Invalid)?
                .to_string_lossy()
                .to_lowercase();
            let data = if name.ends_with(".lua") {
                process(&read(&file, 64 << 20)?, mode)?
            } else if name.ends_with(".manifest") {
                read(&file, 64 << 20)?
            } else {
                continue;
            };
            total += data.len();
            if total > 256 * MIB {
                return Err(Error::Invalid);
            }
            flat.insert(name, data);
        }
        files = flat.into_iter().collect();
    }
    let mut lua = None;
    let mut manifests = BTreeMap::new();
    for (name, data) in files {
        let name = name.rsplit('/').next().ok_or(Error::Invalid)?;
        if name.to_ascii_lowercase().ends_with(".manifest") {
            manifests.insert(name.to_lowercase(), data);
        } else if name
            .strip_suffix(".lua")
            .is_some_and(|s| !s.is_empty() && s.bytes().all(|b| b.is_ascii_digit()))
            && (lua.is_none() || name == format!("{id}.lua"))
        {
            lua = Some(data)
        }
    }
    Ok(Payload {
        lua: lua.ok_or(Error::Invalid)?,
        manifests,
    })
}
fn registry(root: &Path) -> Result<Value> {
    for name in ["data/api.json", "public/data/api.json", "api.json"] {
        let p = path(root, name)?;
        if p.try_exists()? {
            return serde_json::from_slice(&read(&p, 1 << 20)?).map_err(|_| Error::Invalid);
        }
    }
    Err(Error::Source)
}
pub(super) fn fetch(root: &Path, id: u32, token: &CancellationToken) -> Result<Payload> {
    let root = path(root, "plugin-fixture/providers")?;
    let config = registry(&root)?;
    chain(&config, id, token, |url| {
        // Fixtures declare a response per URL. No general-purpose network or file access.
        let name = url
            .strip_prefix("fixture://")
            .filter(|s| valid_name(s))
            .ok_or(Error::Source)?;
        let meta = path(&root, &format!("{name}.status"))?;
        let code = if meta.try_exists()? {
            String::from_utf8_lossy(&read(&meta, 8)?)
                .trim()
                .parse()
                .map_err(|_| Error::Source)?
        } else {
            200
        };
        Ok((
            code,
            read(&path(&root, &format!("{name}.zip"))?, 128 << 20)?,
        ))
    })
}
pub(super) fn chain(
    config: &Value,
    id: u32,
    token: &CancellationToken,
    mut load: impl FnMut(&str) -> Result<(i32, Vec<u8>)>,
) -> Result<Payload> {
    let sources = config["api_list"].as_array().ok_or(Error::Invalid)?;
    for entry in sources {
        check(token)?;
        if entry.get("enabled").is_some_and(|v| v != true) {
            continue;
        }
        let Some(url) = entry["url"].as_str() else {
            continue;
        };
        let url = url
            .replace("{appid}", &id.to_string())
            .replace("<appid>", &id.to_string());
        let (code, bytes) = match load(&url) {
            Ok(v) => v,
            Err(Error::Cancelled) => return Err(Error::Cancelled),
            Err(_) => continue,
        };
        check(token)?;
        let status = &entry["success_code"];
        if !(if status == "2xx" {
            (200..300).contains(&code)
        } else {
            code == status
                .as_i64()
                .and_then(|v| i32::try_from(v).ok())
                .unwrap_or(200)
        }) {
            continue;
        }
        let mode = match entry.get("lua_processing") {
            Some(m) => match mode::resolve_mode(m.as_str().unwrap_or(""), &url) {
                Some(v) => Some(v),
                None => continue,
            },
            None => None,
        };
        match prepare(id, &bytes, mode, token) {
            Ok(v) => return Ok(v),
            Err(Error::Cancelled) => return Err(Error::Cancelled),
            Err(Error::Invalid) => continue,
            Err(e) => return Err(e),
        }
    }
    check(token)?;
    Err(Error::Source)
}
