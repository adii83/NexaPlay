use std::path::{Path, PathBuf};

pub fn store_directory(root: &Path, standard: bool) -> PathBuf {
    if standard {
        root.join("development-licenses").join("standard")
    } else {
        root.to_owned()
    }
}
