# ROMerator

Windows desktop app for discovering, cataloging, and managing large ROM collections. Scan folders and archives, group multi-file sets, find duplicates, compare collections, and keep curated vs archive libraries organized.

Built with **.NET 9**, **WPF**, and **SQLite**.

## What it does

- Import a root folder of platform subfolders (for example an [ES-DE](https://es-de.org/) ROMs directory or a LaunchBox Games folder)
- Scan loose files plus `.zip` / `.7z` archives, including disc formats such as `.chd`, `.iso`, and `.cue` / `.bin` sets
- Catalog files in a local SQLite database, including hashes used for duplicate detection
- Map collection folders to platforms using ES-DE system names
- Compare collections side by side, review statistics, and work with curated vs archive primary collections
- Skip unavailable removable drives and network shares without marking those files missing

Source files are never deleted or moved by default. Consolidation copies canonical sets into destination libraries.

## Requirements

- Windows 10 or later (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) to build from source

A self-contained portable build is also available (see [Portable zip](#portable-zip)) and does not require a separate .NET install.

## Setup

Clone the repo and restore packages:

```powershell
git clone https://github.com/dannyowelch/ROMerator.git
cd ROMerator
dotnet restore
```

### Run from source

```powershell
dotnet run --project src/ROMerator.Desktop/ROMerator.Desktop.csproj
```

You can also open `ROMerator.sln` in Visual Studio 2022 (17.8+ with the .NET 9 workload) and start the `ROMerator.Desktop` project.

### Tests

```powershell
dotnet test
```

### Portable zip

Publish a self-contained Windows x64 folder and zip it:

```powershell
.\scripts\publish-portable.ps1
```

Unzip `artifacts/ROMerator-win-x64.zip` and run `ROMerator.exe`. Recipients do not need the .NET SDK or runtime installed.

## Data location

The catalog database is stored at:

```
%LOCALAPPDATA%\ROMerator\romerator.db
```

That file is created on first launch. It is not checked into git.

## Project layout

```
ROMerator/
  src/
    ROMerator.Core/       Scanning, hashing, collections, consolidation
    ROMerator.Data/       SQLite schema, entities, repositories
    ROMerator.Desktop/    WPF UI
  tests/
    ROMerator.Core.Tests/
  scripts/
    publish-portable.ps1
  docs/
    design.md
```

See [docs/design.md](docs/design.md) for goals, collection tiers, and the data model.
