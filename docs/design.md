# ROMerator Design

ROM discovery, catalog, and management for large emulation collections. Windows desktop app built with **.NET 9**, **WPF**, and **SQLite**.

## Goals

- Scan multiple source folders per platform (Atari 2600, NES, Genesis, etc.)
- Support loose files and archives (`.zip`, `.7z`)
- Support disc formats: `.chd`, `.iso`, `.cue`/`.bin` sets
- Identify duplicates and consolidate into tiered master libraries
- Match against No-Intro / Redump DAT files (post-MVP)
- Integrate with LaunchBox curated libraries (post-MVP)

## Collection tiers

| Tier | Purpose |
|------|---------|
| **Curated** | Intentional “best” set for frontends and portable devices |
| **Archive** | ROMs not in curated — alternates, extras, completeness on demand |

Each platform has separate **curated master** and **archive master** destination paths.

**Membership (phased):**

1. MVP — manual marking or detection from curated master folder
2. v1 — LaunchBox XML path import
3. v2 — DAT playlists, region preferences (1G1R rules)

## Core workflows

### 1. Platform & location setup

Per platform: source scan folders (with optional location labels for removable drives and shares), curated master path, archive master path, file extension rules, archive scanning options.

### 2. Discovery scan

1. Walk source folders recursively
2. Record path, filename, size, modified time
3. Open `.zip` / `.7z` containers and enumerate inner ROMs
4. Group multi-file sets (`.cue` + `.bin`, etc.)
5. Compute SHA-1 hashes (background-friendly) — **deferred**; MVP uses synchronous hashing during scan
6. Upsert into SQLite; mark missing files when paths disappear (only for **available** scan folders — offline or disconnected locations are skipped without marking their files missing)

**Removable storage:** USB drives, SD cards, and network shares may be offline during a scan. Unavailable scan locations are skipped; previously cataloged files from those locations remain unchanged. Path availability checks for consolidation into curated/archive masters are deferred to the consolidation workflow.

**Scan all:** The desktop app can scan every platform that has enabled scan folders in one pass. The platform list shows per-platform status (scanning, complete, skipped, failed, cancelled) with color and icon indicators.

### 3. Identification

- **Phase 1:** filename + size heuristic
- **Phase 2:** hash match against imported DAT entries (clrmamepro format)

States: `unmatched`, `matched`, `ambiguous`, `verified`

### 4. Deduplication

Group by SHA-1 (fallback: normalized filename + size). Pick a canonical instance per group for consolidation. Scope per platform and tier.

### 5. Consolidation

1. Dry run — planned copies, skips, conflicts
2. Copy canonical sets to curated or archive master (original filenames)
3. Verify optional post-copy hash
4. Audit log in database

Default: **copy only** — never delete or move source files.

## ROM sets

Logical games are often multi-file:

| Format | Handling |
|--------|----------|
| CHD / ISO | Single primary file |
| CUE/BIN | Primary `.cue`, companion `.bin` files |
| ZIP/7Z | Container with inner ROM entries |

Consolidation copies the entire set together.

## Data model

See `src/ROMerator.Data/Schema/initial.sql` for the canonical schema.

Key tables: `platforms`, `scan_locations`, `files`, `archive_entries`, `rom_sets`, `rom_set_members`, `dat_sets`, `dat_entries`, `file_identifications`, `curated_membership`, `duplicate_groups`, `consolidation_records`.

## Solution layout

```
ROMerator/
  src/
    ROMerator.Core/       Scanning, hashing, sets, consolidation logic
    ROMerator.Data/       SQLite schema, entities, data access
    ROMerator.Desktop/    WPF UI
  tests/
    ROMerator.Core.Tests/
  docs/
    design.md
```

## MVP scope

**In:** platform setup, multi-folder scan, zip/7z enumeration, synchronous SHA-1 hashing, SQLite upsert + missing-file tracking, cue/bin grouping, dedup, tier-aware consolidation dry-run + copy, progress UI.

**Out:** background-friendly hash queue, DAT import UI, LaunchBox import, DAT renaming, auto region rules, CHD internal verification.

## Tech stack

| Component | Choice |
|-----------|--------|
| Runtime | .NET 9 |
| UI | WPF + CommunityToolkit.Mvvm |
| Database | SQLite via Microsoft.Data.Sqlite |
| Archives | SharpCompress |
