use super::*;
use std::{
    fs,
    io::{Read, Write},
    time::Duration,
};
use tokio::{sync::oneshot, time::timeout};

fn executor(queue: usize) -> Executor {
    Executor::new(Handle::current(), NonZeroUsize::new(1).unwrap(), queue)
}

#[tokio::test]
async fn late_completion_and_buffered_progress_cannot_update_another_page() {
    let pool = executor(2);
    let mut page = Page::default();
    let mut old = pool
        .start(&mut page, |ctx| async move {
            ctx.blocking(Work::Scan, |worker| {
                for i in 0..1000 {
                    worker.progress(i)?;
                }
                Ok(42)
            })
            .await
        })
        .unwrap();
    let old_id = old.id();
    let progress = old.progress().await.unwrap();
    let finished = timeout(Duration::from_secs(5), old.finish()).await.unwrap();
    assert_eq!(finished.value, Ok(42));
    let current = pool.start(&mut page, |_| async { Ok(99) }).unwrap();
    assert_ne!(old_id, current.id());
    assert!(!page.cancel(old_id));
    assert!(page.accept(progress).is_none());
    assert!(page.accept(finished).is_none());
    let other = Page::default();
    let result = current.finish().await;
    assert!(other.active.is_none());
    assert_eq!(page.accept(result), Some(Ok(99)));
    let another = pool.start(&mut page, |_| async { Ok(7) }).unwrap();
    assert!(other.accept(another.finish().await).is_none());
}

#[tokio::test]
async fn bounded_queue_cancels_before_dispatch_and_inside_worker() {
    let pool = executor(1);
    let mut first = Page::default();
    let mut second = Page::default();
    let (started, ready) = oneshot::channel();
    let (release, wait) = std::sync::mpsc::channel();
    let (observed, check) = oneshot::channel();
    let running = pool
        .start(&mut first, |ctx| async move {
            ctx.blocking(Work::Hash, move |worker| {
                started.send(()).unwrap();
                wait.recv_timeout(Duration::from_secs(5)).unwrap();
                let result = worker.check();
                observed.send(result).unwrap();
                result
            })
            .await
        })
        .unwrap();
    ready.await.unwrap();
    let (queued, waiting) = oneshot::channel();
    let pending = pool
        .clone()
        .start(&mut second, |ctx| async move {
            queued.send(()).unwrap();
            ctx.blocking(Work::Sqlite, |_| -> Outcome<()> {
                panic!("cancelled before dispatch")
            })
            .await
        })
        .unwrap();
    waiting.await.unwrap();
    assert!(matches!(
        pool.start(&mut second, |_| async { Ok(()) }),
        Err(Failure::Busy)
    ));
    assert!(second.cancel(pending.id()));
    assert_eq!(
        timeout(Duration::from_secs(2), pending.finish())
            .await
            .unwrap()
            .value,
        Err(Failure::Cancelled)
    );
    first.leave();
    release.send(()).unwrap();
    assert_eq!(check.await.unwrap(), Err(Failure::Cancelled));
    assert_eq!(running.finish().await.value, Err(Failure::Cancelled));
}

#[tokio::test]
async fn cancelled_waiter_cannot_free_a_running_workers_permit() {
    let pool = executor(0);
    let mut page = Page::default();
    let (started, ready) = oneshot::channel();
    let (release, wait) = std::sync::mpsc::channel();
    let (checked, observed) = oneshot::channel();
    let job = pool
        .start(&mut page, |ctx| async move {
            tokio::select! {
                _ = ctx.cancelled() => Err(Failure::Cancelled),
                result = ctx.blocking(Work::Scan, move |worker| {
                    started.send(()).unwrap();
                    wait.recv_timeout(Duration::from_secs(5)).unwrap();
                    checked.send(worker.check()).unwrap();
                    Ok(())
                }) => result,
            }
        })
        .unwrap();
    ready.await.unwrap();
    page.leave();
    assert_eq!(job.finish().await.value, Err(Failure::Cancelled));
    assert_eq!(pool.workers.available_permits(), 0);
    assert!(matches!(
        pool.start(&mut page, |_| async { Ok(()) }),
        Err(Failure::Busy)
    ));
    release.send(()).unwrap();
    assert_eq!(observed.await.unwrap(), Err(Failure::Cancelled));
    let permit = timeout(Duration::from_secs(2), pool.admission.acquire())
        .await
        .unwrap()
        .unwrap();
    drop(permit);
    let next = pool
        .start(&mut page, |_| async { Err::<(), _>(Failure::Data) })
        .unwrap();
    assert_eq!(page.accept(next.finish().await), Some(Err(Failure::Data)));
}

#[tokio::test]
async fn dropping_job_notifies_async_operation() {
    let pool = executor(0);
    let (tx, rx) = oneshot::channel();
    let (done, wait) = oneshot::channel();
    let mut page = Page::default();
    let job = pool
        .start(&mut page, |ctx| async move {
            tx.send(()).unwrap();
            ctx.cancelled().await;
            done.send(()).unwrap();
            Ok(())
        })
        .unwrap();
    rx.await.unwrap();
    drop(job);
    timeout(Duration::from_secs(2), wait)
        .await
        .unwrap()
        .unwrap();
}

#[tokio::test]
async fn sqlite_hash_scan_and_decompression_run_off_the_runtime_thread() {
    use flate2::{Compression, read::GzDecoder, write::GzEncoder};
    use sha2::{Digest, Sha256};
    let root = tempfile::tempdir().unwrap();
    let path = root.path().to_owned();
    let mut encoder = GzEncoder::new(Vec::new(), Compression::fast());
    encoder.write_all(b"abc").unwrap();
    fs::write(path.join("sample.gz"), encoder.finish().unwrap()).unwrap();
    let thread = std::thread::current().id();
    let mut page = Page::default();
    let mut job = executor(0)
        .start(&mut page, move |ctx| async move {
            let db = path.join("sample.sqlite");
            let count = ctx
                .blocking(Work::Sqlite, move |worker| {
                    assert_ne!(std::thread::current().id(), thread);
                    let conn = rusqlite::Connection::open(db).unwrap();
                    let value: i32 = conn
                        .query_row("SELECT count(*) FROM (VALUES(1),(2))", [], |row| row.get(0))
                        .unwrap();
                    worker.progress(value as u64)?;
                    Ok(value)
                })
                .await?;
            let dir = path.clone();
            let files = ctx
                .blocking(Work::Scan, move |worker| {
                    let mut count = 0;
                    for entry in fs::read_dir(dir).unwrap() {
                        worker.check()?;
                        if entry.unwrap().file_type().unwrap().is_file() {
                            count += 1;
                        }
                    }
                    worker.progress(count)?;
                    Ok(count)
                })
                .await?;
            let bytes = ctx
                .blocking(Work::Decompress, move |worker| {
                    let mut output = Vec::new();
                    let file = fs::File::open(path.join("sample.gz")).unwrap();
                    GzDecoder::new(file)
                        .take(64)
                        .read_to_end(&mut output)
                        .unwrap();
                    worker.progress(output.len() as u64)?;
                    Ok(output)
                })
                .await?;
            let digest = ctx
                .blocking(Work::Hash, move |worker| {
                    let mut hash = Sha256::new();
                    for chunk in bytes.chunks(2) {
                        worker.check()?;
                        hash.update(chunk);
                    }
                    worker.progress(bytes.len() as u64)?;
                    Ok(hash.finalize())
                })
                .await?;
            Ok((count, files, digest))
        })
        .unwrap();
    for work in [Work::Sqlite, Work::Scan, Work::Decompress, Work::Hash] {
        let progress = job.progress().await.unwrap();
        assert_eq!(progress.id(), job.id());
        assert_eq!(page.accept(progress).unwrap().work, work);
    }
    assert_eq!(
        page.accept(job.finish().await),
        Some(Ok((2, 2, Sha256::digest(b"abc"))))
    );
}
