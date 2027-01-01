//! Isolated P11 adapter. Only migration fixtures are writable, even for a valid selection.
use super::*;
use io::{Read, Write};
use nexaplay_core::catalog::{FixEntry, FixFile};
use online::archive::{self, Mode};
use platform::Steam;
use serde_json::Value;

#[derive(Clone)]
pub struct Package {
    data: FixEntry,
    password: String,
}
impl Package {
    /// Explicit transport for controlled integration tests. The desktop only reads fixtures.
    pub async fn download(
        &self,
        profile: &MigrationProfile,
        token: &CancellationToken,
        progress: impl Fn(u8),
    ) -> Result<tempfile::TempDir> {
        let client = reqwest::Client::builder()
            .https_only(true)
            .redirect(reqwest::redirect::Policy::none())
            .read_timeout(Duration::from_secs(60))
            .build()
            .map_err(|_| Error::Source)?;
        let work = tempfile::tempdir_in(path(profile.root(), "temp")?)?;
        for (index, file) in self.data.files.iter().enumerate() {
            let dest = path(work.path(), &file.filename)?;
            online::download::bypass_part(&client, file, &dest, token).await?;
            progress(((index + 1) * 100 / self.data.files.len()) as u8);
        }
        Ok(work)
    }
    pub(crate) fn parse(entry: &FixEntry, row: &Value) -> Option<Self> {
        if entry.app_id <= 0 || entry.effective_target_app_id() <= 0 || entry.is_steam_type() {
            return None;
        }
        let files = row["files"].as_array()?;
        if files.is_empty() || files.len() > 100 {
            return None;
        }
        let mut parts = Vec::new();
        let mut names = BTreeSet::new();
        let mut numbers = BTreeSet::new();
        for item in files {
            let part = i32::try_from(item["part"].as_i64()?).ok()?;
            let filename = item["filename"].as_str()?;
            let key = filename.to_lowercase();
            let link = url::Url::parse(item["gdrive_url"].as_str()?).ok()?;
            if part <= 0
                || !numbers.insert(part)
                || !valid_name(filename)
                || !(key.ends_with(".rar") || key.ends_with(".zip"))
                || !names.insert(key)
                || link.scheme() != "https"
                || link.password().is_some()
                || !link.username().is_empty()
            {
                return None;
            }
            parts.push(FixFile {
                part,
                filename: filename.into(),
                drive_id: item["gdrive_id"].as_str().unwrap_or_default().to_owned(),
                drive_url: link.into(),
            });
        }
        parts.sort_by_key(|p| p.part);
        let mut data = entry.clone();
        data.files = parts.into();
        data.use_shortcut = row["use_shortcut"].as_bool().unwrap_or(false);
        data.exe_hint = row["exe_hint"].as_str().map(str::to_owned);
        let password = row["password"].as_str().unwrap_or_default().to_owned();
        Some(Self { data, password })
    }
}

#[derive(Serialize, Debug, PartialEq)]
#[serde(rename_all = "camelCase")]
pub struct Report {
    pub outcome: Outcome,
    pub game_files_may_have_changed: bool,
}
#[derive(Serialize, Debug, PartialEq)]
#[serde(rename_all = "camelCase")]
pub enum Outcome {
    Applied,
    Cancelled,
    Declined,
    Missing,
    Busy,
    Failed,
}

fn acquire_files(
    root: &Path,
    package: &Package,
    dir: &Path,
    token: &CancellationToken,
    progress: &impl Fn(u8),
) -> Result<Vec<PathBuf>> {
    let mut files = Vec::new();
    for (index, file) in package.data.files.iter().enumerate() {
        check(token)?;
        let source = path(
            root,
            &format!(
                "plugin-fixture/bypass/{}/{}",
                package.data.app_id, file.filename
            ),
        )?;
        let dest = path(dir, &file.filename)?;
        let mut input = fs::File::open(source)?;
        let total = input.metadata()?.len();
        if !(1..=4u64 << 30).contains(&total) {
            return Err(Error::Invalid);
        }
        let mut output = fs::File::create_new(&dest)?;
        let mut buffer = [0; 65536];
        let mut size = 0;
        let deadline = Instant::now() + Duration::from_secs(1200);
        loop {
            check(token)?;
            if Instant::now() > deadline {
                return Err(Error::Timeout);
            }
            let count = input.read(&mut buffer)?;
            if count == 0 {
                break;
            }
            size += count as u64;
            if size > total {
                return Err(Error::Invalid);
            }
            output.write_all(&buffer[..count])?;
        }
        if size != total {
            return Err(Error::Invalid);
        }
        files.push(dest);
        progress((10 + 55 * (index + 1) / package.data.files.len()) as u8);
    }
    Ok(files)
}
fn write(file: &Path, bytes: &[u8]) -> Result<()> {
    let mut temp = tempfile::NamedTempFile::new_in(file.parent().ok_or(Error::Invalid)?)?;
    temp.write_all(bytes)?;
    temp.as_file().sync_all()?;
    temp.persist(file).map_err(|e| e.error)?;
    Ok(())
}
fn find_exe(game: &Path, hint: &str, token: &CancellationToken) -> Result<PathBuf> {
    let hint = hint.trim().replace('\\', "/");
    let direct = path(game, &hint)?;
    if !direct
        .extension()
        .is_some_and(|v| v.eq_ignore_ascii_case("exe"))
    {
        return Err(Error::Invalid);
    }
    if direct.is_file() {
        return Ok(direct);
    }
    let name = direct
        .file_name()
        .and_then(|s| s.to_str())
        .ok_or(Error::Invalid)?;
    let mut todo = vec![game.to_owned()];
    while let Some(dir) = todo.pop() {
        for item in fs::read_dir(dir)? {
            check(token)?;
            let file = item?.path();
            let metadata = fs::symlink_metadata(&file)?;
            if !safe(&metadata) {
                continue;
            }
            if metadata.is_dir() {
                todo.push(file)
            } else if file
                .file_name()
                .is_some_and(|s| s.eq_ignore_ascii_case(name))
                && file
                    .extension()
                    .is_some_and(|s| s.eq_ignore_ascii_case("exe"))
            {
                return Ok(file);
            }
        }
    }
    Err(Error::Invalid)
}
fn finalize(
    root: &Path,
    game: &Path,
    id: u32,
    hint: &str,
    token: &CancellationToken,
) -> Result<()> {
    let exe = find_exe(game, hint, token)?;
    let users = path(root, "steam-fixture/userdata")?;
    let active = path(root, "steam-fixture/active-user")?;
    let mut candidates = Vec::new();
    if active.is_file() {
        let user = String::from_utf8(read(&active, 32)?).map_err(|_| Error::Invalid)?;
        candidates.push(user.trim().parse::<u32>().map_err(|_| Error::Invalid)?);
    } else {
        for entry in fs::read_dir(&users)? {
            let name = entry?.file_name();
            if let Some(n) = name.to_str().and_then(|n| n.parse::<u32>().ok())
                && path(&users, &format!("{n}/config/localconfig.vdf"))?.is_file()
            {
                candidates.push(n)
            }
        }
    }
    let [user] = candidates[..] else {
        return Err(Error::Invalid);
    };
    let file = path(&users, &format!("{user}/config/localconfig.vdf"))?;
    let backup = path(&users, &format!("{user}/config/localconfig.vdf.backup"))?;
    let data = read(&file, 16 << 20)?;
    let text = std::str::from_utf8(&data).map_err(|_| Error::Invalid)?;
    let newline = if text.contains("\r\n") { "\r\n" } else { "\n" };
    let mut lines: Vec<_> = text
        .trim_start_matches('\u{feff}')
        .split('\n')
        .map(|line| line.trim_end_matches('\r').to_owned())
        .collect();
    platform::launch_options(&mut lines, id, &format!("\"{}\" %command%", exe.display()))?;
    let mut updated = lines.join(newline);
    if text.starts_with('\u{feff}') {
        updated.insert(0, '\u{feff}')
    }
    check(token)?;
    write(&backup, &data)?;
    if read(&file, 16 << 20)? != data {
        return Err(Error::Modified);
    }
    write(&file, updated.as_bytes())
}

pub fn run(
    profile: &MigrationProfile,
    package: &Package,
    token: &CancellationToken,
    progress: impl Fn(u8),
    permission: impl FnOnce() -> Result<()>,
    choose: impl FnOnce(&Path) -> Result<PathBuf>,
) -> Report {
    let mut changed = false;
    let execute = || -> Result<()> {
        check(token)?;
        let root = profile.root();
        let id = package.data.effective_target_app_id() as u32;
        progress(2);
        permission()?;
        check(token)?;
        let game = match platform::installed_folder(profile, id)? {
            Some(dir) => dir,
            None => {
                let base = path(root, "steam-fixture/selected")?;
                let selected = choose(&base)?;
                check(token)?;
                let relative = selected.strip_prefix(&base).map_err(|_| Error::Invalid)?;
                let chosen = path(
                    &base,
                    &relative.to_str().ok_or(Error::Invalid)?.replace('\\', "/"),
                )?;
                if !chosen.is_dir() || relative.as_os_str().is_empty() {
                    return Err(Error::NotInstalled);
                }
                chosen
            }
        };
        let _lease = Lease::acquire(root, token, Duration::ZERO)?;
        transaction::recover(root)?;
        progress(5);
        let work = tempfile::tempdir_in(path(root, "temp")?)?;
        let files = acquire_files(root, package, work.path(), token, &progress)?;
        progress(67);
        archive::unpack(&files, &game, Mode::Validate, id, &package.password, token)?;
        progress(69);
        let mut steam = platform::Fixture(root);
        let was_running = steam.running()?;
        platform::coordinate(&mut steam, false, token, Duration::from_secs(30), || {
            progress(70);
            check(token)?;
            changed = true;
            platform::retry_locked(token, Duration::from_secs(10), || {
                archive::unpack(&files, &game, Mode::Direct, id, &package.password, token)
                    .map(|_| ())
            })?;
            progress(92);
            check(token)?;
            let hint = package.data.exe_hint.as_deref().unwrap_or_default();
            if platform::shortcut(package.data.use_shortcut, hint) {
                platform::retry_locked(token, Duration::from_secs(10), || {
                    finalize(root, &game, id, hint, token)
                })?;
            }
            Ok(())
        })?;
        if !was_running {
            steam.request_start(false)?;
        }
        progress(100);
        Ok(())
    };
    let outcome = match execute() {
        Ok(()) => Outcome::Applied,
        Err(Error::Cancelled) => Outcome::Cancelled,
        Err(Error::Declined) => Outcome::Declined,
        Err(Error::NotInstalled) => Outcome::Missing,
        Err(Error::Busy) => Outcome::Busy,
        Err(_) => Outcome::Failed,
    };
    Report {
        outcome,
        game_files_may_have_changed: changed,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    fn no_folder(_: &Path) -> Result<PathBuf> {
        Err(Error::NotInstalled)
    }
    fn setup() -> (tempfile::TempDir, MigrationProfile, Package) {
        let (tmp, p) = super::super::tests::profile();
        let entry = FixEntry {
            app_id: 4435490,
            target_app_id: Some(1938090),
            ..Default::default()
        };
        let package=Package::parse(&entry,&json!({"use_shortcut":true,"exe_hint":"launcher.exe",
            "files":[{"part":1,"filename":"demo.zip","gdrive_url":"https://fixture.test/demo.zip"}]})).unwrap();
        (tmp, p, package)
    }
    fn create_fixture(p: &MigrationProfile) -> PathBuf {
        let steam = p.root().join("steam-fixture");
        let game = steam.join("steamapps/common/mock");
        fs::create_dir_all(&game).unwrap();
        fs::write(
            steam.join("steamapps/appmanifest_1938090.acf"),
            "\"appid\" \"1938090\"\n\"installdir\" \"mock\"",
        )
        .unwrap();
        let folder = p.root().join("plugin-fixture/bypass/4435490");
        fs::create_dir_all(&folder).unwrap();
        let mut zip = zip::ZipWriter::new(fs::File::create_new(folder.join("demo.zip")).unwrap());
        zip.start_file("bin/launcher.exe", zip::write::SimpleFileOptions::default())
            .unwrap();
        zip.write_all(b"inert").unwrap();
        zip.finish().unwrap();
        fs::write(steam.join("running"), "normal").unwrap();
        game
    }
    #[test]
    fn folder_outside_profile_and_invalid_hint_are_rejected() {
        let (tmp, p, mut package) = setup();
        let token = CancellationToken::new();
        let denied = run(
            &p,
            &package,
            &token,
            |_| {},
            || Ok(()),
            |_| Ok(tmp.path().to_owned()),
        );
        assert_eq!(denied.outcome, Outcome::Failed);
        assert!(!denied.game_files_may_have_changed);
        let game = create_fixture(&p);
        package.data.exe_hint = Some("../x.exe".into());
        let failed = run(&p, &package, &token, |_| {}, || Ok(()), no_folder);
        assert_eq!(failed.outcome, Outcome::Failed);
        assert!(failed.game_files_may_have_changed);
        assert!(game.join("bin/launcher.exe").exists());
        assert!(p.root().join("steam-fixture/running").exists());
        package.data.target_app_id = None;
        package.data.use_shortcut = false;
        let selected = p.root().join("steam-fixture/selected/demo");
        fs::create_dir_all(&selected).unwrap();
        let done = run(
            &p,
            &package,
            &token,
            |_| {},
            || Ok(()),
            |_| Ok(selected.clone()),
        );
        assert_eq!(done.outcome, Outcome::Applied);
        assert!(selected.join("bin/launcher.exe").exists());
    }
    #[test]
    fn decline_folder_and_busy_precede_any_input() {
        let (_tmp, profile, package) = setup();
        let token = CancellationToken::new();
        let denied = run(
            &profile,
            &package,
            &token,
            |_| {},
            || Err(Error::Declined),
            |_| panic!("folder before permission"),
        );
        assert_eq!(denied.outcome, Outcome::Declined);
        assert!(!denied.game_files_may_have_changed);
        let missing = run(&profile, &package, &token, |_| {}, || Ok(()), no_folder);
        assert_eq!(missing.outcome, Outcome::Missing);
        let cancelled = run(
            &profile,
            &package,
            &token,
            |_| {},
            || Ok(()),
            |_| Err(Error::Cancelled),
        );
        assert_eq!(cancelled.outcome, Outcome::Cancelled);
        assert!(!cancelled.game_files_may_have_changed);
        let game = create_fixture(&profile);
        let _lease = Lease::acquire(profile.root(), &token, Duration::ZERO).unwrap();
        let busy = run(&profile, &package, &token, |_| {}, || Ok(()), no_folder);
        assert_eq!(busy.outcome, Outcome::Busy);
        assert!(!game.join("bin").exists());
    }
    #[test]
    fn mapped_vdf_preserves_display_and_cancel_is_partial() {
        let (_tmp, p, package) = setup();
        let game = create_fixture(&p);
        let steam = p.root().join("steam-fixture");
        let folder = steam.join("userdata/42/config");
        fs::create_dir_all(&folder).unwrap();
        let original = "\"UserLocalConfigStore\"\n{\n\"Software\"\n{\n\"Valve\"\n{\n\"Steam\"\n{\n\"apps\"\n{\n\"4435490\"\n{\n\"LaunchOptions\"\t\t\"unchanged\"\n}\n}\n}\n}\n}\n}\n";
        let config = folder.join("localconfig.vdf");
        fs::write(&config, original).unwrap();
        let token = CancellationToken::new();
        let cancelled = run(
            &p,
            &package,
            &token,
            |percent| {
                if percent == 70 {
                    assert!(!steam.join("running").exists())
                }
                if percent == 92 {
                    token.cancel()
                }
            },
            || Ok(()),
            no_folder,
        );
        assert_eq!(cancelled.outcome, Outcome::Cancelled);
        assert!(cancelled.game_files_may_have_changed);
        assert_eq!(fs::read(game.join("bin/launcher.exe")).unwrap(), b"inert");
        assert!(steam.join("running").exists());
        assert_eq!(fs::read_to_string(&config).unwrap(), original);
        let done = run(
            &p,
            &package,
            &CancellationToken::new(),
            |_| {},
            || Ok(()),
            no_folder,
        );
        assert_eq!(done.outcome, Outcome::Applied);
        let updated = fs::read_to_string(config).unwrap();
        assert!(
            updated.contains("\"1938090\"")
                && updated.contains("unchanged")
                && updated.contains("%command%")
        );
        assert_eq!(
            fs::read_to_string(folder.join("localconfig.vdf.backup")).unwrap(),
            original
        );
    }
    #[test]
    fn multipart_in_order_and_missing_archive_preserves_game() {
        let (_tmp, p, mut package) = setup();
        let game = create_fixture(&p);
        let input = p.root().join("plugin-fixture/bypass/4435490");
        let data = json!({"password":"nexaplay-fixture","files":[
            {"part":2,"filename":"fixture.part2.rar","gdrive_url":"https://fixture.test/2"},
            {"part":1,"filename":"fixture.part1.rar","gdrive_url":"https://fixture.test/1"}]});
        package = Package::parse(&package.data, &data).unwrap();
        assert_eq!(package.data.files[0].part, 1);
        let corpus =
            Path::new(env!("CARGO_MANIFEST_DIR")).join("../../NexaPlay.SelfCheck/Fixtures/Bypass");
        for name in ["fixture.part1.rar", "fixture.part2.rar"] {
            fs::copy(corpus.join(name), input.join(name)).unwrap();
            let result = run(
                &p,
                &package,
                &CancellationToken::new(),
                |_| {},
                || Ok(()),
                no_folder,
            );
            if name.contains("part1") {
                assert_eq!(result.outcome, Outcome::Failed);
                assert!(!result.game_files_may_have_changed);
                assert!(fs::read_dir(&game).unwrap().next().is_none());
            } else {
                assert_eq!(result.outcome, Outcome::Applied);
                assert_eq!(
                    fs::read(game.join("fixture.txt")).unwrap(),
                    fs::read(corpus.join("fixture.txt")).unwrap()
                );
            }
        }
    }
}
