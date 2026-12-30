//! Standalone acceptance process. This probe can launch only a byte-identical copy of itself.
#[cfg(windows)]
#[path = "../src/handoff.rs"]
mod handoff;
#[cfg(windows)]
fn main() -> std::io::Result<()> {
    use std::{
        env, fs,
        io::{self, Read},
    };
    let exe = env::current_exe()?;
    if exe.file_name().is_some_and(|name| name == "setup.exe") {
        return fs::write(exe.with_file_name("dummy-result"), b"ok");
    }
    let pid = env::args()
        .nth(1)
        .and_then(|p| p.parse().ok())
        .ok_or(io::ErrorKind::InvalidInput)?;
    let mut child = handoff::after_exit(pid, &env::current_dir()?, io::stdout(), |file| {
        let bytes = fs::read(&exe)?;
        let mut data = vec![];
        file.take(bytes.len() as u64 + 1).read_to_end(&mut data)?;
        if bytes != data {
            return Err(io::ErrorKind::InvalidData.into());
        }
        Ok(())
    })?;
    if !child.wait()?.success() {
        return Err(io::Error::other("dummy failed"));
    }
    Ok(())
}
#[cfg(not(windows))]
fn main() {}
