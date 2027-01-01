//! Keep native handles owned for the entire handshake, including the wait for exit.
use std::{
    ffi::OsString,
    io,
    mem::size_of,
    os::windows::{
        ffi::{OsStrExt, OsStringExt},
        io::{AsRawHandle, FromRawHandle, OwnedHandle},
    },
    ptr::null_mut,
};
use windows_sys::Win32::{
    Foundation::{FILETIME, HANDLE, WAIT_OBJECT_0, WAIT_TIMEOUT},
    Security::*,
    System::{Pipes::*, Threading::*},
    UI::Shell::*,
};

fn success(value: i32) -> io::Result<()> {
    if value == 0 {
        Err(io::Error::last_os_error())
    } else {
        Ok(())
    }
}
fn require(ok: bool) -> io::Result<()> {
    if ok {
        Ok(())
    } else {
        Err(io::ErrorKind::PermissionDenied.into())
    }
}

pub fn launch(args: &str) -> io::Result<OwnedHandle> {
    let exe: Vec<_> = std::env::current_exe()?
        .as_os_str()
        .encode_wide()
        .chain([0])
        .collect();
    let args: Vec<_> = args.encode_utf16().chain([0]).collect();
    let mut info = SHELLEXECUTEINFOW {
        cbSize: size_of::<SHELLEXECUTEINFOW>() as u32,
        fMask: SEE_MASK_NOCLOSEPROCESS | SEE_MASK_NOASYNC | SEE_MASK_FLAG_NO_UI,
        lpFile: exe.as_ptr(),
        lpVerb: windows_sys::w!("runas"),
        lpParameters: args.as_ptr(),
        ..Default::default()
    };
    // SAFETY: NUL-terminated buffers outlive the synchronous shell call. NOCLOSEPROCESS
    // hands us ownership of the process handle on success. UAC cancellation is 1223.
    unsafe {
        success(ShellExecuteExW(&mut info))?;
        require(!info.hProcess.is_null())?;
        Ok(OwnedHandle::from_raw_handle(info.hProcess))
    }
}

fn token(process: HANDLE) -> io::Result<OwnedHandle> {
    let mut t = null_mut();
    // SAFETY: OpenProcessToken initializes a caller-owned handle on success.
    unsafe {
        success(OpenProcessToken(process, TOKEN_QUERY, &mut t))?;
        Ok(OwnedHandle::from_raw_handle(t))
    }
}
fn elevation(t: &OwnedHandle) -> io::Result<bool> {
    let mut value = TOKEN_ELEVATION::default();
    // SAFETY: the output buffer matches TokenElevation.
    unsafe {
        success(GetTokenInformation(
            t.as_raw_handle(),
            TokenElevation,
            (&raw mut value).cast(),
            size_of::<TOKEN_ELEVATION>() as u32,
            &mut 0,
        ))?;
    }
    Ok(value.TokenIsElevated != 0)
}
pub fn elevated() -> io::Result<bool> {
    // SAFETY: GetCurrentProcess returns a borrowed pseudo-handle.
    elevation(&token(unsafe { GetCurrentProcess() })?)
}
fn user(t: &OwnedHandle, storage: &mut [usize; 32]) -> io::Result<PSID> {
    // SAFETY: pointer-aligned space for TOKEN_USER and SECURITY_MAX_SID_SIZE.
    // The returned SID is only used while the caller keeps storage alive.
    unsafe {
        success(GetTokenInformation(
            t.as_raw_handle(),
            TokenUser,
            storage.as_mut_ptr().cast(),
            std::mem::size_of_val(storage) as u32,
            &mut 0,
        ))?;
        Ok((*storage.as_ptr().cast::<TOKEN_USER>()).User.Sid)
    }
}
fn started(p: HANDLE) -> io::Result<u64> {
    let mut time = FILETIME::default();
    // SAFETY: all four outputs are independent initialized FILETIMEs.
    unsafe {
        success(GetProcessTimes(
            p,
            &mut time,
            &mut FILETIME::default(),
            &mut FILETIME::default(),
            &mut FILETIME::default(),
        ))?;
    }
    Ok((time.dwHighDateTime as u64) << 32 | time.dwLowDateTime as u64)
}
pub fn birth() -> io::Result<u64> {
    // SAFETY: pseudo-handle valid throughout this call.
    started(unsafe { GetCurrentProcess() })
}

pub fn parent(pipe: &impl AsRawHandle, pid: u32, birth: u64) -> io::Result<OwnedHandle> {
    let mut server = 0;
    let mut path = vec![0u16; 32768];
    let mut len = path.len() as u32;
    // SAFETY: pipe remains open, OpenProcess returns an owned handle, and len
    // is the UTF-16 capacity of the writable image name buffer.
    let process = unsafe {
        success(GetNamedPipeServerProcessId(
            pipe.as_raw_handle(),
            &mut server,
        ))?;
        require(server == pid && pid != std::process::id())?;
        let p = OpenProcess(
            PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SYNCHRONIZE,
            0,
            pid,
        );
        if p.is_null() {
            return Err(io::Error::last_os_error());
        }
        let owned = OwnedHandle::from_raw_handle(p);
        require(started(p)? == birth)?;
        success(QueryFullProcessImageNameW(
            p,
            0,
            path.as_mut_ptr(),
            &mut len,
        ))?;
        owned
    };
    require(OsString::from_wide(&path[..len as usize]) == std::env::current_exe()?.as_os_str())?;
    let parent = token(process.as_raw_handle())?;
    let (mut a, mut b) = ([0; 32], [0; 32]);
    // SAFETY: SID buffers are distinct and live through EqualSid.
    unsafe {
        let current = token(GetCurrentProcess())?;
        require(
            !elevation(&parent)? && EqualSid(user(&current, &mut a)?, user(&parent, &mut b)?) != 0,
        )?;
    }
    require(!exited(&process)?)?;
    Ok(process)
}
pub fn client(pipe: &impl AsRawHandle, launched: &OwnedHandle) -> io::Result<()> {
    let mut pid = 0;
    // SAFETY: both handles are live and owned throughout the comparison.
    unsafe {
        success(GetNamedPipeClientProcessId(pipe.as_raw_handle(), &mut pid))?;
        require(pid != 0 && pid == GetProcessId(launched.as_raw_handle()) && !exited(launched)?)
    }
}
pub fn exited(process: &OwnedHandle) -> io::Result<bool> {
    // SAFETY: borrowed process handle has SYNCHRONIZE rights.
    match unsafe { WaitForSingleObject(process.as_raw_handle(), 0) } {
        WAIT_TIMEOUT => Ok(false),
        WAIT_OBJECT_0 => Ok(true),
        _ => Err(io::Error::last_os_error()),
    }
}
pub fn exit_code(process: &OwnedHandle) -> io::Result<u32> {
    let mut code = 0;
    // SAFETY: output pointer is valid for this query.
    unsafe {
        success(GetExitCodeProcess(process.as_raw_handle(), &mut code))?;
    }
    Ok(code)
}
