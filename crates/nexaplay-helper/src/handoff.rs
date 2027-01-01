//! Unprivileged update protocol. Bind the process handle before acknowledging,
//! keep the file locked against replacement until CreateProcess has returned.
use std::{
    fs::{File, OpenOptions},
    io::{self, Write},
    os::windows::{
        fs::OpenOptionsExt,
        io::{AsRawHandle, FromRawHandle, OwnedHandle},
    },
    path::Path,
    process::{Child, Command},
};
use windows_sys::Win32::{
    Foundation::{WAIT_OBJECT_0, WAIT_TIMEOUT},
    System::Threading::{OpenProcess, PROCESS_SYNCHRONIZE, WaitForSingleObject},
};

pub fn after_exit(
    pid: u32,
    folder: &Path,
    mut ready: impl Write,
    verify: impl FnOnce(&mut File) -> io::Result<()>,
) -> io::Result<Child> {
    if pid == 0
        || pid == std::process::id()
        || !folder.is_absolute()
        || !folder.symlink_metadata()?.is_dir()
    {
        return Err(io::ErrorKind::InvalidInput.into());
    }
    let path = folder.join("setup.exe");
    if !path.symlink_metadata()?.is_file() {
        return Err(io::ErrorKind::InvalidInput.into());
    }
    // SAFETY: OpenProcess returns a new handle on success. No other process access is requested.
    let parent = unsafe {
        let p = OpenProcess(PROCESS_SYNCHRONIZE, 0, pid);
        if p.is_null() {
            return Err(io::Error::last_os_error());
        }
        OwnedHandle::from_raw_handle(p)
    };
    let mut file = OpenOptions::new().read(true).share_mode(1).open(&path)?;
    verify(&mut file)?;
    ready.write_all(b"ready\n")?;
    ready.flush()?;
    // SAFETY: parent is alive as an owned handle throughout the bounded wait.
    match unsafe { WaitForSingleObject(parent.as_raw_handle(), 600_000) } {
        WAIT_OBJECT_0 => Command::new(&path).current_dir(folder).spawn(),
        WAIT_TIMEOUT => Err(io::ErrorKind::TimedOut.into()),
        _ => Err(io::Error::last_os_error()),
    }
}
