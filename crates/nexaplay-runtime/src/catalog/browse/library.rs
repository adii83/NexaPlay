use super::*;
use std::io::ErrorKind;

pub(super) struct Library {
    members: Vec<i32>,
    pub installed: HashSet<i32>,
    pub applied: HashSet<i32>,
}

// Follow only the fixed directories of the isolated adapters, never a reparse point.
fn safe(meta: &fs::Metadata) -> bool {
    #[cfg(windows)]
    if std::os::windows::fs::MetadataExt::file_attributes(meta) & 0x400 != 0 {
        return false;
    }
    !meta.file_type().is_symlink()
}
fn scan_dir(root: &Path, relative: &str, mut visit: impl FnMut(&str, fs::Metadata)) -> Result<()> {
    let mut dir = root.to_path_buf();
    for segment in relative.split('/') {
        dir.push(segment);
        match fs::symlink_metadata(&dir) {
            Ok(meta) if safe(&meta) && meta.is_dir() => (),
            Err(e) if e.kind() == ErrorKind::NotFound => return Ok(()),
            _ => return Err(CatalogError::Io),
        }
    }
    for file in fs::read_dir(dir).map_err(|_| CatalogError::Io)? {
        let file = file.map_err(|_| CatalogError::Io)?;
        let meta = file.metadata().map_err(|_| CatalogError::Io)?;
        if safe(&meta)
            && meta.is_file()
            && let Some(name) = file.file_name().to_str()
        {
            visit(&name.to_ascii_lowercase(), meta);
        }
    }
    Ok(())
}
fn app(value: &str) -> Option<i32> {
    (value.len() <= 10 && value.bytes().all(|b| b.is_ascii_digit()))
        .then(|| value.parse().ok())
        .flatten()
        .filter(|id| *id > 0)
}

impl Library {
    pub fn scan(root: &Path) -> Result<Self> {
        let mut files = vec![];
        let mut installed = HashSet::new();
        for base in ["steam-fixture", "plugin-fixture/suspended-lua"] {
            for folder in ["stplug-in", "lua"] {
                scan_dir(root, &format!("{base}/config/{folder}"), |name, meta| {
                    let lua = name.strip_suffix(".lua");
                    if let Some(id) = lua
                        .or_else(|| name.strip_suffix(".lua.disabled"))
                        .and_then(app)
                    {
                        installed.insert(id);
                        if lua.is_some() {
                            files.push((meta.modified().ok(), meta.created().ok(), id))
                        }
                    }
                })?;
            }
        }
        files.sort_by(|a, b| b.cmp(a));
        let mut seen = HashSet::new();
        let members = files
            .into_iter()
            .map(|(_, _, id)| id)
            .filter(|id| seen.insert(*id))
            .collect();
        let mut applied = HashSet::new();
        scan_dir(root, "steam-fixture/applied", |name, _| {
            if let Some(id) = name.strip_suffix(".flag").and_then(app) {
                applied.insert(id);
            }
        })?;
        Ok(Self {
            members,
            installed,
            applied,
        })
    }
    pub fn list(&self, store: &CatalogStore, search: &str, page: u32) -> Result<Value> {
        let local = store
            .lookup(&self.members)?
            .into_iter()
            .map(|v| (v.app_id, v))
            .collect::<HashMap<_, _>>();
        let term = normalize(Some(search));
        let filtered = self
            .members
            .iter()
            .copied()
            .filter(|id| {
                if let Ok(n) = search.trim().parse::<i32>() {
                    return *id == n;
                }
                let fallback = format!("App {id}");
                normalize(Some(local.get(id).map_or(&fallback, |c| &c.name))).contains(&term)
            })
            .collect::<Vec<_>>();
        let (page, pages, ids) = paginate(&filtered, page, 10);
        let items = ids
            .iter()
            .map(|id| {
                let mut row = basic(*id, local.get(id));
                row["applied"] = json!(self.applied.contains(id));
                row
            })
            .collect::<Vec<_>>();
        Ok(
            json!({"items":items,"total":filtered.len(),"page":page,"pages":pages,
            "fixed":self.members.iter().filter(|id|self.applied.contains(id)).count()}),
        )
    }
}
