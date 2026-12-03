# Handoff: Second Light, after M5

Written 2026-11-27 when M4 was planned, updated after each group of
sub-tasks, last on 2026-12-03 with M6 b done (the work moved from the
Mac mini to the Windows laptop on 2026-12-01 and back to the Mac on
2026-12-02). Start the next session from this file.

## State

- Repository `domoarigatomrburato/second-light` (renamed from
  `DLSS5-Autopilot`, then `invidia-claritatis`), branch `main`. The rewrite is `main`; the Python app's last commit is the
  tag `python-reference` (b84e39c).
- The Python reference is tag `python-reference`; check it out read-only
  beside the repository as `second-light-reference` when a spec needs it.
- M0–M5 ticked in `docs/plans/rewrite.md`; M6 a and b done, c next. Gate
  green on macOS and on the Windows runner at 981995a: 5439 tests, 98.34%
  line coverage on Windows (98.49% on the Mac), floor 98
  in `coverage-floor.txt`; the Windows margin is thin, so read the CI's
  coverage after every push.
- **The tool is now Second Light** (renamed from Invidia Claritatis on
  2026-11-29; Decisions in `rewrite.md`); every name the tool gives is
  `second-light`, in the specs and in the code, and the projects and
  namespaces are `SecondLight.*`.
- **The purpose grew with the name** (Decisions, "Purpose"): a remaster stack
  per game, DLSS 5 its first layer; the other layers wait for parity in
  "After parity". The research notes behind it are Ale's doc "beyond DLSS 5"
  (https://claude.ai/artifact/2S6YrdFTk4EzEwq5ma9Lox, not in the
  repository).
- **Greenfield, never published:** nothing reads the reference's records,
  folders or settings, and no start-up cleanup of an old all-users layer
  exists. The specs dropped every compatibility rule of that kind.
- The `nvngx_dlssnr.dll` digests behind `DlssnrPins` were measured in
  `~/coding/claude-lab/dlssnr-digests/results.md` on Ale's Mac (not in the
  repository).

## Moving to the Windows laptop

From 2026-12-01 a Claude Code session on Ale's old gaming laptop (Windows 11
Home, i7-10750H, a power-limited **RTX 2070 Super**, sm 75, 16 GB) carries the
work: it can run the command line on real games and settle the specs' "to
verify on Windows" items directly. The Mac session stopped with everything
pushed.

**The laptop as set up (2026-12-01):** the clone is `D:\code\second-light` on
a Dev Drive (ReFS VHDX, Defender in performance mode); .NET SDK 11.0.100,
`typos` 1.52.2 and `gitleaks` 8.30.1 from winget; `gh` signed in. Two things
the gate needs unelevated that the runner (elevated) does not: **Developer
Mode** on (15 Core tests create symbolic links), and **`TEMP`/`TMP` at
`D:\tmp`**, shaped like the runner's (`gate.yml`); with the temp folder on C:
five crash-replay tests and one CLI test time out (gate 8.8 min against 3.1).
Games for manual checks go under `C:\Games`, not `Program Files`.

**Set up** (once, as the normal user, not elevated):

1. Clone `domoarigatomrburato/second-light`; set the local git author to
   Alessandro Burato <ale.burato@icloud.com>.
2. The .NET SDK `global.json` names; `typos` 1.52.2 and `gitleaks` 8.30.1 on
   the PATH (the versions `.github/workflows/gate.yml` pins).
3. `dotnet run gate.cs -- fix` once: it must pass as on the runner. Run it
   from a normal, unelevated terminal: as administrator the access tests
   behave differently.
4. The Python reference, when a spec needs it: a read-only worktree of the
   tag `python-reference` beside the clone.

**First checks with the command line** (`dotnet run --project
src/SecondLight.Cli -f net11.0-windows -- <args>`, or a published
`second-light.exe`):

1. `--version`, `--help`, then `"<game folder>" --check` on three or four
   real games of different APIs (a DX12, a DX11, a Vulkan one). `--check`
   writes nothing anywhere: check the `gpu :` line names the RTX 2080 and the
   driver (`nvapi64.dll`'s version), the `exe` and `arch` lines, the route
   list and the plan. Any line that reads wrong is a finding against the
   spec named in `docs/spec/cli.md`, not against the CLI's printing.
2. Then one install and its `--remove` on an unimportant game: snapshot the
   folder before (a hash of every file), install, start the game to see the
   overlay, remove, compare. The data folder is `%LOCALAPPDATA%\second-light`.
3. Ctrl+C mid-install: the folder must come back as it was.

**What the command line does not print yet** (b3 left them, Core has no
fact for them): the `shared` line, the HDR note, the "ships its own DLSS"
evidence line, the `dxvk` line, the `renodx` line, the outlook's reason,
download progress; `--own-fg` takes only a stored set's name (the import of a
downloaded `.dll` is a later sub-task). No log sink is wired
(`NullLoggerFactory`).

**Done on the laptop first: process images** (brief `m5-process-images.md`,
branch `m5/process-images`). The first unelevated gate failed one test: an
unelevated tool cannot open SYSTEM's or an elevated game's process, so
`WindowsProcesses` read `null` and `RunningGames` skipped a game run as
administrator (the reference's install check matched `tasklist` names, which
saw it). Every image path now comes from
`NtQuerySystemInformation(SystemProcessIdInformation)`, no handle, put back in
Win32 form by `VolumeRoots` (drive letters, then folder mounts, `Mup` as UNC).
It settles install.md's and watch.md's "To verify" rows on image paths (probe:
97 of 168 processes readable only this way, 0 differences on the 67 readable
both ways). Left, noted in review: a volume with both a letter and a folder
mount reports images under the letter while `ResolvedPath` spells the folder
mount as `\\?\Volume{guid}\` (as before); a pid reused between snapshot and
query (as before).

**Done on the laptop, 2026-12-02:**

- **b4** (brief `m5-b4.md`): `WindowsRunTests` run the command line as
  `CliRoot.Service(CliSeams)` composes it, through Windows' own processes,
  folder access, machine registry and free space, components from fixtures,
  signatures, card and user registry faked: two default routes installed
  and removed byte for byte, `--check`, Ctrl+C. `Cli.Tests` builds
  `net11.0` and `net11.0-windows` but runs one per host (Windows target on
  Windows, as `Windows.Tests` does), so the non-Windows `Host()` test runs
  only off Windows.
- **The first real install** (Battle Chasers: Nightwar, Unity 5.5, DX11 on
  the RTX 2070 Super; notes in `second-light-lab/2026-12-02-battle-chasers-install.md`):
  feeder installed, ReShade and both add-ons loaded, remove byte for byte,
  two real Ctrl+C rolled back with exit 130. Fixed from it: `--check` no
  longer repeats driver warnings as warnings; a Ctrl+C in the transaction
  throws `InstallCancelledException` with the note and the command line
  says how it ended; a stopped install's opening is printed once; deleting
  the last value of a current-user key deletes the key it leaves empty.
- **Measured since** (PresentMon 2.6.0 and `capture.cs` in
  `second-light-lab/tools`): 170 fps without the tool, 34 with the feeder's
  DLAA alone, 12 with neural rendering. The card line now says what DLSS 5
  costs per card family (gpu.md). A "DLAA only" choice for RTX 20 would not
  help: the feeder alone takes about 17 ms a frame.
- **The second real install** (Control Ultimate Edition, D3D12 with its own
  DLSS 310.2.1, route native; notes in
  `second-light-lab/2026-12-02-control-install.md`): `--check`, install
  refused while the game runs (the Battle Chasers "install passed with the
  game open" was a false alarm: the game had exited 36 s before), install
  and remove byte for byte (the game's `d3dcompiler_47.dll` moved aside and
  put back), `UserGpuPreferences` created and removed whole, Ctrl+C early
  and late (exit 130, the cancellation line). 56 fps without the tool,
  about 52 installed with neural rendering off, 11 with it on. Fixed from
  it: the uninstall says the graphics preference it puts back; the RTX 20
  cost line quotes Control too. A CLI test that timed out under the gate's
  load right after a build now runs behind a warm-up (`tests/SecondLight.Cli.Tests/WarmUp.cs`).
- **Lab notes on the laptop:** ReShade also loads into a launcher beside the
  game (Control's `Control.exe`), splitting its log into `ReShade.log` and
  `ReShade.log1`; the laptop's GPU clocks drift down as it warms, by more
  than a DLSS model costs, so A/B captures need a warm start and longer
  runs. Control's own DLSS: `m_bDLSSLegacyModel` in its `renderer.ini`
  picks preset F (CNN) or K (transformer), checked with NVIDIA's DLSS
  indicator (left on: `ShowDlssIndicator` in HKLM's `NGXCore`).
- **Next real install:** Wolfenstein II (Vulkan).
- **Working rules from Ale (2026-12-02):** no pull requests; commit and push
  straight to `main` after the gate, and check the CI run on `main`.

**Back on the Mac mini (2026-12-02):** the laptop's cooling cannot take
long sessions, so the work returned to the Mac (`~/coding/second-light`,
see "Where we worked before"); the laptop stays for short real-game checks.

**M5 c1 is on `main`** (the record's contract in `SecondLight.Core.Records`,
its replay read leniently; spec: install.md, "Reading it", "Two parts, read
to two standards"; brief `briefs/m5-c1.md`).

- **What it did** (an Opus implementer, `/simplify`, then `/code-review`
  at `high` on the Mac): the record types, reader, writer,
  `RecordJsonContext`, `RecordPaths`, `RecordNames`, `OwnedFiles` in
  `Records`; `ContentMarks` moved to `Executables`; the replay (route,
  choices, the game's bitness, API, kind) held as `JsonElement?` in the
  contract and written back unchanged, a JSON null included
  (`KeptJsonValue`); `Install/InstallReplay.cs` reads it (`Read` pure and
  cached, `IsUnknown` for an Installed record, `UnknownBeneath` also for
  the earlier install an open one rolls back to, `Onto` to write);
  `InstallRefusal.ReplayUnknown` (refused at the preview and before
  recovery), `VersionCheckOutcome.ReplayUnknown`, `GameView.RouteUnknown`
  (computed); the failure note names no route then; `UntrustedJson`
  shared with `GameState`; `Architecture/NamespaceDirectionTests` keep
  Records below Install, Games, Library, Graphics, Routes, Components.
  Format 1 unchanged: a test writes a record byte for byte as before.
  Gate on the Mac: 3500 tests, 98.24% line coverage.
- **Left from its review** (pre-existing): the version check says
  "nothing recorded to check" also for an Unreadable record and an open
  install; each wants its own text, worded in the spec first.

**M5 c2 is on `main`: format 1 frozen** (brief `briefs/m5-c2.md`; an Opus
implementer, `/simplify`, `/code-review` at `high`). 25 cases under
`tests/SecondLight.Core.Tests/Records/Format1/`, one folder each: the
record as written (`second-light.json`), the game folder before the run
(`files/`, plus `layers/`, `elsewhere/`, `links.txt`, `registry.txt` where
the case needs them) and `expected.txt`, behaviour only, no wording: what
the record reads to (entries, the replay and every choice, or which parts
are unknown), then the uninstall's or the rollback's outcome, the record
left, every file (SHA-256, read-only, modified time), folder, link and
registry value left. `Format1Tests` runs three rows per folder (reads,
written back byte for byte, uninstalls the same); full paths outside the
game folder are the tokens `<game>`, `<layers>`, `<elsewhere>`.
`wire-names.txt` pins the 127 enum wire names a record holds (from
`InstallRecord` and the replay's types), both ways: a new member fails
until its line is added. `RecordFormatTests` still pins a fresh write
through `InstallReplay.Onto` against the OptiScaler case. The cases were
written once by a throwaway generator and are never regenerated; the
folder is excluded from `typos` and is `-text` in `.gitattributes`.
Brief overrides decided in review: wire names limited to what a record
holds (not the failure note's enums), and `expected.txt` pins behaviour,
not report wording. Install.md gained the uninstall row for a file and its
backup both gone.

- **Windows run on `main`:** green (3634 tests, 98.06% line coverage); M5 c
  ticked in `rewrite.md`.

**M5 d: the DLSS update as a layer of the record.** The specs were rewritten
first (install.md "Layers", dlss-updates.md on the one record), checked by a
spike (`briefs/m5-d-spike.md`) and a spec review. Then two waves side by side:

- **d2 on `main`** (`briefs/m5-d2.md`): `SecondLight.Core.DlssUpdates`, a
  game's runtime files through the one `RuntimeWalk` (which now says when its
  budget stopped it), their versions, and NVIDIA's newest per family with
  each published file's own stamp, kept by tag in the per-user cache. Four
  host-neutral tests were added after the first Windows run fell to 97.97%.
- **d1 on `main`** (`briefs/m5-d1.md`): an entry's layer (`RecordLayer`,
  `dlss-update` on the wire, the DLSS 5 install's omitted), a record with no
  DLSS 5 install (`ReplayRead.None`), a plan that keeps the other layer, one
  path taken over by a route (preview line), taking back one layer as a
  transaction (`LayerTakeBack`, `CommitTail`), the game's-original-again
  backup rule, four new format-1 cases. Decided in review: removing DLSS 5
  goes through the old Uninstaller when no update entry exists; a take-back
  failure reports Windows' message; `ResolvedInstall.Outcome` keeps one layer
  branch (removing it broke `GraphicsPreferenceTests`).
- **d3 on `main`** (`briefs/m5-d3.md`): `GameService.Dlss` (`GameDlss`)
  reads a game's runtimes with their states, updates one game (an install
  transaction of the `dlss-update` layer, all or nothing) and restores its
  originals (the take-back, reported from what it decided); the guards; and
  `--dlss-update`/`--dlss-restore` with `--family` and `--anticheat-anyway`
  on the command line (cli.md, "The DLSS update"). A change Windows refuses
  now names its file in the failure note's cause (`ChangeRefusedException`);
  a take-back rolled back whole says "Nothing was changed". Left as is: a
  restore's full drive or held file keeps Windows' message
  (`TakeBackWordingTests` forbids install's "install again").
- **d4 on `main`** (`briefs/m5-d4.md`): `State/SettingsStore` over
  `settings.json` (folder lists by key, `dlss_hold` the only one typed; one
  per process through `ServiceHost.Settings`; its mutex named from its path),
  keep its own and its guard (`UpdateEligibility`, one rule for the single
  update and update all's choice), update all (`DlssUpdateAll`: the choice
  from fresh reads over one process snapshot, NVIDIA asked once per job,
  games one after another each under the job lock, a failed game counted and
  the pass going on, a refused lock stopping it with what was done), and
  `--kept-anyway`. Core builds with the trim and AOT analyzers: the tests run
  with JSON reflection on, so a call needing it passed them and threw in the
  tool. **Open:** reflection off in the tests too needs the 54 store-source
  tests (Epic, EA, GOG, Heroic) to build their fixtures without it; the
  Windows project's analyzers flag one CsWin32 site (IL2050).
- **e on `main`** (`briefs/m5-e.md`), the cross-cutting `/simplify` over
  M5's `src`, in two sub-tasks:
  - **e1, the install engine** (79fedd9, 7a2b8a7): `PlanKind` (route, DLSS
    update, the take-back's `TakeBackKind`) answers each kind's questions;
    `PlacedEntries` filters by layer before resolving links;
    `RecordPaths.Comparer`; `Uninstaller` is internal behind
    `LayerTakeBack`, its refusal shared with the format-1 runner;
    `FinishedRecordAsync` refuses once and never recovers beside a running
    game; restore goes through `LayerTakeBack.TakeBackAsync`; a restore keeps
    the outside entries of families not asked (`TakeBackKind.KeptOutside`).
  - **e2, the service, the DLSS jobs and the CLI** (9331369, e9484ba,
    213456b): `JobPieces` (records, sources, `TransactionParts` over one set
    of shared places, the refusals) under two factories, `InstallEngines` and
    `DlssEngines`; `LockedRuns` the one locked run, with the job names;
    `DlssRefusals` the one translation into a `DlssRefusal`, `JobWording`
    chosen by each engine; `UpdateEligibility` split (architecture, kept,
    running, then the walk, then anti-cheat), `KeptGames`; one folder
    normaliser, `PathParts.FullFolder`, behind `GameEntry.FullFolder` and
    `RecordFolder`; `DlssUpdateRequest.Allowed` a set of kinds (only
    anti-cheat and kept honoured); the CLI reads only the entry for
    `--remove`, `--dlss-update` and `--dlss-restore`
    (`ReadFolderEntryAsync`), and a cancelled uninstall reports what its
    record still lists (`UninstallCancelledException.Left`, `Failed`). Update
    all words a failure that escapes a turn in its cause's own words, without
    "Nothing was changed" (the guards may have recovered an open record).
    Each turn checks NVIDIA's files again: remembering them across turns was
    tried and dropped, since the lock is released between games and the cache
    entry can change.
- **Next:** the next real install, Wolfenstein II (Vulkan), on the laptop,
  when it is reachable; M6 goes on meanwhile on the Mac.

## M6 (diagnosis), in progress

**Paused for a cleanup, then stop.** After c0 (brief `briefs/m6-c.md`)
lands on `main`, a whole-tree cleanup runs before c1:

1. comments trimmed in `src` and `tests` to what names cannot say
   (`AGENTS.md`, "Comments"), one diff per project;
2. a cross-cutting `/simplify` over Core, split by namespace group;
3. `/improve-architecture` on `Install`, with Ale picking the opportunity.

Each phase ends with the gate and the Windows CI. After the cleanup the work
stops: c1 starts only when Ale says so.

Sub-tasks in `rewrite.md`; decisions in `docs/spec/diagnosis.md`, "Decided
questions". Carried into later briefs from a's review:

- **c's first step:** `ReportReader` reads the answers (started: ran, closed
  itself, never started, or none when the template line is untouched), the
  machine facts (layer on the machine's list, the tool elevated, the exe's
  flags), the anti-cheat fallback by exe name, and the record's state (none,
  installing, installed, removing; 438 and 956 settled in the reader) into
  what `Analyse` takes, and moves `WindowsFault.Utc` out of `inputs`; the
  cases are regenerated. Each rule resolves its verdict and finding kinds
  once, in `static readonly` fields, so an id typo fails on first use. No
  text takes an English fragment chosen by code as a placeholder: the six
  left after a (`install.disk-full`, `install.stopped-by-reason`,
  `install.net-stopped`, `driver.616-64-fault`, `remix.neural-never-started`,
  `unseen.addons-loaded-confirm`) are split by kind as their rules land, as
  a split `install.beside-launcher` and `process.starter` into `.named`.
- **c also:** `StillCompiling` (the feed) and the bridge's `Called` /
  `AskedNone` are judgements across kinds and are written as named rules in
  c, not read from the evidence; OptiScaler's scaling-ratio line
  `... UltraPerformance=refused` reads as `optiscaler.nr-failure` (cases 020,
  579; the reference's #20 was misled by it): a rule excludes it. `Analyse`
  runs off the caller's thread (`Task.Run`), so the readers stay synchronous
  where their I/O is.
- **e:** the built report prints facts, not sentences to infer them from (an
  `install record: unfinished | removing` line, the verdict id on the
  `**Diagnosis**` line); `ReportReader` keeps sentence matching only for the
  184 reference reports. The privacy scan's context-free patterns move into
  the production redaction pass, and the corpus test becomes
  `Redact(report) == report`.
- **e, from b:** each line kind carries its keep policy (`LineKind.Keep`),
  and `ExcerptReplayTests` proves that evidence built from the kept lines
  alone matches the whole session over the corpus. e's excerpt builder keeps
  by those policies and must keep that test green. MostFrames reads the
  newest `frame N` line, on the bet that the counter only rises within a
  session; if a report ever shows a reset, keep the highest line too.
- **Windows check of b:** the access-denied tests (OptiScaler `Logs` folder,
  the state store's listing, folder and DXVK presence) were written on the
  Mac and pass on the Windows runner at 981995a.

## Where we worked before

From 2026-11-30 to 2026-12-01 the work ran on Ale's Mac mini: the clone is
`~/coding/second-light`, the Python reference a read-only worktree of the tag
`python-reference` at `~/coding/second-light-reference`, lab notes in
`~/coding/second-light-lab`. The gate's tools are installed (.NET SDK of
`global.json` in `~/.dotnet`, `typos` and `gitleaks` from Homebrew): run
`dotnet run gate.cs -- fix` as the normal user, never as root (as root the 22
tests that check refused permissions are inconclusive and coverage drops under
the floor). Parallel sub-tasks run in hand-made worktrees beside the clone
(`git worktree add -b m4/<x> ../second-light-<x> main`). Windows checks stay on
Ale's machines.

## Next: M5

M4 is done. An architectural review at its end (Fable, 2026-12-01) kept the
engine as it is and reordered what comes next; Ale agreed. **M5** in
`rewrite.md` now starts with CI on Windows (a), the per-game service, the
job lock and the CLI pulled forward from M7 (b), and the record hardened for
the long run (c), before the DLSS update itself, rewritten as a layer of the
one install record (d; Decisions, "One install record per game folder").
**Where M5 stands (2026-12-02):** a and b (b1 to b4) are done; c1 (the
record's contract in `Records`, its replay read leniently) is on `main`
and so is c2 (format 1 frozen); d (d1 to d4) and e (e1, e2) are on `main`:
M5 is done.

- **a:** the gate runs green on Windows in CI (`.github/workflows/gate.yml`).
  The probes (`LoadedDllTests`, `ReadOnlyTargetTests`, `HeldFileErrorTests`)
  show a loaded DLL can be renamed aside, so backup by rename and hold until
  commit work; deleting it, renaming over it or opening it for writing is
  refused and taken for a held file. Host setup for tests lives in
  `TestBeds/Access.cs` and `TestBeds/HostFiles.cs`.
- **The runner's speed** (after a): the Core suite took 215 s on
  windows-latest against 62 s on the Mac and timed out at random. The temp
  folder sat on C: (14 ms per flush): the workflow now points TEMP at
  `D:\a\_tmp`, shaped like C:'s temp ACL, and `PlanBed` writes its component
  cache on first use; the default timeout is cooperative. Core runs in about
  50 s there now. The gate writes a `.trx` per test project, kept by CI only
  for a failed run.
- **b1:** `SecondLight.Core.Games.GameService` over one `ServiceHost` is the
  one way in (reads, preview, install, uninstall, version check, recovery,
  layer clean-up), all off the caller's thread; the shared places are wired
  into refusals, transaction and uninstall. The job lock is the named mutex
  `Local\second-light-job`, held on a dedicated thread per job, with a note
  in the data folder; an elevated holder gives `JobLockRefusedException`.
  `GameEntry.RecordFolder` is the one record-folder rule; a folder whose
  executable is gone finds its record below it through the state store.
- **b2:** `SecondLight.Windows` has `WindowsRegistry`, `WindowsUserRegistry`,
  `WindowsProcesses` (ToolHelp), `WindowsFolderAccess` (an open for adding
  files, no probe file) and `WindowsGpuReader` (DXGI), through CsWin32.
  `RunningGames` also matches a folder reached through a link.
- **b3:** `src/SecondLight.Cli` (assembly `second-light`, a console exe)
  over `GameService`: `CliRunner.RunAsync` (arguments, a host factory, the
  writers, a token) returns the exit code; System.CommandLine 3.0.0 with
  typed options, flags of arity zero, response files off; `CliRoot` composes
  the Windows seams and `WindowsKnownFolders`; Ctrl+C, Ctrl+Break and console
  close cancel. Core gained the texts and facts it needed:
  `InstallRefused`/`UninstallRefused.Text`, `InstallCommitted.FilesWritten`,
  `SettingNames` (the own-fg store and the names), `RouteOption.ReliabilityWith`,
  public `ApiNames`, `HostFolders.DataFolder`, `GameInstall.OffersInstallAnyway`,
  and the uninstall's lines reported as they are done.
  `tests/SecondLight.Cli.Tests` references `SecondLight.Core.Tests` for its
  beds (`coverage.config` leaves `*.Tests.dll` out); transcripts of whole
  outputs live under `Transcripts/`.
- **Watch:** line coverage on Windows is 98.07% against the floor of 98;
  Ubisoft's `InstallDir` with forward slashes is not yet made full
  (library.md, "To verify"); no full-disk probe.
- **Open, found in b2's review:** phase 1's per-file check (`FileLocks.Held`)
  opens for writing but never asks for the delete right a rename needs, so a
  file that can be written but not deleted passes phase 1 and is refused
  only at the rename, inside the transaction (which rolls back).
Plan each sub-task with a brief in `docs/plans/briefs/` (`m4-j3.md` and
`m4-h1.md` are the models). The review also suggested, for Ale to decide
once the Windows runner reports: a coverage floor per project, and a named
CA1506 waiver for the composition root.

Where j put things (`src/SecondLight.Core/Install/` unless named):

- **The staleness check** (j1): `VersionCheck.CheckAsync` over
  `VersionCheckRequest`s (install folder and `RouteFacts`), one
  `GameVersions` per game (outcome, items, files lines, the "update (n)"
  count, the summary). `ComponentResolution` is the one per-id table: the
  gather resolves each id, then fetches it; the check runs only the
  resolving half. `SourceAnswers` keeps the answers per check. The files
  line reads `InstallVerification`'s per-entry state (component entries
  only). M7 builds the requests as for an install and shows the answer.
- **The install as one call** (j2): `RouteInstaller` (public facade) over
  `RoutePhases`, which owns the order: survey and Agility read, phase 1,
  the gather, the plan over the gathered files expanded, the post-gather
  check (the record read again), the transaction. `PreviewAsync` gives
  `RoutePreview` and makes no request; `InstallAsync` gives
  `RouteRefused(Check, AfterGather)`, `RouteGatherFailed` or
  `RouteTransactionRan`. `RouteInstallRequest` derives the folders and the
  executable from `GameEntry`, the read settings and the components on
  access; a game the library judged unsupported gets that verdict first.
- **For M7:** the app reaches the engine through `GameService` alone; the
  engines are built per job by `InstallEngines` and `DlssEngines` over the
  process-wide `JobPieces`, the shared places already wired.
- **Disk flush:** `Storage/DiskSeam` is the install disk's (transaction and
  record writes); the beds pass the no-op `SimulatedCrashDisk.Seam`.
  `BoundedCopy` and `PartStream` flush for real. No ban on `FlushToDisk`
  (decided: it would need a suppression).
- **The layer manifest** is rewritten where `RegisterLayer` is built
  (`ReShadeBase`, Vulkan games, the game's bitness); a malformed one stops
  the gather before any write.
- **End-to-end tests:** `RouteInstallEndToEndTests` (one row per distinct
  plan signature of every route over `AgreementShapes`, rows derived at
  class init: preview equals install, byte-for-byte survival, a switch
  chain) and `RouteInstallReplayTests` (every write point of fresh
  installs, route switches, a graphics preference release and a Vulkan
  layer; beds with shared registrations are built per crash point).
- **Rollback of a fresh install** (j3a) goes through
  `RecordRemoval.RollBackAsync` and marks the record `RollingBack`
  (install.md's record table): whoever finishes it leaves the runtime logs,
  and a rollback that keeps an entry outside the game folder reports itself
  incomplete. `OutsideUndo` is the one undo of a record's outside changes;
  `HeldFiles.FinishCommitAsync` the one commit tail; `RunningGames.Of` the
  one running-game check.
- **Plans and gather** (j3b): `ComponentFailures.IsSourceFailure` (a disk
  failure stops the gather, a source failure drops the component);
  `Storage/TextEncodings` is the one encoding detector, byte-exact on
  write-back; `KeysOrOwnFile` takes the entry class from its caller; the
  runtime folder is computed once in `PlanDraft` (`RoutePlans.cs`);
  `RouteComponents.PlacesKrishRenodx` and `LoadsAnyRenodx`;
  `RouteFacts.OwnBesideExecutable` (a set) with `KeepsGameOwn`.
- **Names and infrastructure** (j3c): `ContentMarks` is the one proxy
  classifier, one scan with OptiScaler and Special K winning over ReShade:
  `ProxyAsync` for the survey, `IsAnyOfAsync` for the no-record uninstall;
  `Routes/RouteAddOns` is the one table
  of each route's add-ons, from which `KnownFiles.OurAddons` and
  `KnownNames.Ours` derive; `KnownNames.ByContent` and the DXVK log names
  derive from the proxy lists; `Install/InstallNames` holds the record
  name, the suffixes and the helper folder; `Storage/HeldFileRetry` is the
  one retry for a file another program holds (install, downloads, unpacking,
  the store); `ArchiveExtractor` takes a `TimeProvider`.
- **Decided in j:** a malformed release answer for an optional extra
  (`ReleaseGather.OptionalAsync`) is a warning and the install goes on;
  OptiScaler's frame-generation keys are taken back only when the previous
  install placed the FSR 3.1 libraries. Left on purpose: a per-route survey
  or a lazy `Ours` (the hash runs only for a listed path of matching size,
  and laziness would put IO into the pure `RoutePlans.For`); a
  `SurveyReads.Content` flag (config bytes and binary facts answer different
  questions); one pass for the Remix runtime's hash and fork reads (the fork
  scan stops early, the second read hits the page cache); reusing the
  post-gather check's `ResolvedInstall` in the transaction (it resolves
  the record again when it starts).
- **Writer exclusion:** the job lock (M5 b1) is taken by every writing
  entry point of `GameService`.
- **Watch:** a missing-folder test failed once in j2 and never again in 15
  targeted and 6 full runs.

Where h2–h4 put things (`src/SecondLight.Core/Install/Plans/` unless named):

- **Routes:** `FeederRoute`, `FeederConfigs` (ReShade.ini keys, the preset),
  `FeederCfg` (`dlss5-feed.cfg`), `StandaloneRoute`, `ShaderSteps`,
  `OtherReShadeIni`; `OptiScalerRoute`, `OptiScalerIni` (the keys a
  previous install chose taken back), `OptiScalerGather`, `UpliftRoute`; `RemixRoute`,
  `RemixRuntimeSwap`, `MultiFrameGeneration` (`LoaderFacts`, `LoaderName`),
  `KeysOrOwnFile`. `RoutePlans.For` runs `Own`/`Routed` (one case per route),
  then the MFG group, then the graphics preference.
- **Runtimes elsewhere than beside the executable:**
  `PlanDraft`'s runtime folder (one switch in `RoutePlans.cs`: the feeder's
  split layout `host64`, uplift `GITC-Uplift`) and `PlanDraft.Runtime(name)`;
  `PlanDraft.Splits` for the feeder's split layout.
- **Shared helpers:** `PlaceFile.Generated(path, class, bytes)`;
  `CleanUpSteps.Aside` (repeats dropped); `PlanFiles.Holds` (`bool?`, null in
  the preview: the boundary shader, OptiScaler's FSR libraries and shipped
  ini); `KeyValueText.SetChosen` (a choice put back writes the default) and
  `IsCommaDecimal`; `ReShadeIni.SearchPaths` appends ours after the person's;
  `ReleaseGather.OptionalAsync` for extras the install carries on without.
- **Patterns:** `PlacePattern.Excluded` and `Renamed` (OptiScaler's DLL under
  the proxy name); before its download a pattern covers earlier files only
  when the previous record lists its component.
- **The survey:** its rows live in `SurveyedNames` (a path listed twice gets
  its reads OR-ed); `SurveyRequest.Executable` and `RemixRuntime` are
  required (M7 states them), `OtherInstallFolders` empty until M7;
  `SurveyReads.RemixFlavour`; `FolderSurvey.HoldsOptiScaler`, `Foreign`,
  `NamedPreset`, `Loader`, `RemixFolder`.
- **The record:** a new plan step `LeaveEntry` releases a file to its owner
  (on disk, off the record); the header records only components whose bytes
  the plan places or keeps. `GatheredRefusals.OverSurvey` beside `For`.

Open points from h2–h4:

- **Spec gaps** (routes.md, remix.md): in the feeder's split layout `host64\`
  always gets `nvngx_dlss.dll` and the build dial shows ("keep the game's
  own" protects only the file beside the executable); a ReShade.ini naming
  another preset: that preset is edited when below the install folder, else
  ours is named with a note; `host_window` put back as 0 (neither spec nor
  reference names a default); a missing or unreadable `.trex\d3d9.dll` is
  refused whatever the swap (remix.md's table reads unreadable as "none").
- **M7 wiring:** `SurveyRequest.Executable`, `RemixRuntime`,
  `OtherInstallFolders` (feeder only), `GatherRequest.OwnFrameGenerationStore`
  (all now through `RouteInstallRequest`); derive
  `RouteFolderFacts.LoaderNameFree` from `MultiFrameGeneration.LoaderName(...)
  .CanGoIn`. The route list's reliability ignores the Remix swap; only the
  install's warning and note follow it.
- **To check:** the fallbacks `OptiScalerIni` writes when the package's
  ini lacks a key (`auto`, `0`, `false`) against a real `OptiScaler.ini`; the
  HDR minimum stays a warning (GpuFacts has no display HDR state).
- **Known, left:** feeder → standalone leaves an empty `host64\` (uninstall
  removes it); a new `dlss5-feed.cfg` is LF, new `.ini` files CRLF; the
  OptiScaler preview shows a pattern line (no kept-download row: the cache
  name cannot tell builds apart); `ComponentAgreementTests` cannot cover a
  gathered component left unplaced (MFG skipped, loader reused, no swap).
  `typos --write-changes` misreads the plural of VORT as a typo: write
  "VORT's" or "the VORT shaders" in names.

Where h1 put things (`src/SecondLight.Core/Install/`):

- **Survey rows:** `Plans/FolderSurvey._looked` lists every file a plan may
  look at, as `(relative path, SurveyReads)`; `Plans/SurveyedFile` holds
  ours, proxy content, architecture and version, read once. A route needing a
  file's facts adds a row and reads `survey.At(path)`.
- **Components agree:** `PlanDraft.Needs(id)` asks `RouteComponents.For`;
  `ComponentAgreementTests` checks plan and gather over every route and the
  bed's game shapes.
- **Patterns:** `PlacePattern(Path, Component, MemberFolder)`;
  `Plans/PatternExpansion` makes the files from `GatheredFiles` (members
  recorded by every gather path that unpacks a package, `AddMembers`) or, for
  the preview, `KeptPackages` (the newest kept download listed, a row in
  `PatternComponents.KeptDownloads`). A pattern left after the gather refuses.
- **The post-gather check:** `GatheredCheck.CheckGatheredAsync` beside
  `InstallRefusals.CheckAsync`. A caller runs phase 1 over the preview plan,
  the gather, the plan again over the gathered files and expanded, this check,
  then `InstallTransaction.RunAsync`. `GatheredRefusals.For` is the one entry
  point (feeder build, uplift's ReShade wired).
- **Config edits:** `SetConfigKey(Path, Section, Key, Value)` →
  `ConfigEdits.cs` (`ConfigSteps`: one parse and one rewrite per file;
  `ConfigEditUndo`: grouped per file, never deleting). The edit is
  `IniText.SetOwned`/`Restore` (remix.md: first line replaced, duplicates
  dropped as `DroppedLine` with their endings, the missing final newline
  recorded). Recorded in `ConfigEdits`, never `Entries`; a reinstall that
  changes the value chains the earlier edit (`ConfigEdit.Earlier`); a
  released key goes through `SharedRelease.ConfigEdits`. The file must exist:
  a plan that needs a new one places a generated file. Rewrites keep the
  file's attributes, read-only included (`WriteFile.KeepingAttributes`).
- **Open points:** a trailing comment on an edited line is dropped while the
  edit stands; `Releases.Leftover` compares relative paths when the previous
  and new game folders differ; a rollback whose own undo cannot rewrite the
  file leaves the new value while the record says the old one; the
  `Set`/`SetOwned` pair in `IniText` stays (one `Set` would need five layout
  switches). A drive filling at the commit of a reinstall over the same
  add-on left `some.addon64.second-light-held` behind in an h1 test
  (fixed in j2: the rollback took the entry as carried over).

Where g2 put things (same folder):

- **One rule for clean-up:** `PlanDraft.Plan()` drops a `MoveAside` whose path
  a `PlaceFile` of the same plan targets (placing backs up what is there), so
  `CleanUpSteps` lists every ReShade copy and knows no route.
- **`ReShadeIni.Of(draft, own)`** writes the shared keys; a route passes its
  own edits (`ShortFuseRoute.Ini`). The feeder's `DLSS5_MV_PROVIDER` and the
  search paths of feeder, standalone and uplift go the same way.
- **`KeyValueText`** beside `IniText`: sectionless `key=value` files, lenient,
  ordered, the comma-or-full-stop number (#69), written back in the encoding
  read. `dlss5-feed.cfg` reuses it; `BridgeConfig` holds only the bridge's
  stamp and carry-over policy.
- **DXVK** (`DxvkSteps`, `SourceEngine`) covers D3D11, D3D9 (Source engine's
  `bin` folders) and D3D8 already: the feeder only calls it.
- **Known executables** (`NeedsDxvk`, `StartsHookOff`) live together in
  `RouteComponents`; `UsesReframework` is the one REFramework rule.
- **A release asset placed under a stable name** declares it in its source
  (`ExpectedFile.PlacedAs`, the bridge's), never in the gather.
- **The refusal plumbing:** `RefusalRequest` takes the game's `RouteChoice`;
  `Route` comes from the plan's header, `Option` from `RouteChoice.OptionOf`.
  `RouteInstallRequest` builds it.
- **Decided:** the renodx route takes ShortFuse's newest build with no
  choice; the `renodx-dlss5` build row is not shown there (routes.md's two
  settings tables still list renodx for it, and list neither `ofa_grid` nor
  `ofa_perf`: spec gaps to fix in the spec). An ofa setting put back to
  default writes the bridge's default when the previous install chose one,
  and keeps a hand edit otherwise.
- **To check:** the member name inside a real `renodx-dlss-SF-*` zip (the
  gather expects `renodx-dlss.addon64`; the reference took the first
  `.addon64`). Under DXVK each placing backs up then writes its own file, so
  backups are not all made before the first DLL as the spec says; rollback
  covers it. Skipped on purpose: parallel release lookups in the gather,
  hashing only the DXVK DLLs the plan places.

Where g1 put things (`src/SecondLight.Core/Install/Plans/`):

- `FolderSurvey` reads the folder once (names by relative path, config bytes
  through `Content(path)`, proxy content by `ContentMarks`, previous record's
  entries and components); `RoutePlans.For(request, survey, files)` is pure.
  `PlanRequest.Facts` must come from runtimes read **with** the record
  (`GameRuntimesReader` leaves our own files out).
- `PlanGather` resolves and fetches into the cache: a handler map for
  reshade, renodx, dlssnr, dlss, dlssd, and a generic path
  (`ReleaseGather.ComponentAsync`) for ids `ComponentSources` resolves, with an
  empty "generic ids supported" set g2 fills (upstream, bridge, dxvk,
  reframework). Other ids throw `NotSupportedException`; so does a native plan
  through DXVK until g2.
- `PlanFiles`: `GatheredFiles` (cache paths, facts hashed once; pinned
  `dlssnr` facts from the pin's digest) or `PreviewFiles` (names only,
  `PendingSource`; the transaction refuses a plan that `NeedsGathering`).
- `IniText` edits config files in place (keeps every other line, the BOM,
  UTF-16, the line endings); `ReShadeIni` writes `ReShade.ini`.
- `Routes/RouteAddOns` (`Of`, `PurgedOn`, `All`) is the purge table, read by placing and purging.
- The proxy name taken by DXVK, REFramework, Special K or anything not ReShade
  refuses in phase 1 (`FileRefusals.ProxyTaken`, `BlockerKind.ProxyTaken`); a
  hand-installed OptiScaler is moved aside with its companions.
- On Auto, a pinned `dlssnr` build whose pin excludes the card is skipped
  before it is downloaded.
- Settled: the overlay key stays per game in `RouteSettings` (the app fills in
  its one global value, M7); `ComponentRelease` takes its `CatalogEntry`.
- **To check on Windows:** the content marks (ReShade, OptiScaler in UTF-16,
  DXVK, REFramework, "SpecialK") against real DLLs: an injector naming
  ReShade must not pass for it.

**Waiting on Windows:** `dotnet test --project tests/SecondLight.Windows.Tests`
has been built but never run (it runs only on Windows). It checks the struct
layouts of `Signatures/NativeMethods`, the `.part` name and the signer read.
Not covered by a test: the cache-only chain build on a clean install and the
second `WinVerifyTrust` without revocation (net.md, "To verify").

Where things are:

- **The record** is `Install/InstallRecord`, read and written by
  `Install/InstallRecords`; which files are ours is `Install/OwnedFiles`.
  Entry states include `Held` and `Restored`; an open record carries the
  install it replaces as `Previous`; a committed one may carry `Releasing`
  (registrations and graphics preferences of the replaced install not yet
  released, retried by the next transaction without counting as a recovery).
- **The transaction** is `Install/InstallTransaction` (`RunAsync`,
  `RecoverAsync`, `CleanUpLayerFilesAsync`). A plan (`InstallPlan`: groups
  of `PlaceFile`, `MoveAside`, `CreateFolder`, `KeepEntry`, `PlacePattern`,
  `RegisterLayer`, `SetGraphicsPreference`) is resolved by `InstallResolver`
  into `ResolvedInstall`, which the transaction executes exactly. A previous
  entry the plan neither places, moves aside nor keeps is held and goes at
  commit.
- **Refusals and the preview** (f): `InstallRefusals.CheckAsync` gives an
  `InstallCheck` (blockers, warnings, the resolved plan);
  `InstallPreview.Of(check).Lines()` reads it. Each `InstallAction` states its
  preview lists and its `outside:` line. Route settings are typed
  (`Routes/RouteSettings`, one rule table in `ShownSettings`); route facts
  come from `RouteFacts.Of`.
- **Uninstall** (e) is `Install/Uninstaller`; with no usable record,
  `KnownNamesCleanup` (a damaged record kept as `.corrupt`). "Verify" is
  `InstallVerification.VerifyAsync`.
- **Signatures** (k): `ISignatureVerifier.CheckAsync` reports a
  `SignatureCheck` (status, signer, Windows' detail); `Net/Verifier` decides
  (`NotSigned`, `WrongSigner`, `SignatureInvalid`). The Windows
  implementation is `SecondLight.Windows/Signatures/AuthenticodeVerifier`; M7
  passes it to `DownloadCache` in `CompositionRoot`.
- **Outside the game folder** (i): `SharedPlaces` (HKCU registry, the
  machine's for reading, the layer folder) is null everywhere until M7 wires
  it in `CompositionRoot`, so a plan with layer or preference steps is
  refused today, by the preview and the transaction alike. Undo goes through
  `IOutsideWork.For(disk, installFolder)`; dependents come from the records
  the per-game state store names. M7 also calls `CleanUpLayerFilesAsync` at
  start, and must give `InstallRefusals.Shared` the same places as the
  transaction.

Still open, and rules every plan keeps:

- `ResolvedInstall.Steps()` does not predict the release steps at commit;
  the crash-point replay counts write points from an uninterrupted run.
- The preview's held-layer-file refusal reuses `RefusalLocked`, whose
  "often the game's launcher" hint is off for a layer DLL.
- A plan names every previous entry it keeps with `KeepEntry` (or hands it
  to its owner with `LeaveEntry`); anything it forgets is removed at commit.
- A `ComponentRelease` for an id with several catalog rows (`dlss`, `dlssd`,
  `dlssg`, `optiscaler`) must carry its row: `ComponentLayout` and
  `ReleaseAssets` look rows up by id, and `ComponentCatalog.Of(id)` refuses
  such ids.

## How we work (binding, besides AGENTS.md and the plan's Decisions)

- Replies to Ale in Italian, short; code, docs, commits in English.
  Commits as ale.burato@icloud.com, trailer
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Maximum autonomy; no polling; minor calls decided and reported.
- **Implementers by complexity, never below Sonnet high:** Sonnet high for
  small mechanical changes, Opus medium for moderate, well-specified
  sub-tasks, Opus high for complex ones. No blanket Sonnet default to save
  quota: on real logic its output ends up rewritten.
- **Shared infrastructure first.** Plan the milestone so the pieces every
  sub-task needs (memories, helpers, exception kinds, test beds) land in a
  first, sequential sub-task. Parallel sub-tasks then reuse them; in M3,
  parallel implementers solved the same problem three to six ways.
- **Review per sub-task, on small diffs.** Size each sub-task so its diff
  stays at a few thousand lines at most, and run `/simplify` (fixes gated)
  then `/code-review` at `high` on it before merging. At the end of the
  milestone run one narrow cross-cutting `/simplify` (reuse and altitude)
  over the whole milestone. M3 was reviewed once over about 15k lines and
  needed two `/simplify` rounds plus a third after the namespace split.
- One brief per sub-task in `docs/plans/briefs/` (`m4-h1.md` is the
  model; the scratchpad does not outlive a session): context and spec sections to
  read, settled design, tests first, the stop sentence, checks
  (`dotnet test --project ...` while iterating, `dotnet run gate.cs -- fix`
  once at the end), report with the tree fingerprint. Review each diff,
  recompute the fingerprint, commit per sub-task.
- Independent sub-tasks may run in parallel in hand-made worktrees
  (`git worktree add -b <branch> ../second-light-<x> <commit>`); LSP does
  not answer there, use grep and ast-grep.
- Internals are tested through `InternalsVisibleTo`; nothing becomes public
  for tests.
- Stores and similar knowledge: follow Playnite (MIT) where it applies;
  GPL code may be read, never copied. Only MIT-compatible packages.

## Manual checks

- **Low end:** the laptop's RTX 2070 Super (sm 75) is the card the `dlssnr`
  label preference and the steering rules treat differently: check installs
  there.
- **Windows:** the "To verify" sections of the specs (`gpu.md`, `net.md`,
  `pe.md`, `library.md`, `install.md`, `watch.md`, `cli.md`) are checkable on
  the laptop now: Authenticode signers of the real downloads, the cache-only
  chain build, the content marks against real DLLs, the image path of a
  protected game, Ubisoft's `InstallDir` form, the delete right phase 1 does
  not ask for (above).
