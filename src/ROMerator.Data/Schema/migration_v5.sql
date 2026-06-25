CREATE TABLE IF NOT EXISTS global_options (
    id              INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    options_json    TEXT NOT NULL
);
