//! The two Redis streams between the api and the runners. Redis delivers every job at least
//! once: a job stays "pending" until its result is written, so a runner that dies loses nothing.
//! The names of the streams and their one field are shared with the api (ADR 0010).

use std::time::{Duration, Instant};

use redis::aio::{ConnectionManager, ConnectionManagerConfig};
use redis::streams::{
    StreamAutoClaimOptions, StreamAutoClaimReply, StreamClaimOptions, StreamId, StreamMaxlen,
    StreamPendingCountReply, StreamReadOptions, StreamReadReply,
};
use redis::{
    AsyncCommands, Client, ErrorKind, IntoConnectionInfo, RedisConnectionInfo, RedisError, RedisResult,
};

/// Jobs from the api.
const JOBS: &str = "caliber:jobs:v1";
/// Results for the api.
const RESULTS: &str = "caliber:results:v1";
/// Jobs that nobody could read. People look at them, no program does.
const DEAD: &str = "caliber:jobs:dead";
/// All runners are one group, so each job goes to one of them.
const GROUP: &str = "runners";
/// The one field of every entry. Its value is the JSON of the contract.
const BODY: &str = "body";

/// How long a worker waits for a job before it looks around again.
const WAIT: Duration = Duration::from_secs(2);
/// A job without a sign of life for this long belongs to a runner that died.
const ABANDONED: Duration = Duration::from_secs(60);
/// How often a worker says that it still works on its job. Far below ABANDONED, so one lost
/// message does no harm.
pub const SIGN_OF_LIFE: Duration = Duration::from_secs(15);
/// How often a worker looks for abandoned jobs.
const RESCUE_EVERY: Duration = Duration::from_secs(15);
/// Unreadable jobs that are kept.
const DEAD_LIMIT: usize = 1000;

/// One job as it came from Redis.
#[derive(Debug)]
pub struct Delivery {
    /// The entry in the stream.
    pub id: String,
    /// The JSON text. Empty when the entry has no such field.
    pub body: String,
    /// 1 for a new job. More when earlier runners took it and never finished.
    pub attempt: usize,
}

/// One worker's place in the queue.
pub struct Queue {
    /// Waits for jobs. A waiting connection can do nothing else.
    waiting: ConnectionManager,
    /// Everything that must not wait.
    quick: ConnectionManager,
    /// Name of the worker inside the group.
    consumer: String,
    /// When to look for abandoned jobs again.
    next_rescue: Instant,
}

impl Queue {
    /// Connects and makes sure that the group exists.
    pub async fn connect(address: &str, password: &str, consumer: String) -> RedisResult<Self> {
        // The password is set on its own, because inside an address some characters mean something else.
        let settings = RedisConnectionInfo::default().set_password(password);
        let client =
            Client::open(format!("redis://{address}").into_connection_info()?.set_redis_settings(settings))?;
        let with_timeout = |seconds| {
            ConnectionManagerConfig::new()
                .set_connection_timeout(Some(Duration::from_secs(5)))
                .set_response_timeout(Some(Duration::from_secs(seconds)))
        };
        let queue = Self {
            waiting: client.get_connection_manager_with_config(with_timeout(10)).await?,
            quick: client.get_connection_manager_with_config(with_timeout(10)).await?,
            consumer,
            next_rescue: Instant::now(),
        };
        queue.ensure_group().await?;
        Ok(queue)
    }

    /// Returns the next job, or None when there was none for a moment.
    pub async fn next(&mut self) -> RedisResult<Option<Delivery>> {
        match self.take().await {
            // Somebody emptied Redis. Without the group, no job would ever arrive again.
            Err(error) if error.code() == Some("NOGROUP") => {
                self.ensure_group().await?;
                Ok(None)
            }
            other => other,
        }
    }

    /// Tells the others that this job is still being judged.
    pub async fn sign_of_life(&self, id: &str) -> RedisResult<()> {
        // JUSTID resets the clock of the job without counting as another attempt.
        let options = StreamClaimOptions::default().with_justid();
        self.quick.clone().xclaim_options(JOBS, GROUP, &self.consumer, 0, &[id], options).await
    }

    /// Writes the result and finishes the job in one step, so neither can happen without the other.
    pub async fn finish(&self, id: &str, result: &str) -> RedisResult<()> {
        redis::pipe()
            .atomic()
            .xadd(RESULTS, "*", &[(BODY, result)])
            .xack(JOBS, GROUP, &[id])
            .xdel(JOBS, &[id])
            .query_async(&mut self.quick.clone())
            .await
    }

    /// Puts an unreadable job aside, so it does not come back forever.
    pub async fn bury(&self, delivery: &Delivery) -> RedisResult<()> {
        redis::pipe()
            .atomic()
            .xadd_maxlen(DEAD, StreamMaxlen::Approx(DEAD_LIMIT), "*", &[(BODY, &delivery.body)])
            .xack(JOBS, GROUP, &[&delivery.id])
            .xdel(JOBS, &[&delivery.id])
            .query_async(&mut self.quick.clone())
            .await
    }

    /// Creates the group once. Starting at 0 includes jobs that were sent before the first runner.
    async fn ensure_group(&self) -> RedisResult<()> {
        let created: RedisResult<()> = self.quick.clone().xgroup_create_mkstream(JOBS, GROUP, "0").await;
        match created {
            Err(error) if error.code() == Some("BUSYGROUP") => Ok(()),
            other => other,
        }
    }

    /// Abandoned jobs first, because their candidates have waited longest.
    async fn take(&mut self) -> RedisResult<Option<Delivery>> {
        if Instant::now() >= self.next_rescue {
            if let Some(delivery) = self.rescue().await? {
                return Ok(Some(delivery));
            }
            self.next_rescue = Instant::now() + RESCUE_EVERY;
        }
        let options = StreamReadOptions::default()
            .group(GROUP, &self.consumer)
            .count(1)
            .block(WAIT.as_millis() as usize);
        let reply: Option<StreamReadReply> = self.waiting.xread_options(&[JOBS], &[">"], &options).await?;
        let entry =
            reply.and_then(|reply| reply.keys.into_iter().next()).and_then(|key| key.ids.into_iter().next());
        Ok(entry.map(|entry| delivery(entry, 1)))
    }

    /// Takes over one job whose runner gave no sign of life.
    async fn rescue(&self) -> RedisResult<Option<Delivery>> {
        let mut redis = self.quick.clone();
        let options = StreamAutoClaimOptions::default().count(1);
        let idle = ABANDONED.as_millis() as usize;
        let reply: StreamAutoClaimReply =
            redis.xautoclaim_options(JOBS, GROUP, &self.consumer, idle, "0-0", options).await?;
        let Some(entry) = reply.claimed.into_iter().next() else {
            return Ok(None);
        };
        let pending: StreamPendingCountReply =
            redis.xpending_count(JOBS, GROUP, &entry.id, &entry.id, 1).await?;
        let attempt = pending.ids.first().map_or(1, |pending| pending.times_delivered);
        Ok(Some(delivery(entry, attempt)))
    }
}

/// True when trying again with the same settings cannot help.
pub fn is_wrong_password(error: &RedisError) -> bool {
    error.kind() == ErrorKind::AuthenticationFailed
}

fn delivery(entry: StreamId, attempt: usize) -> Delivery {
    Delivery { body: entry.get(BODY).unwrap_or_default(), id: entry.id, attempt }
}
