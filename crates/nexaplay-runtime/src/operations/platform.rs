//! Windows policies and isolated Steam fixture. The parent owns start/restore.
use super::*;

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Maintenance {
    Startup,
    Manual,
    Bypass,
}
#[derive(Default)]
pub struct PermissionPolicy {
    declined: bool,
}
impl PermissionPolicy {
    pub fn run(
        &mut self,
        kind: Maintenance,
        cancel: &CancellationToken,
        mut action: impl FnMut(bool) -> Result<()>,
    ) -> Result<()> {
        check(cancel)?;
        if kind == Maintenance::Startup && self.declined {
            return Err(Error::Declined);
        }
        if kind != Maintenance::Bypass {
            match retry_locked(cancel, Duration::from_secs(10), || action(false)) {
                Err(Error::Access) => (),
                other => return other,
            }
        }
        let result = retry_locked(cancel, Duration::from_secs(10), || action(true));
        self.declined = result == Err(Error::Declined);
        result
    }
}
pub(super) fn retry_locked<T>(
    cancel: &CancellationToken,
    limit: Duration,
    mut work: impl FnMut() -> Result<T>,
) -> Result<T> {
    let start = Instant::now();
    loop {
        check(cancel)?;
        match work() {
            Err(Error::Locked) if start.elapsed() < limit => std::thread::sleep(
                Duration::from_millis(250).min(limit.saturating_sub(start.elapsed())),
            ),
            other => return other,
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Protection {
    Inactive,
    Active,
    Unknown,
}
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Assessment {
    Skipped,
    Verified,
    Unverified,
}
impl Assessment {
    pub fn recovery(self) -> Option<&'static str> {
        (self == Self::Unverified).then_some("Perlindungan belum dapat diperiksa. Coba lagi nanti.")
    }
}
/// In-memory adapter, accepts only the two synthetic component scopes.
#[derive(Debug, PartialEq, Eq, Clone, Copy)]
pub enum Scope {
    Components,
    PackageCache,
}
pub fn assess(
    protection: Protection,
    scopes: &[Scope],
    mut fixture: impl FnMut(Scope) -> bool,
) -> Assessment {
    match protection {
        Protection::Inactive => Assessment::Skipped,
        Protection::Active if !scopes.is_empty() && scopes.iter().copied().all(&mut fixture) => {
            Assessment::Verified
        }
        _ => Assessment::Unverified,
    }
}

pub trait Steam {
    fn running(&mut self) -> Result<bool>;
    fn request_stop(&mut self) -> Result<()>;
    fn request_start(&mut self, flush: bool) -> Result<()>;
    fn pending(&mut self) -> Result<bool>;
}
fn wait(
    timeout: Duration,
    token: &CancellationToken,
    mut ready: impl FnMut() -> Result<bool>,
) -> Result<()> {
    let start = Instant::now();
    loop {
        check(token)?;
        if ready()? {
            return Ok(());
        }
        if start.elapsed() >= timeout {
            return Err(Error::Timeout);
        }
        std::thread::sleep(Duration::from_millis(25))
    }
}
pub fn coordinate<T>(
    steam: &mut impl Steam,
    manual: bool,
    token: &CancellationToken,
    timeout: Duration,
    work: impl FnOnce() -> Result<T>,
) -> Result<T> {
    check(token)?;
    let running = steam.running()?;
    if running {
        steam.request_stop()?;
        let mut stopped = None;
        let stop = wait(timeout, token, || {
            if steam.running()? {
                stopped = None;
                return Ok(false);
            }
            Ok(stopped.get_or_insert_with(Instant::now).elapsed() >= Duration::from_millis(500))
        });
        if let Err(e) = stop {
            if !steam.running()? {
                restore(steam, false, timeout)?
            }
            return Err(e);
        }
    }
    let result = check(token).and_then(|_| work());
    if running || manual && result.is_ok() {
        restore(steam, manual && result.is_ok(), timeout)?;
    }
    result
}
fn restore(steam: &mut impl Steam, flush: bool, timeout: Duration) -> Result<()> {
    steam.request_start(flush)?;
    // Restoration must finish even when the initiating operation was cancelled.
    wait(timeout, &CancellationToken::new(), || steam.running()).map_err(|_| Error::Recovery)?;
    if flush && wait(timeout, &CancellationToken::new(), || Ok(!steam.pending()?)).is_err() {
        return Err(Error::Pending);
    }
    Ok(())
}
pub(super) struct Fixture<'a>(pub &'a Path);
impl Steam for Fixture<'_> {
    fn running(&mut self) -> Result<bool> {
        Ok(path(self.0, "steam-fixture/running")?.try_exists()?)
    }
    fn request_stop(&mut self) -> Result<()> {
        fs::remove_file(path(self.0, "steam-fixture/running")?)?;
        Ok(())
    }
    fn request_start(&mut self, flush: bool) -> Result<()> {
        // Marker contents stand in for the process command and the client's acknowledgement.
        let mut f = fs::File::create_new(path(self.0, "steam-fixture/running")?)?;
        use io::Write;
        f.write_all(if flush { b"FlushConfig=1" } else { b"normal" })?;
        Ok(())
    }
    fn pending(&mut self) -> Result<bool> {
        Ok(path(self.0, "steam-fixture/pending")?.try_exists()?)
    }
}

fn field<'a>(text: &'a str, key: &str) -> impl Iterator<Item = &'a str> {
    text.lines().filter_map(move |line| {
        let mut fields = line.trim().strip_prefix('"')?.split('"');
        if !fields.next()?.eq_ignore_ascii_case(key) {
            return None;
        }
        fields.nth(1)
    })
}
/// Ordered registry slots (HKCU, WOW HKCU, HKLM, WOW HKLM), then environment,
/// install defaults and running process. Paths are relative to the isolated root.
pub fn locate(
    root: &Path,
    registry: [Option<&str>; 4],
    fallbacks: [Option<&str>; 5],
) -> Option<PathBuf> {
    registry
        .into_iter()
        .chain(fallbacks)
        .flatten()
        .filter_map(|s| path(root, s).ok())
        .find(|p| p.is_dir())
}
fn libraries(root: &Path) -> Result<Vec<PathBuf>> {
    let steam = path(root, "steam-fixture")?;
    let mut libs = vec![steam.clone()];
    let vdf = path(&steam, "steamapps/libraryfolders.vdf")?;
    if vdf.try_exists()? {
        let data = read(&vdf, 4 << 20)?;
        for raw in field(&String::from_utf8_lossy(&data), "path") {
            let native = raw.replace("\\\\", "\\");
            let rel = Path::new(&native)
                .strip_prefix(&steam)
                .map_err(|_| Error::Invalid)?;
            if rel.as_os_str().is_empty() {
                continue;
            }
            let dir = path(&steam, &rel.to_string_lossy().replace('\\', "/"))?;
            if dir.is_dir() && !libs.contains(&dir) {
                libs.push(dir)
            }
        }
    }
    Ok(libs)
}
pub fn manifest(profile: &MigrationProfile, id: u32) -> Result<Option<PathBuf>> {
    for lib in libraries(profile.root())? {
        let file = path(&lib, &format!("steamapps/appmanifest_{id}.acf"))?;
        if file.try_exists()? {
            return Ok(Some(file));
        }
    }
    Ok(None)
}
pub fn installed_folder(profile: &MigrationProfile, id: u32) -> Result<Option<PathBuf>> {
    let Some(file) = manifest(profile, id)? else {
        return Ok(None);
    };
    let bytes = read(&file, 4 << 20)?;
    let text = String::from_utf8_lossy(&bytes);
    if field(&text, "appid").next().and_then(|v| v.parse().ok()) != Some(id) {
        return Err(Error::Invalid);
    }
    let dir = field(&text, "installdir")
        .next()
        .filter(|s| valid_name(s))
        .ok_or(Error::Invalid)?;
    let folder = path(
        file.parent().ok_or(Error::Invalid)?,
        &format!("common/{dir}"),
    )?;
    Ok(folder.is_dir().then_some(folder))
}
pub fn shortcut(enabled: bool, hint: &str) -> bool {
    enabled && !hint.trim().is_empty()
}

/// Only update the immediate apps/<id> block. Keep unrelated lines and comments.
pub fn launch_options(lines: &mut Vec<String>, id: u32, value: &str) -> Result<()> {
    if id == 0 || value.contains(['\r', '\n', '\0']) {
        return Err(Error::Invalid);
    }
    let mut begin = 0;
    let mut end = lines.len();
    let mut indent = String::new();
    let escaped = value.replace('\\', "\\\\").replace('"', "\\\"");
    for (i, key) in [
        "UserLocalConfigStore",
        "Software",
        "Valve",
        "Steam",
        "apps",
        &id.to_string(),
        "LaunchOptions",
    ]
    .into_iter()
    .enumerate()
    {
        let mut depth = 0i32;
        let mut found = None;
        for (n, line) in lines.iter().enumerate().take(end).skip(begin) {
            let s = line.trim();
            if depth == 0
                && s.split('"')
                    .nth(1)
                    .is_some_and(|k| k.eq_ignore_ascii_case(key))
            {
                found = Some(n);
                break;
            }
            match s {
                "{" => depth += 1,
                "}" => depth -= 1,
                _ => (),
            }
        }
        if key == "LaunchOptions" {
            let line = format!("{indent}\"LaunchOptions\"\t\t\"{escaped}\"");
            if let Some(n) = found {
                lines[n] = line
            } else {
                lines.insert(end, line)
            }
            return Ok(());
        }
        if found.is_none() && i >= 4 {
            lines.splice(
                end..end,
                [
                    format!("{indent}\"{key}\""),
                    format!("{indent}{{"),
                    format!("{indent}}}"),
                ],
            );
            found = Some(end);
            end += 3;
        }
        let n = found.ok_or(Error::Invalid)?;
        indent = lines[n][..lines[n].len() - lines[n].trim_start().len()].to_owned() + "\t";
        let open = (n + 1..end)
            .find(|j| !lines[*j].trim().is_empty())
            .filter(|j| lines[*j].trim() == "{")
            .ok_or(Error::Invalid)?;
        begin = open + 1;
        depth = 1;
        end = (begin..end)
            .find(|j| {
                match lines[*j].trim() {
                    "{" => depth += 1,
                    "}" => depth -= 1,
                    _ => (),
                }
                depth == 0
            })
            .ok_or(Error::Invalid)?;
    }
    Err(Error::Invalid)
}
