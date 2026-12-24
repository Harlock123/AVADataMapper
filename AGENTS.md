# AGENTS.md

Notes for anyone, human or AI agent, changing this code. `README.md` covers what the program does; this file covers
how the code is put together and the rules that keep it working.

## What this is

A data migration mapper in C# on .NET 10 and Avalonia 11.3: it reads an old database's schema and a new one's (live
catalogs of SQL Server, PostgreSQL and SQLite, or DDL scripts), and keeps a mapping (`.dmap`) of how each new table and
column is filled from the old. It is the step between rebuilding a system (AVALegacyLens, AVAUIDesigner) and proving
the rebuild matches (AVAParityCheck). It profiles the old data, dry-runs and runs the migration under a journal (rerun,
roll back), writes the script, the parity suite and the sign-off report, and has an AI Chat (F12) and an MCP server
(`--mcp`, `--mcp --attach`, `--http`, port 8778), with values masked for agents unless the person allows them.

## Commands

```bash
dotnet build AVADataMapper.slnx
dotnet test AVADataMapper.slnx
dotnet run --project src/AVADataMapper [map.dmap]
dotnet run --project src/AVADataMapper -- --mcp --root samples   # the MCP server with no window (--attach: the open one)
cd samples && python3 make_samples.py        # remakes the sample databases (deterministic: tests count their rows)
MAPPER_SHOTS=Screenshots dotnet test --filter Screenshots          # the README's pictures, headless
MAPPER_TEST_MSSQL="Server=localhost,11453;User Id=sa;Password=…;TrustServerCertificate=True" \
MAPPER_TEST_PG="Host=localhost;Port=15452;Username=postgres;Password=…;Database=postgres" dotnet test   # live servers
MAPPER_PARITYCHECK=~/RiderProjects/AVAParityCheck dotnet test --filter HandoffTests   # AVAParityCheck passes the suite
```

`dotnet test | head` stalls: write the output to a file and grep it. The live tests make a database of their own
(`mapper_test_…`) on each server and drop it after; throwaway containers for them:

```bash
docker run -d --name dm-postgres -e POSTGRES_PASSWORD=… -p 15452:5432 postgres:18
docker run -d --name dm-mssql -e ACCEPT_EULA=1 -e MSSQL_SA_PASSWORD='…' -p 11453:1433 mcr.microsoft.com/azure-sql-edge:latest
```

## Layout

- `src/AVADataMapper.Core/`: no Avalonia.
  - `Schema/`: `SchemaModel` (`Dialect`, `DataType` with its `TypeKind`, `Column`, `ForeignKey`, `Table`,
    `DatabaseSchema` with `LoadOrder`), `DdlReader` (T-SQL through ScriptDom; PostgreSQL and SQLite through a small
    parser of CREATE TABLE and ALTER TABLE … ADD CONSTRAINT; `Guess` says which dialect a script is in), `Catalogs`
    (live catalogs: SQL Server's sys views, PostgreSQL's pg_catalog, SQLite's pragmas; never a row), `SchemaFiles`
    (a SQLite file or a DDL script) and `SavedConnections` (connection strings by name, in the settings folder).
  - `Mapping/`: `MapFile` (the `.dmap`: `Side`, `TableMap`, `ColumnMap` with its `ColumnKind` and `Certainty`,
    `Decision`), `Transforms` (what a column map does to an old row's values, then `Fit` to the new column: type, length,
    precision, nulls; a value or a reason the row is rejected), `Expression` (the mapping's own small expression language
    for filters and computed columns: not SQL, checked when written), `MapChecks` (M rules: the mapping against both
    schemas before any row is read), `Names` (names as words: prefixes dropped,
    abbreviations spelled out, synonyms read the same), `Evidence` (an AVALegacyLens `.lens` read as plain JSON: who
    writes and reads each column, its rules tied to the columns their words name, dead tables), `Suggester` (fills a
    mapping's gaps: tables by name and columns, columns by name and type, keys through foreign keys, lookups into code
    tables, splits of a name column; each sure, likely or guessed, with its reason), `Coverage` (what's filled, what's
    required and empty, what's suggested, what's old and not read or dropped).
  - `Data/`: `Rows` (reading an old table's rows in key order; `OpenSide` opens a side's SQLite file or saved
    connection), `Profiler` (nulls, blanks, lengths, shapes, commonest values, ranges, and the date formats text holds),
    `Engine` (makes every new row in load order through the filter and transforms, checks it as the new database would:
    foreign keys and codes, unique keys, its checks; keeps the key map; rejects with every reason, rows that point at a
    rejected one naming its first cause; skips rows an earlier run put in; writes to an `IRowSink`), `DryRun` (the engine
    with a `CountingSink`), `Migrator` (the engine with a `MigrationSink`, under the `Journal` it keeps in the new database:
    avadm_runs and avadm_keys; reruns pick up from it, `Rollback` takes out exactly one run's rows).
  - `Handoff/`: `ScriptWriter` (the migration as INSERTs for an empty database, keys written out, rejects listed),
    `ParityPlan` (an AVAParityCheck suite: per new table, a CSV of the rows the mapping makes against a query of the new
    table, both keyed on the old key through the journal, parents compared by their old keys), `MigrationReport` (the
    sign-off report, HTML or Excel: counts that add up, rejects by old key, every column's mapping, decisions, checks).
  - `Session/`: `MapSession` (everything done to a mapping, with its undo history: the window and agents both work
    through it, so an agent's change is one undo step the person can take back), `Mask` (values as agents see them:
    letters kept as the first one and stars, digits as 9; numeric keys stay; code-like columns stay readable).
- `src/AVADataMapper.Mcp/`: the MCP server (no Avalonia). `MapperTools` (the tools, on a `MapSession` through
  `IExplorerHost`), `MapperTools.Orchestration` (batch, recordings, saved steps, checkpoints of the mapping's JSON),
  `Recipes` (the prompts), `Hosting` (headless and window sessions), `LiveBridge`/`LiveListener` (the pipe to the open
  window), `NetworkListener` (HTTP with a token, port 8778), `McpCommandLine` (`--mcp`), `Workspace` (the working folder:
  agents only ever write new files in it).
- `src/AVADataMapper/`: the window, built in code (`MainWindow.cs`: the trees, the mapping tab, undo;
  `MainWindow.Suggest.cs`: suggesting, confirming, the scan as evidence, the Coverage tab; `MainWindow.Checks.cs`: the
  Checks tab and the Try box; `MainWindow.Run.cs`: the Profile tab (and Use These Formats, Make Code Rows) and the Dry
  Run tab; `MainWindow.Migrate.cs`: the Migrate tab, the runs and rollback, the script, the suite and the report;
  `MainWindow.Parts.cs`: the
  hooks later parts fill; `MainWindow.AI.cs` and `MainWindow.Agents.cs`: the AI menu, the doors and the view as agents
  see it; `Agents/`: the AI Chat, its settings, `--mcp` and `ViewPainter`; `ConnectDialog.cs`).
- `tests/AVADataMapper.Tests/`: xUnit v3 on Avalonia.Headless. `LiveDatabases.cs` has the opt-in live servers.
- `samples/`: an invented legacy clinic database (`old/`: SQL Server DDL and rows, and a SQLite copy) and its rebuild
  (`new/`: PostgreSQL DDL, a SQLite copy), from `make_samples.py`; `clinic.dmap` maps one to the other.
  `old/code/` is the legacy program's (invented) VB.NET that uses the old database, and `old/clinic-old.lens` is
  AVALegacyLens's real scan of it with the old schema (its `root` set to ClinicOld): scan a folder holding `code/` and
  the T-SQL schema, without the rows script, whose INSERTs would make every column look written.

## Rules that keep it working

- **Core stays free of Avalonia.**
- **Schemas are read from catalogs and DDL, never from rows.** Reading rows is for profiling, dry runs and migrations.
- **A mapping never holds a connection string.** Sides name a file or a saved connection ("old", "new");
  `SavedConnections` keeps the strings in the settings folder, readable by the owner only.
- **A `.dmap` writes the same way every time** (`MapFile.ToJson`), so it diffs well in source control.
- **Every change to the mapping is one undo step** (`MainWindow.Change`), suggestions included.
- **Suggestions never change what's mapped.** `Suggester` only fills gaps, marks everything it adds sure, likely or
  guessed with a reason, and a person confirms it. Evidence makes a suggestion likelier; it never confirms one.
- **A window test that fails leaves its window open, and Avalonia's reset then fails with `fonts:SystemFonts`,** which
  hides the real failure and breaks the tests after it: close windows in `finally`.
- **A migration only writes where it's allowed to.** `MigrationSink.Begin` refuses a table holding rows the mapping
  didn't put there; every row it writes goes in the journal, and rollback deletes only journaled rows. Never add a path
  that updates or deletes rows outside the journal.
- **The parity suite is proved in AVAParityCheck.** `MAPPER_PARITYCHECK=…/AVAParityCheck dotnet test --filter HandoffTests`
  runs it there (its `--run`, exit 0): run that after changing the suite's format or the journal.
- **The dry run and the migration are one engine** (`Engine.Run`), with a different sink: what the dry run says is
  what the migration does. The dry run reads the old database and writes nothing anywhere.
- **One transform, everywhere.** The Try box, the dry run, the migration and the parity plan all go through
  `Transforms.Apply`, so what's tried is what's done. Expressions are the mapping's own language, never SQL passed to a
  database.
- **Agents see values masked unless the person allows them** (`Mask`; AI › Let AI Agents See Values, `--real`,
  `--mask`). Every tool's answer says `values_masked`. Schemas, mappings, checks and the old code's evidence are not
  values and are shown in full. A tool that returns old-database values must mask them; the no-leak test
  (`AgentTests.No_tool_result_carries_…`) calls every reading tool on the samples and looks for every person's value:
  add a new tool to it.
- **Agents propose, people decide.** What an agent maps is marked likely ("Proposed by an AI agent"); `confirm` asks the
  person in the window; `migrate` and `roll_back` run only in the open window after the person's yes; the script and
  the parity suite (they hold the data) need values allowed.
- **The AI Chat is a copy** of AVAModeler.Chat's (as in the other AVA apps): fix a chat bug in all of them.
- **No real data in the repository.** Every person, payer and number in the samples is invented.
- **The icon** is drawn in `src/AVADataMapper/Assets/Icon/AppIcon.svg` (and `AppIcon-small.svg` for 16 to 24 px);
  run `Assets/Icon/make-icons.sh` after changing either and commit the `.ico`, `.png` and `.icns` it writes. Every
  window gets the icon from a style in `App.cs`, so new windows and dialogs need nothing. The macOS builds are made on
  a `macos-15` runner: `build.yml` puts the program in `AVADataMapper.app/Contents/MacOS` with
  `packaging/macos/Info.plist` (`__VERSION__` from `Directory.Build.props`), seals the bundle with an ad hoc
  `codesign`, and starts the arm64 one with `--version`. CI checks every Windows `.exe` embeds the icon
  (`tools/check_exe_icon.py`) and every program is one self-extracting file (`tools/check_single_file.py`); keep both.
  `--version`/`-v` prints `AVADataMapper <version>` with no window. On Linux, `AVADataMapper install-desktop` (`DesktopEntry.cs`, run by
  `Program` before any window) writes a desktop entry whose `StartupWMClass` is the window's X11 class, `AVADataMapper`.

## Making a change

- Run `dotnet test` after any change.
- Pushes to `main` publish builds to the rolling `latest` pre-release; a `v*` tag makes a proper release, its notes
  starting with `packaging/release-install.md`. Each build job attaches its own file to the release (no Actions
  artifacts: the account's artifact storage is full).
