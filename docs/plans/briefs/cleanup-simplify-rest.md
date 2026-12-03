# Brief: the cleanup, phase 2, the rest of Core, the CLI and Windows

Phase 2 of the cleanup in `docs/plans/handoff.md`. A `/simplify` review over `src/SecondLight.Core` (`Diagnosis`, `Net`,
`Graphics`, `Archives`, `Games`, `Executables`, `Records`, `Storage`, `State`, `Platform`, `Gpu`), `src/SecondLight.Cli`
and `src/SecondLight.Windows` found about 55 findings. This brief keeps the local ones. The architectural ones (how
`Install` and `Games` carry failures, other installs, shared places, unready games, records and warnings) go to phase 3,
`/improve-architecture` on `Install`, and are listed at the end so nobody fixes them here.

Starts from `main` after part W of `cleanup-simplify-b.md` is merged. Two parts run side by side, on files that do not
overlap:

| Part | Worktree, branch | Owns |
| --- | --- | --- |
| X | `../second-light-smp-x`, `cleanup/simplify-x` | `Diagnosis/`, `Graphics/`, `Executables/`, `Gpu/`, `Records/`, `Storage/VersionedJson.cs`, `Library/GameNames.cs` (X10 only), the `Install/Plans` INI constants (X9 only) |
| Y | `../second-light-smp-y`, `cleanup/simplify-y` | `Net/`, `Archives/`, `State/`, `Platform/`, `Games/` (Y-items only), `Routes/ShownSettings.cs` (Y7 only), `src/SecondLight.Cli`, `src/SecondLight.Windows` |

Each part also owns the tests of the code it changes.

Paths are under `src/SecondLight.Core/` unless they start with `src/`. Line numbers are those the review saw; re-find each
place by its name.

Rules for every part:

- Work only in your worktree. Do not edit `docs/`. LSP does not answer in worktrees, so use grep and ast-grep.
- Local gate on macOS: never as root. The .NET SDK of `global.json` is in `~/.dotnet`; `typos` and `gitleaks` come from
  Homebrew.
- Run tests with `DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.
- Git author: Alessandro Burato <ale.burato@icloud.com>.
- Keep temporary files in your own scratchpad subfolder.

## The rule for every item

**Behaviour does not change**, unless the item says it does. A test that pins the behaviour passes unchanged. Where a
member only tests read is removed, the tests move to what production reads; they are not weakened. Comments follow
`AGENTS.md`, "Comments". `CA1506` stays 40 per class and 20 per method: an item that cannot stay within it without a
clean split is skipped and reported. Nothing becomes public for tests. Windows APIs stay in `SecondLight.Windows`.

## Part X

- **X1. `LogLine.Text(name)` and `LogLine.Trimmed(name)`**, the group or empty. They replace:
  - the private `Text`, `Trimmed` and `Detail` helpers of `FeedLog`, `BridgeLog`, `ReshadeLog`, `UpliftLines`, `HostLog`
    and `StandaloneLog`;
  - the inline `line.Group("x") ?? string.Empty` lambdas in `DecisiveKinds`, `RemixLog`, `OptiScalerLog`,
    `UpstreamLines` and `BridgeEvidence`.
- **X2. Dead code:**
  - `SessionLines.Empty`;
  - `LineKeep.First` and `KeepRule.First`, with their arm in `ExcerptReplayTests`;
  - the double blank line in `LineKind.cs`.
- **X3. Carriage returns handled once.** `LogText` already normalises CRLF, so:
  - `LogSessions.Last` drops `Line`'s `'\r'` strip;
  - `SessionLines.Of` drops `TrimEnd('\r')`;
  - the tests that feed CRLF straight in go through `LogText.Of`.
- **X4.** `Rule` becomes `internal sealed record Rule(string Name, Func<Weighing, Opinion?> Weigh);`.
- **X5.** `BridgeLog.Session` uses `LogSessions.Last`, through a variant that returns null when no line matches; the
  bridge needs null there.
- **X6.**
  - `PixelSize` parses through `LogNumbers.Whole`.
  - `CatalogueText` counts placeholders with `CompositeFormat.Parse(...).MinimumArgumentCount`; a malformed template now
    throws, which the catalogue tests welcome.
- **X7. One "bitness or null" reader:** `PeImage.BitnessOfAsync`, its catch widened to `DrivePaths.IsNotThere`.
  - `FileBitness.ReadAsync` goes, and `ReadTablesAsync` moves beside `Executable.ReadAsync`.
  - `SiblingDlls` uses a `GameFolder.Fits(Bitness?)` overload.
  - `GameFolder` remembers each path's bitness for one decision.
- **X8. Cheaper PE reads:**
  - one async read of the header block, the signatures checked on it, and `PEHeaders` built over that buffer;
  - the import names read in one block from their section;
  - `SiblingDlls` reads its tables with bounded parallelism into an indexed array, so the order is kept, and takes the
    size from the read instead of a new stat;
  - short-lived sets and maps (`GameFolder`, `ImportTables`, `NameSearch`) use `HashSet`/`Dictionary`, not frozen
    collections.

  The PE tests pin every result, and a truncated or hostile header still fails the same way.
- **X9. The diagnosis reads install's own INI names.**
  - `GameConfigs` uses the constants in `Install/Plans/ReShadeIni.cs`, `OptiScalerIni.cs` and `FeederCfg.cs`, made
    `internal`, with the missing keys added there (`NeuralUplift`, `WorkingScale`, ...).
  - `Executable.AgilityCore` becomes internal, and `KnownFiles.AgilityCore` takes its value from it.
- **X10.** `GameWrites`' container and not-a-game folder names come from one set in `Library/GameNames`, the union of the
  lists. Nothing narrows.
- **X11.** `Unreal3` and `UnrealLayout` share one "folder under `Binaries`" helper built on `PathParts.Above`/`FileName`,
  not `DirectoryInfo`/`GetParent`.
- **X12.** `CardNames` holds one row per architecture with its family and its neural-cost text id. `GpuCard.NeuralCost`
  becomes a lookup.
- **X13. A record read parses its JSON once.** `VersionedJson` checks duplicate keys and the version with a pooled
  `JsonDocument`, and the typed record deserialises from the same bytes. `RecordShape` stops the `JsonNode` round trip.
  Every record and state test still passes, the duplicate-key ones included.
- **X14.** `InstallRecords.SaveAsync(string, InstallRecord, CancellationToken)`, which only tests call, goes. Tests use
  the internal overload that takes a seam, with `DiskSeam.Real`.

## Part Y

- **Y1. Hash while downloading.**
  - `PartDownload` hashes with `IncrementalHash` in the copy loop. When it resumes at an offset, it hashes the kept prefix
    once at that point.
  - `Verifier` compares the same digest, and no second full read happens.
  - `PartOf` returns `PartDestination.PathFor`, and the commit and discard go through `PartDestination`.
  - Tests: a resumed download, a corrupt prefix, a cut download.
- **Y2.** `CacheKeys.NewestKept` enumerates `FileInfo`s and reads `LastWriteTimeUtc` from them, with no extra stat.
- **Y3. `GameStateStore.Listing` re-parses only state files whose last write time or length changed.** It keeps a
  per-file cache and the same `Complete` answer.
  - `StoreFile` derives the mutex name from the file path for both stores.
  - The notices take a text-id prefix (`GameState`, `Settings`), replacing the two parallel switches.
  - Mutex names are not published anywhere; check that the elevated CLI and the app still name the same mutex for the
    same file (both use this code).
- **Y4. `IElevation`** (with `FakeElevation` and the assertion on the fake) goes: nothing implements or consumes it.
- **Y5. CLI:**
  - fold `CliRoot.Service`'s private overload, and the single-use `Settings`/`Documents`, into `Service(CliSeams)`;
  - add one `GameRun` helper for the options list;
  - inline `JobReports.Failed`;
  - drop `CliRunner`'s `JobLockRefusedException` catch that repeats the general one;
  - make `CliValues.FamilyName` use `ComponentIds.Dlss`/`Dlssg`/`Dlssd`.
- **Y6. One allowable-refusal set:** `DlssRefusals.Allowable`, read by `GameDlss.RequireAllowable` and by the CLI's
  `AnywayRows`, with a test that every allowable kind has a CLI row.
- **Y7. `ShownSettings` says why a setting is hidden** (by route or by API). The CLI picks `--own-fg`'s note from that
  reason instead of testing the route.
- **Y8. One `NetOptions`:** `ServiceHost` carries it and a handler factory, so the handler's connect timeout and the
  client's limits come from one instance (`CliRunner`, `GameService`).
- **Y9. One System32 folder:** `WindowsGpuReader` takes the system folder in its constructor, and `CliRoot` passes the
  one value it already gives `ServiceHost`.
- **Y10.** `WindowsProcesses` keeps the volume table and re-reads it only when a kernel path maps to no root.
- **Y11.** `JobLock`'s hold signals its release through a `TaskCompletionSource`, and the caller awaits it
  (`IAsyncDisposable`) instead of `Thread.Join` on a pool thread. The lock's tests and the cross-process ones still pass.

## Not here: phase 3 (`/improve-architecture` on `Install` and `Games`)

- One translator of exceptions into the person's words. Today it is split between `NoteCauses.Describe`, `UpdateFiles`,
  `RouteGatherFailed` and the CLI's `.Message`. `RoutePhases.Stopped` repeats `IsFetchFailure`.
- One reader of the tool's other installs: `InstalledFolders`, `SharedUndo`, `StandaloneOwners`, with an explicit
  `GameStateStore.Register`.
- `SharedPlaces` required, not a nullable switch across six types.
- `GameView` as a read game or an unready game: one refusal of a game with no executable, and a typed reason the CLI
  maps.
- `RecordedInstall` as a union (read or unreadable), with no parallel `InstallState`.
- `OffersInstallAnyway` out of the engine's request types.
- The feeder-only "other installs" rule as a route trait.
- Typed preview warnings, so the CLI filters driver warnings by kind.
- A light read for `--remove`, `--dlss-restore` and `--dlss-update` (no graphics decision).
- `GameReads`: the two folder reads run together, and the picked record reused.

## Not applied (decided)

- `IniFile` folded into `IniText`: it changes how `#` comments and repeated sections read.
- `WindowsGpuReader`'s registry opens, which run once per service.

## Checks

- Iterate with `dotnet test --project tests/<project>` (filter while iterating). For part Y, `SecondLight.Windows.Tests`
  builds on macOS but runs only on Windows: the CI is its check.
- `dotnet run gate.cs -- fix` once at the end. Coverage stays at or above `coverage-floor.txt`. The other part may run its
  gate at the same time: if the only failures are timeouts, run it once more.
- Commit on your branch (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`). Do not push, do not merge.
- About 150 tool calls. If you will not finish, commit a state whose gate passes and report what is left.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. An item whose change turns out to alter behaviour the brief did not
name: skip it and report it, or ask the main session (`SendMessage` to `main`).

## Report

- Each item: done, skipped (why) or changed (how). The lines removed and added.
- Anything decided beyond this brief.
- The gate's summary, the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum` (taken before the commit, or say the tree
  is clean).
