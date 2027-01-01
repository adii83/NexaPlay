//! Bound to a caller-owned Tokio runtime. All clones share the same workload limits.
#![forbid(unsafe_code)]
pub mod cache;
pub mod catalog;
pub mod catalog_overlay;
pub mod catalog_update;
pub mod feeds;
pub mod license;
pub mod operations;
pub mod settings;
pub mod sharing;
pub mod sources;
pub mod update;
use std::{
    future::Future,
    num::NonZeroUsize,
    sync::{
        Arc,
        atomic::{AtomicU64, Ordering},
    },
};
use tokio::{
    runtime::Handle,
    sync::{Semaphore, mpsc},
    task::JoinHandle,
};
use tokio_util::sync::CancellationToken;

const PROGRESS_CAPACITY: usize = 8;
static NEXT: AtomicU64 = AtomicU64::new(1);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct JobId(u64);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Failure {
    Cancelled,
    Busy,
    Worker,
    Data,
}
pub type Outcome<T> = Result<T, Failure>;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Work {
    Sqlite,
    Hash,
    Scan,
    Decompress,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Progress {
    pub work: Work,
    pub completed: u64,
}

#[derive(Clone)]
pub struct Executor {
    handle: Handle,
    admission: Arc<Semaphore>,
    workers: Arc<Semaphore>,
}

impl Executor {
    pub fn new(handle: Handle, workers: NonZeroUsize, queue: usize) -> Self {
        Self {
            handle,
            admission: Arc::new(Semaphore::new(workers.get() + queue)),
            workers: Arc::new(Semaphore::new(workers.get())),
        }
    }

    pub fn start<T, F, Fut>(&self, page: &mut Page, operation: F) -> Outcome<Job<T>>
    where
        T: Send + 'static,
        F: FnOnce(Context) -> Fut + Send + 'static,
        Fut: Future<Output = Outcome<T>> + Send + 'static,
    {
        let permit = self
            .admission
            .clone()
            .try_acquire_owned()
            .map_err(|_| Failure::Busy)?;
        let id = JobId(
            NEXT.try_update(Ordering::Relaxed, Ordering::Relaxed, |n| n.checked_add(1))
                .map_err(|_| Failure::Busy)?,
        );
        page.leave();
        let cancel = CancellationToken::new();
        page.active = Some((id, cancel.clone()));
        let (tx, rx) = mpsc::channel(PROGRESS_CAPACITY);
        let context = Context {
            executor: self.clone(),
            cancel: cancel.clone(),
            progress: tx,
            _permit: Arc::new(permit),
        };
        let result = self.handle.spawn(async move {
            context.check()?;
            let value = operation(context.clone()).await?;
            context.check()?;
            Ok(value)
        });
        Ok(Job {
            id,
            cancel,
            progress: rx,
            result: Some(result),
        })
    }
}

#[derive(Clone)]
pub struct Context {
    executor: Executor,
    cancel: CancellationToken,
    progress: mpsc::Sender<Progress>,
    _permit: Arc<tokio::sync::OwnedSemaphorePermit>,
}

impl Context {
    pub fn check(&self) -> Outcome<()> {
        if self.cancel.is_cancelled() {
            Err(Failure::Cancelled)
        } else {
            Ok(())
        }
    }
    pub async fn cancelled(&self) {
        self.cancel.cancelled().await;
    }

    /// A worker must checkpoint between chunks. A full queue drops progress only.
    pub async fn blocking<T, F>(&self, work: Work, operation: F) -> Outcome<T>
    where
        T: Send + 'static,
        F: FnOnce(&Worker) -> Outcome<T> + Send + 'static,
    {
        self.check()?;
        let permit = tokio::select! {
            _ = self.cancelled() => return Err(Failure::Cancelled),
            acquired = self.executor.workers.clone().acquire_owned() => acquired.map_err(|_| Failure::Worker)?,
        };
        let worker = Worker {
            work,
            context: self.clone(),
        };
        // Dropping the future cannot release either permit while the OS call runs.
        self.executor
            .handle
            .spawn_blocking(move || {
                let _permit = permit;
                worker.check()?;
                let value = operation(&worker)?;
                worker.check()?;
                Ok(value)
            })
            .await
            .map_err(|_| Failure::Worker)?
    }
}

pub struct Worker {
    work: Work,
    context: Context,
}
impl Worker {
    pub fn check(&self) -> Outcome<()> {
        self.context.check()
    }
    pub fn progress(&self, completed: u64) -> Outcome<()> {
        self.check()?;
        let _ = self.context.progress.try_send(Progress {
            work: self.work,
            completed,
        });
        Ok(())
    }
}

/// One slot per independently replaceable view/query. Consume on the owning page
/// immediately before updating state, including when a result was queued earlier.
#[derive(Default)]
pub struct Page {
    active: Option<(JobId, CancellationToken)>,
}
impl Page {
    pub fn leave(&mut self) {
        if let Some((_, token)) = self.active.take() {
            token.cancel();
        }
    }
    pub fn cancel(&mut self, id: JobId) -> bool {
        if self
            .active
            .as_ref()
            .is_some_and(|(current, _)| id == *current)
        {
            self.leave();
            true
        } else {
            false
        }
    }
    pub fn accept<T>(&self, message: Message<T>) -> Option<T> {
        self.active
            .as_ref()
            .filter(|(id, token)| *id == message.id && !token.is_cancelled())
            .map(|_| message.value)
    }
}
impl Drop for Page {
    fn drop(&mut self) {
        self.leave();
    }
}

pub struct Message<T> {
    id: JobId,
    value: T,
}
impl<T> Message<T> {
    pub fn id(&self) -> JobId {
        self.id
    }
}

pub struct Job<T> {
    id: JobId,
    cancel: CancellationToken,
    progress: mpsc::Receiver<Progress>,
    result: Option<JoinHandle<Outcome<T>>>,
}
impl<T> Job<T> {
    pub fn id(&self) -> JobId {
        self.id
    }
    pub async fn progress(&mut self) -> Option<Message<Progress>> {
        self.progress
            .recv()
            .await
            .map(|value| Message { id: self.id, value })
    }
    pub async fn finish(mut self) -> Message<Outcome<T>> {
        let value = self
            .result
            .as_mut()
            .expect("job owns its handle until finish")
            .await
            .unwrap_or(Err(Failure::Worker));
        self.result.take();
        Message { id: self.id, value }
    }
}
impl<T> Drop for Job<T> {
    fn drop(&mut self) {
        if self.result.is_some() {
            self.cancel.cancel();
        }
    }
}

#[cfg(test)]
mod tests;
