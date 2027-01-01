use nexaplay_core::search::normalize;
use rusqlite::{Connection, OpenFlags};
use serde::{Deserialize, Serialize};
use std::{
    collections::HashMap,
    fs::{self, File},
    io,
    path::{Path, PathBuf},
    time::{SystemTime, UNIX_EPOCH},
};
use tempfile::NamedTempFile;

const DAILY_PRICE_FLOOR: i32 = 100_000;
const SHUFFLE_BLOCK_PAGES: usize = 3;
const MAX_PAGE_SIZE: u32 = 500;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum CatalogError {
    PremiumRequired,
    Io,
    MissingSeed,
    InvalidSchema,
    Corrupt,
    Query,
    Busy,
    Cancelled,
    Download,
    UnsupportedBaseline,
}

#[derive(Debug, Clone, PartialEq, Eq, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct CatalogQuery {
    pub schema_version: u8,
    pub search: String,
    pub premium: Option<bool>,
    pub protection: Option<bool>,
    #[serde(default)]
    pub genres: Vec<String>,
    #[serde(default)]
    pub apply_default_price_floor: bool,
    pub offset: u32,
    pub limit: u32,
    pub order_seed: i32,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct GameCard {
    pub app_id: i32,
    pub name: String,
    pub genre: Vec<String>,
    pub price_normalized: i32,
    pub price_display: String,
    pub library_capsule: Option<String>,
    pub premium: bool,
    pub protection: bool,
    pub has_denuvo: bool,
    pub requires_third_party: bool,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CatalogPage {
    pub items: Vec<GameCard>,
    pub total_count: u32,
    pub catalog_version: i32,
}

#[derive(Debug)]
pub struct Listing {
    pub name: String,
    pub premium: bool,
    pub has_denuvo: bool,
    pub requires_third_party: bool,
}

pub mod browse;
#[derive(Debug)]
pub struct CatalogStore {
    browse: std::cell::RefCell<Option<browse::Index>>,
    pub(crate) connection: Connection,
    runtime_path: PathBuf,
    _writer: std::sync::Arc<File>,
}

impl CatalogStore {
    /// Validate the staged copy before publishing. Only read bytes from the source.
    pub fn open(runtime_path: &Path, seed_path: &Path) -> Result<Self, CatalogError> {
        let writer = lock_writer(runtime_path)?;
        Self::open_locked(runtime_path, seed_path, writer)
    }

    pub(crate) fn open_locked(
        runtime_path: &Path,
        seed_path: &Path,
        writer: std::sync::Arc<File>,
    ) -> Result<Self, CatalogError> {
        regular_file_or_missing(runtime_path)?;
        if runtime_path.exists()
            && seed_path.exists()
            && runtime_path.canonicalize().map_err(|_| CatalogError::Io)?
                == seed_path.canonicalize().map_err(|_| CatalogError::Io)?
        {
            return Err(CatalogError::Io);
        }
        if runtime_path.exists() {
            match Self::open_existing(runtime_path, writer.clone()) {
                Ok(store) => return Ok(store),
                Err(CatalogError::Corrupt | CatalogError::InvalidSchema) => {
                    archive_corrupt(runtime_path)?;
                }
                Err(error) => return Err(error),
            }
        }
        if !runtime_path.exists() {
            regular_file_or_missing(seed_path)?;
            if !seed_path.is_file() {
                return Err(CatalogError::MissingSeed);
            }
            copy_atomic(seed_path, runtime_path)?;
        }

        Self::open_existing(runtime_path, writer)
    }

    fn open_existing(
        runtime_path: &Path,
        writer: std::sync::Arc<File>,
    ) -> Result<Self, CatalogError> {
        let connection = Connection::open_with_flags(
            runtime_path,
            OpenFlags::SQLITE_OPEN_READ_WRITE | OpenFlags::SQLITE_OPEN_NO_MUTEX,
        )
        .map_err(database_error)?;
        validate_connection(&connection)?;
        install_runtime_schema(&connection).map_err(|_| CatalogError::Io)?;
        connection
            .execute_batch("PRAGMA query_only = ON")
            .map_err(|_| CatalogError::Io)?;
        Ok(Self {
            connection,
            runtime_path: runtime_path.to_path_buf(),
            _writer: writer,
            browse: Default::default(),
        })
    }

    /// Restore the isolated working database in a single transaction. The seed
    /// is only read. Keep a monotonically increasing generation for stale UI keys.
    pub fn reset_data(&self, seed: &Path) -> Result<(), CatalogError> {
        regular_file_or_missing(seed)?;
        let source = Connection::open_with_flags(seed, OpenFlags::SQLITE_OPEN_READ_ONLY)
            .map_err(database_error)?;
        validate_connection(&source)?;
        let mut writer = self.writer()?;
        let uri = url::Url::from_file_path(seed).map_err(|_| CatalogError::Io)?;
        writer
            .execute("ATTACH DATABASE ? AS baseline", [format!("{uri}?mode=ro")])
            .map_err(database_error)?;
        let tx = writer.transaction().map_err(database_error)?;
        tx.execute_batch("DELETE FROM migration_sources;
            DELETE FROM catalog_runtime_overrides;
            DELETE FROM games;
            INSERT INTO games(appid,name,normalized_name,library_capsule,genre,price_normalized,price_display,protection,tier,pc_requirements,has_denuvo,requires_third_party)
            SELECT appid,name,normalized_name,library_capsule,genre,price_normalized,price_display,protection,tier,pc_requirements,has_denuvo,requires_third_party FROM baseline.games;
            DELETE FROM catalog_meta;
            INSERT INTO catalog_meta(key,value) SELECT key,value FROM baseline.catalog_meta;
            UPDATE migration_state SET generation=generation+1 WHERE id=1;").map_err(database_error)?;
        tx.commit().map_err(database_error)?;
        self.browse.borrow_mut().take();
        Ok(())
    }

    pub fn runtime_path(&self) -> &Path {
        &self.runtime_path
    }

    pub fn lookup(&self, ids: &[i32]) -> Result<Vec<GameCard>, CatalogError> {
        let tx = self
            .connection
            .unchecked_transaction()
            .map_err(|_| CatalogError::Query)?;
        let mut items = Vec::new();
        for chunk in ids.chunks(800) {
            items.extend(load_selected(&tx, effective_sql(), chunk)?);
        }
        Ok(items)
    }

    /// Sharing-only overrides without a base game belong to the listing index,
    /// never to Games results or to the final protection map.
    pub fn listing_index(&self, ids: &[i32]) -> Result<HashMap<i32, Listing>, CatalogError> {
        let select = "SELECT appid,name,tier,price_normalized,has_denuvo,requires_third_party
             FROM effective WHERE appid IN (SELECT id FROM requested)
             UNION ALL
             SELECT appid,COALESCE(name,'App '||appid),'premium',NULL,COALESCE(has_denuvo,0),COALESCE(requires_third_party,0)
             FROM catalog_runtime_overrides o WHERE appid IN (SELECT id FROM requested)
             AND (has_denuvo IS NOT NULL OR requires_third_party IS NOT NULL)
             AND NOT EXISTS (SELECT 1 FROM games g WHERE g.appid=o.appid)";
        self.index(ids, select, |row| {
            let tier: Option<String> = row.get(2)?;
            let price: Option<i32> = row.get(3)?;
            let premium = match tier.as_deref().map(str::trim) {
                None | Some("") => price.is_some_and(|value| value >= 135_000),
                Some(value) => value.eq_ignore_ascii_case("premium"),
            };
            Ok(Listing {
                name: row.get(1)?,
                premium,
                has_denuvo: row.get(4)?,
                requires_third_party: row.get(5)?,
            })
        })
    }

    pub fn effective_protection(&self, ids: &[i32]) -> Result<HashMap<i32, bool>, CatalogError> {
        let select = "SELECT appid,protection FROM effective
            WHERE appid IN (SELECT id FROM requested) AND protection IS NOT NULL";
        self.index(ids, select, |row| row.get(1))
    }

    fn index<T>(
        &self,
        ids: &[i32],
        select: &str,
        read: impl Fn(&rusqlite::Row<'_>) -> rusqlite::Result<T>,
    ) -> Result<HashMap<i32, T>, CatalogError> {
        let tx = self
            .connection
            .unchecked_transaction()
            .map_err(|_| CatalogError::Query)?;
        let mut entries = HashMap::new();
        for chunk in ids.chunks(800) {
            let values = vec!["(?)"; chunk.len()].join(",");
            let sql = format!(
                "{}, requested(id) AS (VALUES {values}) {select}",
                effective_sql()
            );
            let mut statement = tx.prepare_cached(&sql).map_err(|_| CatalogError::Query)?;
            let rows = statement
                .query_map(rusqlite::params_from_iter(chunk), |r| {
                    Ok((r.get::<_, i32>(0)?, read(r)?))
                })
                .map_err(|_| CatalogError::Query)?;
            for row in rows {
                let (id, item) = row.map_err(|_| CatalogError::Query)?;
                if id > 0 {
                    entries.insert(id, item);
                }
            }
        }
        Ok(entries)
    }

    pub fn query_cancellable(
        &self,
        query: &CatalogQuery,
        cancelled: impl Fn() -> bool + Send + 'static,
    ) -> Result<CatalogPage, CatalogError> {
        self.connection.progress_handler(2000, Some(cancelled));
        let result = self.query(query);
        self.connection.progress_handler(0, None::<fn() -> bool>);
        result
    }

    pub fn query(&self, query: &CatalogQuery) -> Result<CatalogPage, CatalogError> {
        let where_clause = build_where(query);
        if where_clause.exact_app_id {
            return exact_app_id_query(&self.connection, &where_clause, query.offset);
        }
        // Count, rows and metadata must see the same snapshot. Avoid the LEFT JOIN
        // when the overlay is empty so SQLite can use the seed's covering indexes.
        let connection = self
            .connection
            .unchecked_transaction()
            .map_err(|_| CatalogError::Query)?;
        let (overrides, version): (bool, String) = connection
            .prepare_cached(
                "SELECT EXISTS(SELECT 1 FROM catalog_runtime_overrides), value
                FROM catalog_meta WHERE key='catalog_version'",
            )
            .map_err(|_| CatalogError::Query)?
            .query_row([], |r| Ok((r.get(0)?, r.get(1)?)))
            .map_err(|_| CatalogError::InvalidSchema)?;
        let catalog_version = version.parse().map_err(|_| CatalogError::InvalidSchema)?;
        let effective = if overrides { effective_sql() } else { BASE_SQL };
        let limit = query.limit.clamp(1, MAX_PAGE_SIZE) as usize;
        let offset = query.offset as usize;
        let (items, total_count) =
            if query.search.trim().is_empty() && query.apply_default_price_floor {
                daily_query(&connection, effective, &where_clause, query, limit, offset)?
            } else {
                standard_query(&connection, effective, &where_clause, limit, offset)?
            };
        Ok(CatalogPage {
            items,
            total_count,
            catalog_version,
        })
    }
}

pub(crate) fn lock_writer(path: &Path) -> Result<std::sync::Arc<File>, CatalogError> {
    let parent = path.parent().ok_or(CatalogError::Io)?;
    fs::create_dir_all(parent).map_err(|_| CatalogError::Io)?;
    let lock = parent.join("catalog.writer.lock");
    regular_file_or_missing(&lock)?;
    let file = File::options()
        .write(true)
        .create(true)
        .truncate(false)
        .open(lock)
        .map_err(|_| CatalogError::Io)?;
    file.try_lock().map_err(|_| CatalogError::Busy)?;
    Ok(std::sync::Arc::new(file))
}

fn archive_corrupt(path: &Path) -> Result<(), CatalogError> {
    let parent = path.parent().ok_or(CatalogError::Io)?;
    let stem = path
        .file_stem()
        .and_then(|value| value.to_str())
        .ok_or(CatalogError::Io)?;
    let timestamp = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_err(|_| CatalogError::Io)?
        .as_millis();
    for suffix in 0..100u32 {
        let archived = parent.join(format!("{stem}.corrupt.{timestamp}.{suffix}.sqlite"));
        if archived.try_exists().map_err(|_| CatalogError::Io)? {
            continue;
        }
        // Never delete or attach an old SQLite journal to the replacement seed.
        for extension in ["-wal", "-shm", "-journal", ""] {
            let mut from = path.as_os_str().to_owned();
            from.push(extension);
            let mut to = archived.as_os_str().to_owned();
            to.push(extension);
            if Path::new(&from)
                .try_exists()
                .map_err(|_| CatalogError::Io)?
            {
                fs::rename(from, to).map_err(|_| CatalogError::Io)?;
            }
        }
        return Ok(());
    }
    Err(CatalogError::Io)
}

fn regular_file_or_missing(path: &Path) -> Result<(), CatalogError> {
    match fs::symlink_metadata(path) {
        Ok(metadata) if !metadata.file_type().is_file() => Err(CatalogError::Io),
        Ok(_) => Ok(()),
        Err(error) if error.kind() == io::ErrorKind::NotFound => Ok(()),
        Err(_) => Err(CatalogError::Io),
    }
}

fn copy_atomic(source: &Path, destination: &Path) -> Result<(), CatalogError> {
    let parent = destination.parent().ok_or(CatalogError::Io)?;
    fs::create_dir_all(parent).map_err(|_| CatalogError::Io)?;
    let mut temporary = NamedTempFile::new_in(parent).map_err(|_| CatalogError::Io)?;
    let mut input = File::open(source).map_err(|_| CatalogError::MissingSeed)?;
    io::copy(&mut input, temporary.as_file_mut()).map_err(|_| CatalogError::Io)?;
    temporary
        .as_file()
        .sync_all()
        .map_err(|_| CatalogError::Io)?;
    // Opening the source through SQLite could create WAL/SHM sidecars.
    // Validate the staged file instead. The local seed is a static distribution.
    let staged = url::Url::from_file_path(temporary.path()).map_err(|_| CatalogError::Io)?;
    let staged = format!("{staged}?immutable=1");
    {
        let connection = Connection::open_with_flags(
            staged,
            OpenFlags::SQLITE_OPEN_READ_ONLY | OpenFlags::SQLITE_OPEN_URI,
        )
        .map_err(database_error)?;
        validate_connection(&connection)?;
    }
    temporary
        .persist_noclobber(destination)
        .map_err(|_| CatalogError::Io)?;
    Ok(())
}

fn database_error(err: rusqlite::Error) -> CatalogError {
    match err.sqlite_error_code() {
        Some(rusqlite::ErrorCode::DatabaseCorrupt | rusqlite::ErrorCode::NotADatabase) => {
            CatalogError::Corrupt
        }
        Some(rusqlite::ErrorCode::DatabaseBusy | rusqlite::ErrorCode::DatabaseLocked) => {
            CatalogError::Busy
        }
        _ => CatalogError::Io,
    }
}

fn validate_connection(connection: &Connection) -> Result<(), CatalogError> {
    let quick_check: String = connection
        .query_row("PRAGMA quick_check", [], |row| row.get(0))
        .map_err(database_error)?;
    if !quick_check.eq_ignore_ascii_case("ok") {
        return Err(CatalogError::Corrupt);
    }
    let has_games: bool = connection
        .query_row(
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'games' COLLATE NOCASE)",
            [],
            |row| row.get(0),
        )
        .map_err(database_error)?;
    let has_meta: bool = connection
        .query_row(
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'catalog_meta' COLLATE NOCASE)",
            [],
            |row| row.get(0),
        )
        .map_err(database_error)?;
    if !has_games || !has_meta {
        return Err(CatalogError::InvalidSchema);
    }
    let has_rows: bool = connection
        .query_row("SELECT EXISTS(SELECT 1 FROM games)", [], |row| row.get(0))
        .map_err(database_error)?;
    if !has_rows {
        return Err(CatalogError::InvalidSchema);
    }
    let version = connection
        .query_row(
            "SELECT value FROM catalog_meta WHERE key='catalog_version'",
            [],
            |r| r.get::<_, String>(0),
        )
        .map_err(|err| {
            if err.sqlite_error_code().is_some() {
                database_error(err)
            } else {
                CatalogError::InvalidSchema
            }
        })?
        .parse::<i32>()
        .map_err(|_| CatalogError::InvalidSchema)?;
    if version <= 0 {
        return Err(CatalogError::InvalidSchema);
    }
    for column in [
        "appid",
        "name",
        "normalized_name",
        "library_capsule",
        "genre",
        "price_normalized",
        "price_display",
        "protection",
        "tier",
        "pc_requirements",
    ] {
        let exists: bool = connection
            .query_row(
                "SELECT EXISTS(SELECT 1 FROM pragma_table_info('games') WHERE name = ?1 COLLATE NOCASE)",
                [column],
                |row| row.get(0),
            )
            .map_err(database_error)?;
        if !exists {
            return Err(CatalogError::InvalidSchema);
        }
    }
    Ok(())
}

fn install_runtime_schema(connection: &Connection) -> Result<(), CatalogError> {
    let tx = connection
        .unchecked_transaction()
        .map_err(|_| CatalogError::Io)?;
    tx.execute_batch(
            "CREATE TABLE IF NOT EXISTS migration_sources (
                kind TEXT PRIMARY KEY, origin TEXT NOT NULL, etag TEXT, body TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS migration_state (
                id INTEGER PRIMARY KEY CHECK(id=1), generation INTEGER NOT NULL
            );
            INSERT OR IGNORE INTO migration_state VALUES(1,0);
            CREATE TABLE IF NOT EXISTS catalog_runtime_overrides (
                appid INTEGER PRIMARY KEY,
                name TEXT NULL,
                normalized_name TEXT NULL,
                library_capsule TEXT NULL,
                genre TEXT NULL,
                price_normalized INTEGER NULL,
                price_display TEXT NULL,
                protection INTEGER NULL CHECK(protection IS NULL OR protection IN (0,1)),
                tier TEXT NULL CHECK(tier IS NULL OR tier IN ('standard','premium')),
                has_denuvo INTEGER NULL CHECK(has_denuvo IS NULL OR has_denuvo IN (0,1)),
                requires_third_party INTEGER NULL CHECK(requires_third_party IS NULL OR requires_third_party IN (0,1))
            );
            CREATE INDEX IF NOT EXISTS idx_games_price ON games(price_normalized);
            CREATE INDEX IF NOT EXISTS idx_games_normalized_name ON games(normalized_name);
            CREATE INDEX IF NOT EXISTS idx_games_daily ON games(price_normalized DESC, appid)
                WHERE price_normalized >= 100000 AND NULLIF(TRIM(library_capsule), '') IS NOT NULL;",
        )
        .map_err(|_| CatalogError::InvalidSchema)?;
    for table in ["games", "catalog_runtime_overrides"] {
        for column in ["has_denuvo", "requires_third_party"] {
            let exists: bool = tx
                .query_row(
                    "SELECT EXISTS(SELECT 1 FROM pragma_table_info(?1) WHERE name=?2 COLLATE NOCASE)",
                    [table, column],
                    |r| r.get(0),
                )
                .map_err(|_| CatalogError::InvalidSchema)?;
            if !exists {
                tx.execute_batch(&format!(
                    "ALTER TABLE {table} ADD COLUMN {column} INTEGER NULL CHECK({column} IN (0,1))"
                ))
                .map_err(|_| CatalogError::InvalidSchema)?;
            }
        }
    }
    tx.commit().map_err(|_| CatalogError::Io)
}

#[derive(Default)]
struct WhereClause {
    exact_app_id: bool,
    sql: String,
    parameters: Vec<(String, rusqlite::types::Value)>,
}

fn build_where(query: &CatalogQuery) -> WhereClause {
    let mut clauses = Vec::new();
    let mut parameters = Vec::new();
    let search = query.search.trim();
    let exact_app_id = search.parse::<i32>().ok();
    if !search.is_empty() {
        if let Some(app_id) = exact_app_id {
            clauses.push("e.appid = :search_app_id".to_string());
            parameters.push((":search_app_id".to_owned(), app_id.into()));
        } else {
            clauses.push("e.normalized_name LIKE '%' || :search_name || '%'".to_string());
            parameters.push((":search_name".to_owned(), normalize(Some(search)).into()));
        }
    } else if query.apply_default_price_floor {
        clauses.push(format!("e.price_normalized >= {DAILY_PRICE_FLOOR}"));
        clauses.push("NULLIF(TRIM(e.library_capsule), '') IS NOT NULL".to_string());
    }
    if let Some(premium) = query.premium {
        clauses.push("e.tier = :tier".to_string());
        parameters.push((
            ":tier".to_owned(),
            if premium { "premium" } else { "standard" }
                .to_owned()
                .into(),
        ));
    }
    if let Some(protection) = query.protection {
        clauses.push("e.protection = :protection".to_string());
        parameters.push((":protection".to_owned(), (protection as i64).into()));
    }
    let genres = &query.genres;
    if !genres.is_empty() {
        let mut genre_clauses = Vec::new();
        for (index, genre) in genres.iter().enumerate() {
            let name = format!(":genre{index}");
            genre_clauses.push(format!("e.genre LIKE {name}"));
            parameters.push((name, format!("%\"{}\"%", genre.replace('"', "\"\"")).into()));
        }
        clauses.push(format!("({})", genre_clauses.join(" OR ")));
    }
    WhereClause {
        exact_app_id: exact_app_id.is_some(),
        sql: if clauses.is_empty() {
            String::new()
        } else {
            format!("WHERE {}", clauses.join(" AND "))
        },
        parameters,
    }
}

const BASE_SQL: &str = "WITH effective AS (
    SELECT appid,name,normalized_name,genre,library_capsule,price_normalized,
           price_display,tier,protection,COALESCE(has_denuvo, CASE WHEN EXISTS
           (SELECT 1 FROM catalog_meta WHERE key = 'steam_sharing_flags') THEN 0 ELSE protection END) AS has_denuvo,
           COALESCE(requires_third_party,0) AS requires_third_party
    FROM games)";

fn effective_sql() -> &'static str {
    "WITH effective AS (
        SELECT g.appid,
               COALESCE(o.name, g.name) AS name,
               COALESCE(o.normalized_name, g.normalized_name) AS normalized_name,
               COALESCE(o.library_capsule, g.library_capsule) AS library_capsule,
               COALESCE(o.genre, g.genre) AS genre,
               COALESCE(o.price_normalized, g.price_normalized) AS price_normalized,
               COALESCE(o.price_display, g.price_display) AS price_display,
               COALESCE(o.protection, g.protection) AS protection,
               COALESCE(o.has_denuvo, g.has_denuvo,
                   CASE WHEN EXISTS (SELECT 1 FROM catalog_meta WHERE key = 'steam_sharing_flags')
                        THEN 0 ELSE COALESCE(o.protection, g.protection) END) AS has_denuvo,
               COALESCE(o.requires_third_party, g.requires_third_party, 0) AS requires_third_party,
               COALESCE(o.tier, g.tier) AS tier
        FROM games g
        LEFT JOIN catalog_runtime_overrides o ON o.appid = g.appid
    )"
}

fn bind_parameters(
    statement: &mut rusqlite::Statement<'_>,
    where_clause: &WhereClause,
) -> Result<(), CatalogError> {
    for (name, value) in &where_clause.parameters {
        statement
            .raw_bind_parameter(name.as_str(), value)
            .map_err(|_| CatalogError::Query)?;
    }
    Ok(())
}

// AppID is the primary key. A single statement gives the card and version
// the same snapshot, including misses, without counting or sorting rows.
fn exact_app_id_query(
    connection: &Connection,
    where_clause: &WhereClause,
    offset: u32,
) -> Result<CatalogPage, CatalogError> {
    let sql = format!(
        "{}, matched AS (SELECT * FROM effective e {} LIMIT 1)
         SELECT m.appid, m.name, m.genre, m.price_normalized, m.price_display,
                m.library_capsule, m.tier, m.protection, m.has_denuvo, m.requires_third_party,
                meta.value
         FROM catalog_meta meta LEFT JOIN matched m ON 1 WHERE meta.key='catalog_version'",
        effective_sql(),
        where_clause.sql
    );
    let mut statement = connection
        .prepare_cached(&sql)
        .map_err(|_| CatalogError::Query)?;
    bind_parameters(&mut statement, where_clause)?;
    let mut rows = statement.raw_query();
    let row = rows
        .next()
        .map_err(|_| CatalogError::Query)?
        .ok_or(CatalogError::InvalidSchema)?;
    let catalog_version = row
        .get::<_, String>(10)
        .map_err(|_| CatalogError::InvalidSchema)?
        .parse()
        .map_err(|_| CatalogError::InvalidSchema)?;
    let found = row
        .get::<_, Option<i32>>(0)
        .map_err(|_| CatalogError::Query)?
        .is_some();
    let items = if found && offset == 0 {
        vec![read_card(row)?]
    } else {
        Vec::new()
    };
    Ok(CatalogPage {
        items,
        total_count: u32::from(found),
        catalog_version,
    })
}

fn standard_query(
    connection: &Connection,
    effective: &str,
    where_clause: &WhereClause,
    limit: usize,
    offset: usize,
) -> Result<(Vec<GameCard>, u32), CatalogError> {
    let total = count_rows(connection, effective, where_clause)?;
    // Counting uses the tier index. For shallow pages of a broad tier, walk
    // the existing name index and stop at LIMIT instead of sorting all hits.
    let ordered;
    let effective =
        if effective == BASE_SQL && where_clause.sql == "WHERE e.tier = :tier" && offset < 2048 {
            ordered = BASE_SQL.replace(
                "FROM games)",
                "FROM games INDEXED BY idx_games_normalized_name)",
            );
            &ordered
        } else {
            effective
        };
    let data_sql = format!(
        "{effective} SELECT e.appid, e.name, e.genre, e.price_normalized, e.price_display,
                e.library_capsule, e.tier, e.protection, e.has_denuvo, e.requires_third_party
         FROM effective e {} ORDER BY e.normalized_name, e.appid LIMIT :limit OFFSET :offset",
        where_clause.sql
    );
    let mut statement = connection
        .prepare_cached(&data_sql)
        .map_err(|_| CatalogError::Query)?;
    bind_parameters(&mut statement, where_clause)?;
    statement
        .raw_bind_parameter(":limit", limit as i64)
        .map_err(|_| CatalogError::Query)?;
    statement
        .raw_bind_parameter(":offset", offset as i64)
        .map_err(|_| CatalogError::Query)?;
    let items = read_cards(&mut statement)?;
    Ok((items, total))
}

#[derive(Clone, Copy)]
struct BrowseCandidate {
    app_id: i32,
    price: i32,
}

fn daily_query(
    connection: &Connection,
    effective: &str,
    where_clause: &WhereClause,
    query: &CatalogQuery,
    limit: usize,
    offset: usize,
) -> Result<(Vec<GameCard>, u32), CatalogError> {
    let block_size = limit * SHUFFLE_BLOCK_PAGES;
    let block_index = offset / block_size;
    let offset_in_block = offset % block_size;
    let sql = format!(
        "{effective} SELECT e.appid, e.price_normalized, COUNT(*) OVER()
         FROM effective e {} ORDER BY e.price_normalized DESC, e.appid ASC
         LIMIT :block_size OFFSET :block_offset",
        where_clause.sql
    );
    let mut statement = connection
        .prepare_cached(&sql)
        .map_err(|_| CatalogError::Query)?;
    bind_parameters(&mut statement, where_clause)?;
    statement
        .raw_bind_parameter(":block_size", block_size as i64)
        .map_err(|_| CatalogError::Query)?;
    statement
        .raw_bind_parameter(":block_offset", (block_index * block_size) as i64)
        .map_err(|_| CatalogError::Query)?;
    let mut candidates = Vec::with_capacity(block_size);
    let mut total = 0i64;
    let mut rows = statement.raw_query();
    while let Some(row) = rows.next().map_err(|_| CatalogError::Query)? {
        candidates.push(BrowseCandidate {
            app_id: row.get(0).map_err(|_| CatalogError::Query)?,
            price: row.get(1).map_err(|_| CatalogError::Query)?,
        });
        total = row.get(2).map_err(|_| CatalogError::Query)?;
    }
    let mut ordered = Vec::with_capacity(candidates.len());
    for band in 0..5 {
        let salt =
            ((query.order_seed as u32 as u64) << 32) ^ ((band as u64) << 16) ^ block_index as u64;
        let mut group = candidates
            .iter()
            .copied()
            .filter(|candidate| price_band(candidate.price) == band)
            .collect::<Vec<_>>();
        group.sort_by_key(|candidate| {
            (
                mix64(candidate.app_id as u32 as u64 ^ salt),
                candidate.app_id,
            )
        });
        ordered.extend(group);
    }
    let selected = ordered
        .iter()
        .skip(offset_in_block)
        .take(limit)
        .map(|candidate| candidate.app_id)
        .collect::<Vec<_>>();
    let items = load_selected(connection, effective, &selected)?;
    Ok((
        items,
        if candidates.is_empty() && offset > 0 {
            count_rows(connection, effective, where_clause)?
        } else {
            total.max(0) as u32
        },
    ))
}

fn load_selected(
    connection: &Connection,
    effective: &str,
    selected: &[i32],
) -> Result<Vec<GameCard>, CatalogError> {
    if selected.is_empty() {
        return Ok(Vec::new());
    }
    let placeholders = (0..selected.len())
        .map(|index| format!(":id{index}"))
        .collect::<Vec<_>>()
        .join(",");
    let sql = format!(
        "{effective} SELECT e.appid, e.name, e.genre, e.price_normalized, e.price_display,
                e.library_capsule, e.tier, e.protection, e.has_denuvo, e.requires_third_party
         FROM effective e WHERE e.appid IN ({placeholders})"
    );
    let mut statement = connection
        .prepare_cached(&sql)
        .map_err(|_| CatalogError::Query)?;
    for (index, app_id) in selected.iter().enumerate() {
        let name = format!(":id{index}");
        statement
            .raw_bind_parameter(name.as_str(), *app_id)
            .map_err(|_| CatalogError::Query)?;
    }
    let found = read_cards(&mut statement)?;
    let by_id = found
        .into_iter()
        .map(|card| (card.app_id, card))
        .collect::<std::collections::HashMap<_, _>>();
    Ok(selected
        .iter()
        .filter_map(|id| by_id.get(id).cloned())
        .collect())
}

fn count_rows(
    connection: &Connection,
    effective: &str,
    where_clause: &WhereClause,
) -> Result<u32, CatalogError> {
    let sql = format!(
        "{effective} SELECT COUNT(*) FROM effective e {}",
        where_clause.sql
    );
    let mut statement = connection
        .prepare_cached(&sql)
        .map_err(|_| CatalogError::Query)?;
    bind_parameters(&mut statement, where_clause)?;
    let value = statement
        .raw_query()
        .next()
        .map_err(|_| CatalogError::Query)?
        .ok_or(CatalogError::Query)?
        .get::<_, i64>(0)
        .map_err(|_| CatalogError::Query)?;
    Ok(value.max(0) as u32)
}

fn read_cards(statement: &mut rusqlite::Statement<'_>) -> Result<Vec<GameCard>, CatalogError> {
    let mut rows = statement.raw_query();
    let mut cards = Vec::new();
    while let Some(row) = rows.next().map_err(|_| CatalogError::Query)? {
        cards.push(read_card(row)?);
    }
    Ok(cards)
}

fn read_card(row: &rusqlite::Row<'_>) -> Result<GameCard, CatalogError> {
    let genre_json: String = row.get(2).map_err(|_| CatalogError::Query)?;
    let genre =
        serde_json::from_str::<Vec<String>>(&genre_json).unwrap_or_else(|_| vec![genre_json]);
    let tier: String = row.get(6).map_err(|_| CatalogError::Query)?;
    Ok(GameCard {
        app_id: row.get(0).map_err(|_| CatalogError::Query)?,
        name: row.get(1).map_err(|_| CatalogError::Query)?,
        genre,
        price_normalized: row.get(3).map_err(|_| CatalogError::Query)?,
        price_display: row.get(4).map_err(|_| CatalogError::Query)?,
        library_capsule: row.get(5).map_err(|_| CatalogError::Query)?,
        premium: tier.eq_ignore_ascii_case("premium"),
        protection: row.get::<_, i32>(7).map_err(|_| CatalogError::Query)? != 0,
        has_denuvo: row.get::<_, i32>(8).map_err(|_| CatalogError::Query)? != 0,
        requires_third_party: row.get::<_, i32>(9).map_err(|_| CatalogError::Query)? != 0,
    })
}

fn price_band(price: i32) -> usize {
    match price {
        350_000.. => 0,
        250_000..=349_999 => 1,
        180_000..=249_999 => 2,
        135_000..=179_999 => 3,
        _ => 4,
    }
}

fn mix64(mut value: u64) -> u64 {
    value = value.wrapping_add(0x9E37_79B9_7F4A_7C15);
    value = (value ^ (value >> 30)).wrapping_mul(0xBF58_476D_1CE4_E5B9);
    value = (value ^ (value >> 27)).wrapping_mul(0x94D0_49BB_1331_11EB);
    value ^ (value >> 31)
}

#[cfg(test)]
mod tests;

#[cfg(test)]
mod p04;
