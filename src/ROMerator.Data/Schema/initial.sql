PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS platforms (
    id                      INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    name                    TEXT NOT NULL,
    slug                    TEXT NOT NULL UNIQUE,
    primary_curated_collection_id   INTEGER REFERENCES collections(id) ON DELETE SET NULL,
    primary_archive_collection_id   INTEGER REFERENCES collections(id) ON DELETE SET NULL,
    settings_json           TEXT,
    created_at              TEXT NOT NULL DEFAULT (datetime('now')),
    updated_at              TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS collections (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    name            TEXT NOT NULL,
    root_path       TEXT NOT NULL,
    description     TEXT NOT NULL DEFAULT '',
    enabled         INTEGER NOT NULL DEFAULT 1,
    last_scanned_at TEXT,
    created_at      TEXT NOT NULL DEFAULT (datetime('now')),
    updated_at      TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS collection_platform_folders (
    id                      INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    collection_id           INTEGER NOT NULL REFERENCES collections(id) ON DELETE CASCADE,
    platform_id             INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    relative_folder_path    TEXT NOT NULL,
    priority                INTEGER NOT NULL DEFAULT 0,
    enabled                 INTEGER NOT NULL DEFAULT 1,
    tier_hint               TEXT NOT NULL DEFAULT 'neutral',
    created_at              TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (collection_id, relative_folder_path)
);

CREATE TABLE IF NOT EXISTS collection_unmapped_folders (
    id                      INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    collection_id           INTEGER NOT NULL REFERENCES collections(id) ON DELETE CASCADE,
    relative_folder_path    TEXT NOT NULL,
    created_at              TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (collection_id, relative_folder_path)
);

CREATE TABLE IF NOT EXISTS dat_sets (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    platform_id     INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    name            TEXT NOT NULL,
    source          TEXT NOT NULL,
    version         TEXT,
    imported_at     TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS dat_entries (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    dat_set_id      INTEGER NOT NULL REFERENCES dat_sets(id) ON DELETE CASCADE,
    name            TEXT NOT NULL,
    serial          TEXT,
    region          TEXT,
    crc32           TEXT,
    md5             TEXT,
    sha1            TEXT,
    size            INTEGER,
    UNIQUE (dat_set_id, name, sha1)
);

CREATE TABLE IF NOT EXISTS files (
    id                              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    collection_id                   INTEGER NOT NULL REFERENCES collections(id) ON DELETE CASCADE,
    platform_id                     INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    collection_platform_folder_id   INTEGER NOT NULL REFERENCES collection_platform_folders(id) ON DELETE CASCADE,
    relative_path                   TEXT NOT NULL,
    filename                        TEXT NOT NULL,
    extension                       TEXT,
    size                            INTEGER NOT NULL,
    mtime_utc                       TEXT NOT NULL,
    sha1                            TEXT,
    container_type                  TEXT NOT NULL DEFAULT 'none',
    status                          TEXT NOT NULL DEFAULT 'active',
    last_scanned_at                 TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (collection_id, relative_path)
);

CREATE TABLE IF NOT EXISTS archive_entries (
    id                  INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    container_file_id   INTEGER NOT NULL REFERENCES files(id) ON DELETE CASCADE,
    inner_path          TEXT NOT NULL,
    size                INTEGER NOT NULL,
    sha1                TEXT,
    UNIQUE (container_file_id, inner_path)
);

CREATE TABLE IF NOT EXISTS rom_sets (
    id                  INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    collection_id       INTEGER NOT NULL REFERENCES collections(id) ON DELETE CASCADE,
    platform_id         INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    set_type            TEXT NOT NULL DEFAULT 'single',
    primary_file_id     INTEGER REFERENCES files(id) ON DELETE SET NULL,
    display_title       TEXT NOT NULL DEFAULT '',
    folder_path         TEXT,
    source              TEXT NOT NULL DEFAULT 'auto',
    dat_entry_id        INTEGER REFERENCES dat_entries(id) ON DELETE SET NULL,
    created_at          TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS rom_set_members (
    rom_set_id      INTEGER NOT NULL REFERENCES rom_sets(id) ON DELETE CASCADE,
    file_id         INTEGER NOT NULL REFERENCES files(id) ON DELETE CASCADE,
    role            TEXT NOT NULL DEFAULT 'primary',
    PRIMARY KEY (rom_set_id, file_id)
);

CREATE TABLE IF NOT EXISTS file_identifications (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    file_id         INTEGER NOT NULL REFERENCES files(id) ON DELETE CASCADE,
    dat_entry_id    INTEGER REFERENCES dat_entries(id) ON DELETE SET NULL,
    method          TEXT NOT NULL,
    confidence      TEXT NOT NULL,
    identified_at   TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (file_id, dat_entry_id)
);

CREATE TABLE IF NOT EXISTS curated_membership (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    platform_id     INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    dat_entry_id    INTEGER REFERENCES dat_entries(id) ON DELETE CASCADE,
    rom_set_id      INTEGER REFERENCES rom_sets(id) ON DELETE CASCADE,
    source          TEXT NOT NULL DEFAULT 'manual',
    added_at        TEXT NOT NULL DEFAULT (datetime('now')),
    CHECK (dat_entry_id IS NOT NULL OR rom_set_id IS NOT NULL)
);

CREATE TABLE IF NOT EXISTS duplicate_groups (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    platform_id     INTEGER NOT NULL REFERENCES platforms(id) ON DELETE CASCADE,
    match_key       TEXT NOT NULL,
    dat_entry_id    INTEGER REFERENCES dat_entries(id) ON DELETE SET NULL,
    created_at      TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE (platform_id, match_key)
);

CREATE TABLE IF NOT EXISTS duplicate_group_members (
    group_id            INTEGER NOT NULL REFERENCES duplicate_groups(id) ON DELETE CASCADE,
    file_id             INTEGER NOT NULL REFERENCES files(id) ON DELETE CASCADE,
    is_canonical        INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (group_id, file_id)
);

CREATE TABLE IF NOT EXISTS consolidation_records (
    id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    rom_set_id      INTEGER REFERENCES rom_sets(id) ON DELETE SET NULL,
    tier            TEXT NOT NULL,
    source_path     TEXT NOT NULL,
    dest_path       TEXT NOT NULL,
    action          TEXT NOT NULL,
    verified_sha1   TEXT,
    copied_at       TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE INDEX IF NOT EXISTS idx_files_collection ON files(collection_id);
CREATE INDEX IF NOT EXISTS idx_files_platform ON files(platform_id);
CREATE INDEX IF NOT EXISTS idx_files_collection_relative ON files(collection_id, relative_path);
CREATE INDEX IF NOT EXISTS idx_files_sha1 ON files(sha1);
CREATE INDEX IF NOT EXISTS idx_files_status ON files(status);
CREATE INDEX IF NOT EXISTS idx_archive_entries_container ON archive_entries(container_file_id);
CREATE INDEX IF NOT EXISTS idx_rom_sets_platform ON rom_sets(platform_id);
CREATE INDEX IF NOT EXISTS idx_rom_sets_collection ON rom_sets(collection_id);
CREATE INDEX IF NOT EXISTS idx_duplicate_groups_platform ON duplicate_groups(platform_id);
CREATE INDEX IF NOT EXISTS idx_collection_platform_folders_collection ON collection_platform_folders(collection_id);
CREATE INDEX IF NOT EXISTS idx_collection_platform_folders_platform ON collection_platform_folders(platform_id);

CREATE TABLE IF NOT EXISTS global_options (
    id              INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    options_json    TEXT NOT NULL
);
