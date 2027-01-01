use super::*;
use fs::File;
use io::{Read, Seek, SeekFrom, Write};
use regex::Regex;
use std::sync::LazyLock;

const EXPANDED: u64 = 4 << 30;
static PART: LazyLock<Regex> = LazyLock::new(|| {
    Regex::new(r"^(.*?)(?:\.part([0-9]+)\.rar|\.r([0-9]{2})|\.(7z|zip)\.([0-9]{3}))$").unwrap()
});
static PLACEHOLDER: LazyLock<regex::bytes::Regex> =
    LazyLock::new(|| regex::bytes::Regex::new("(?i-u)<appid>").unwrap());

fn groups(files: &[PathBuf]) -> Result<BTreeMap<String, Vec<PathBuf>>> {
    let mut groups = BTreeMap::<String, BTreeMap<u32, PathBuf>>::new();
    for file in files {
        let name = file
            .file_name()
            .and_then(|v| v.to_str())
            .ok_or(Error::Invalid)?
            .to_ascii_lowercase();
        let (key, number) = if let Some(m) = PART.captures(&name) {
            let number = m
                .get(2)
                .or(m.get(3))
                .or(m.get(5))
                .ok_or(Error::Invalid)?
                .as_str()
                .parse::<u32>()
                .map_err(|_| Error::Invalid)?;
            let key = format!("{}.{}", &m[1], m.get(4).map_or("rar", |s| s.as_str()));
            let index = if m.get(3).is_some() {
                number + 1
            } else {
                number.checked_sub(1).ok_or(Error::Invalid)?
            };
            (key, index)
        } else {
            (name, 0)
        };
        if groups
            .entry(key)
            .or_default()
            .insert(number, file.clone())
            .is_some()
        {
            return Err(Error::Invalid);
        }
    }
    groups
        .into_iter()
        .map(|(key, parts)| {
            if !parts.keys().copied().eq(0..parts.len() as u32) {
                return Err(Error::Invalid);
            }
            Ok((key, parts.into_values().collect()))
        })
        .collect()
}
struct Stage<'a> {
    root: &'a Path,
    token: &'a CancellationToken,
    names: BTreeMap<String, String>,
    remaining: u64,
    prefix: String,
    mode: Mode,
    expanded_limit: u64,
}
struct Output<'a> {
    file: &'a mut dyn Write,
    remaining: u64,
    token: &'a CancellationToken,
}
impl Write for Output<'_> {
    fn write(&mut self, buf: &[u8]) -> io::Result<usize> {
        if self.token.is_cancelled() || buf.len() as u64 > self.remaining {
            return Err(io::Error::other("output refused"));
        }
        let n = self.file.write(buf)?;
        self.remaining -= n as u64;
        Ok(n)
    }
    fn flush(&mut self) -> io::Result<()> {
        self.file.flush()
    }
}
impl Stage<'_> {
    fn write(
        &mut self,
        name: &str,
        size: u64,
        dir: bool,
        strip: bool,
        copy: impl FnOnce(&mut Output) -> Result<()>,
    ) -> Result<()> {
        check(self.token)?;
        let normalized = name.replace('\\', "/");
        if dir {
            payload(self.root, normalized.trim_end_matches('/'))?;
            return Ok(());
        }
        let relative = if strip {
            normalized
                .strip_prefix(&self.prefix)
                .ok_or(Error::Invalid)?
        } else {
            &normalized
        };
        let dest = payload(self.root, relative)?;
        if size > self.remaining
            || self.names.len() >= MAX_FILES
            || self
                .names
                .insert(relative.to_uppercase(), relative.into())
                .is_some()
        {
            return Err(Error::Invalid);
        }
        let parent = dest.parent().ok_or(Error::Invalid)?;
        if dest.try_exists()? && !dest.is_file() {
            return Err(Error::Invalid);
        }
        if self.mode != Mode::Validate {
            fs::create_dir_all(parent)?;
        }
        let mut temporary = None;
        let mut fresh;
        let mut sink = io::sink();
        let writer: &mut dyn Write = match self.mode {
            Mode::Validate => &mut sink,
            Mode::Stage => {
                fresh = File::create_new(&dest)?;
                &mut fresh
            }
            Mode::Direct => temporary.insert(tempfile::NamedTempFile::new_in(parent)?),
        };
        let mut output = Output {
            file: writer,
            remaining: size,
            token: self.token,
        };
        let result = copy(&mut output);
        check(self.token)?;
        result?;
        if output.remaining != 0 {
            return Err(Error::Invalid);
        }
        if let Some(temp) = temporary {
            temp.persist(dest).map_err(|e| e.error)?;
        }
        self.remaining -= size;
        Ok(())
    }
    fn strip(&self, name: &str) -> bool {
        name.replace('\\', "/").starts_with(&self.prefix)
    }
    fn rar(&mut self, parts: &[PathBuf], password: &str) -> Result<()> {
        let mut limits = unrar_rs::Limits::default().with_max_allocated_dict_size(256 << 20);
        limits.max_header_metadata = 32 << 20;
        limits.max_unpacked_size = self.expanded_limit;
        let mut archive =
            unrar_rs::RarArchive::open_with_limits(File::open(&parts[0])?, Some(password), limits)
                .map_err(|_| Error::Invalid)?;
        for (index, file) in parts.iter().enumerate().skip(1) {
            check(self.token)?;
            if !archive.more_volumes() {
                return Err(Error::Invalid);
            }
            archive
                .add_volume(index, Box::new(File::open(file)?))
                .map_err(|_| Error::Invalid)?;
        }
        if archive.len() > MAX_FILES || archive.more_volumes() {
            return Err(Error::Invalid);
        }
        let entries: Vec<_> = archive.entries().collect();
        let strip = entries
            .iter()
            .all(|e| e.is_directory || self.strip(&e.raw_name));
        for (index, e) in entries.iter().enumerate() {
            if e.is_symlink
                || e.is_hardlink
                || e.is_file_copy
                || e.link_target.is_some()
                || (e.host_os == unrar_rs::HostOs::Windows && e.attributes.0 & 0x400 != 0)
                || archive
                    .member_redirection(index)
                    .map_err(|_| Error::Invalid)?
                    .is_some()
            {
                return Err(Error::Invalid);
            }
            self.write(
                &e.raw_name,
                e.unpacked_size.ok_or(Error::Invalid)?,
                e.is_directory,
                strip,
                |out| {
                    archive
                        .by_index(index)
                        .and_then(|entry| entry.copy_to(out))
                        .map_err(|_| Error::Invalid)?;
                    Ok(())
                },
            )?;
        }
        Ok(())
    }
    fn seven(&mut self, input: File, password: &str) -> Result<()> {
        let mut archive =
            sevenz_rust2::ArchiveReader::new_with_memory_limit(input, password.into(), 256 << 10)
                .map_err(|_| Error::Invalid)?;
        let files = &archive.archive().files;
        if files.len() > MAX_FILES {
            return Err(Error::Invalid);
        }
        let strip = files.iter().all(|e| e.is_directory || self.strip(&e.name));
        let result = archive.for_each_entries(|e, reader| {
            if e.is_anti_item
                || e.windows_attributes & 0x400 != 0
                || (e.windows_attributes >> 16) & 0xf000 == 0xa000
            {
                return Err(sevenz_rust2::Error::Other("link".into()));
            }
            self.write(&e.name, e.size, e.is_directory, strip, |out| {
                io::copy(reader, out)?;
                Ok(())
            })
            .map_err(|_| sevenz_rust2::Error::Other("invalid entry".into()))?;
            Ok(true)
        });
        check(self.token)?;
        result.map_err(|_| Error::Invalid)
    }
    fn zip(&mut self, mut input: File, password: &str) -> Result<()> {
        let mut archive = zip::ZipArchive::new(input.try_clone()?).map_err(|_| Error::Invalid)?;
        if archive.len() > MAX_FILES {
            return Err(Error::Invalid);
        }
        // ZipArchive coalesces exact duplicate names. Require one directory record per entry.
        let mut offset = archive.central_directory_start();
        let mut strip = true;
        for index in 0..archive.len() {
            let e = archive.by_index_raw(index).map_err(|_| Error::Invalid)?;
            if e.central_header_start() != offset || e.is_symlink() {
                return Err(Error::Invalid);
            }
            if !e.is_dir() && !self.strip(e.name()) {
                strip = false
            }
            let mut header = [0; 46];
            input.seek(SeekFrom::Start(offset))?;
            input.read_exact(&mut header)?;
            if header[39] & 4 != 0 {
                return Err(Error::Invalid);
            }
            offset += 46
                + header[28..34]
                    .as_chunks::<2>()
                    .0
                    .iter()
                    .map(|p| u16::from_le_bytes(*p) as u64)
                    .sum::<u64>();
        }
        input.seek(SeekFrom::Start(offset))?;
        let mut end = [0; 4];
        input.read_exact(&mut end)?;
        if end == *b"PK\x01\x02" {
            return Err(Error::Invalid);
        }
        for i in 0..archive.len() {
            let mut e = archive
                .by_index_decrypt(i, password.as_bytes())
                .map_err(|_| Error::Invalid)?;
            let name = e.name().to_owned();
            self.write(&name, e.size(), e.is_dir(), strip, |out| {
                io::copy(&mut e, out).map_err(|_| Error::Invalid)?;
                Ok(())
            })?;
        }
        Ok(())
    }
}
fn join_parts(parts: &[PathBuf], token: &CancellationToken) -> Result<File> {
    if parts.len() == 1 {
        return Ok(File::open(&parts[0])?);
    }
    let mut file = tempfile::tempfile_in(parts[0].parent().ok_or(Error::Invalid)?)?;
    let mut buf = [0; 65536];
    for part in parts {
        let mut source = File::open(part)?;
        loop {
            check(token)?;
            let n = source.read(&mut buf)?;
            if n == 0 {
                break;
            }
            file.write_all(&buf[..n])?;
        }
    }
    file.rewind()?;
    Ok(file)
}
pub(super) fn extract(
    files: &[PathBuf],
    root: &Path,
    id: u32,
    password: &str,
    token: &CancellationToken,
) -> Result<Vec<String>> {
    fs::create_dir(root)?;
    let names = unpack(files, root, Mode::Stage, id, password, token)?;
    for name in &names {
        check(token)?;
        if name
            .rsplit('/')
            .next()
            .is_some_and(|s| s.eq_ignore_ascii_case("unsteam.ini"))
        {
            let target = payload(root, name)?;
            let bytes = read(&target, 4 << 20)?;
            let patched = PLACEHOLDER.replace_all(&bytes, id.to_string().as_bytes());
            if patched != bytes {
                fs::write(target, patched)?
            }
        }
    }
    Ok(names)
}
#[derive(PartialEq, Clone, Copy)]
pub(in crate::operations) enum Mode {
    Stage,
    Validate,
    Direct,
}
pub(in crate::operations) fn unpack(
    files: &[PathBuf],
    root: &Path,
    mode: Mode,
    id: u32,
    password: &str,
    token: &CancellationToken,
) -> Result<Vec<String>> {
    let expanded_limit = if mode == Mode::Stage {
        EXPANDED
    } else {
        16 << 30
    };
    let mut stage = Stage {
        root,
        token,
        names: BTreeMap::new(),
        remaining: expanded_limit,
        expanded_limit,
        mode,
        prefix: if mode == Mode::Stage {
            format!("{id}/")
        } else {
            String::new()
        },
    };
    for (_, parts) in groups(files)? {
        check(token)?;
        let before = stage.names.len();
        let mut signature = [0; 4];
        File::open(&parts[0])?.read_exact(&mut signature)?;
        match &signature {
            b"Rar!" => stage.rar(&parts, password)?,
            b"7z\xbc\xaf" => stage.seven(join_parts(&parts, token)?, password)?,
            b"PK\x03\x04" => stage.zip(join_parts(&parts, token)?, password)?,
            _ => return Err(Error::Invalid),
        }
        if stage.names.len() == before {
            return Err(Error::Invalid);
        }
    }
    Ok(stage.names.into_values().collect())
}
