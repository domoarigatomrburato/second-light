# Brief: the cleanup, phase 2, group B (Components, Library, Routes, DlssUpdates)

Phase 2 of the cleanup in `docs/plans/handoff.md`. A `/simplify` review over the existing code of these four folders
found about 55 findings; this brief keeps the ones to apply and assigns them to parts. Paths are under
`src/SecondLight.Core/`. Line numbers are those on `main` at 1839ffd; re-find each place by its name.

**Wave 1** runs three parts side by side on disjoint files. **Wave 2** starts from `main` after wave 1 is merged.

| Part | Worktree, branch | Owns |
| --- | --- | --- |
| R | `../second-light-smp-r`, `cleanup/simplify-r` | `Routes/` except `RuntimeWalk.cs`, `SharedListings.cs`, `GameRuntimesReader.cs` |
| C | `../second-light-smp-c`, `cleanup/simplify-c` | `Components/` (except `ComponentFailures.cs`), `DlssUpdates/RuntimeFamily.cs`, `DlssUpdates/RuntimeStates.cs`, `Install/Plans/ComponentResolution.cs` (item C5 only) |
| D | `../second-light-smp-d`, `cleanup/simplify-d` | `DlssUpdates/` except `RuntimeFamily.cs`, `RuntimeStates.cs`, `GameRuntimeFiles.cs`, `KeptStampsFile.cs`; `Components/ComponentFailures.cs` |
| W (wave 2) | `../second-light-smp-w`, `cleanup/simplify-w` | `Library/`, `Routes/RuntimeWalk.cs`, `Routes/SharedListings.cs`, `Routes/GameRuntimesReader.cs`, `DlssUpdates/GameRuntimeFiles.cs`, `DlssUpdates/KeptStampsFile.cs`, `Graphics/FolderListing.cs`, `Platform/`, `Archives/SafePath.cs`, `Net/ApiCache.cs`, `Storage/AtomicFile.cs` |

Each part also owns the tests of the code it changes.

Rules for every part:

- Work only in your worktree. Do not edit `docs/`. LSP does not answer in worktrees, so use grep and ast-grep.
- Local gate on macOS: never as root. The .NET SDK of `global.json` is in `~/.dotnet`; `typos` and `gitleaks` come from
  Homebrew.
- Run tests with `DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.
- Git author: Alessandro Burato <ale.burato@icloud.com>.
- Use your own subfolder of the scratchpad for any temporary file: other parts share it.

## The rule for every item

**Behaviour does not change**, unless the item says it does. A test that pins the behaviour must pass unchanged; where an
item removes a member only tests read, the tests move to what production reads (a message, a note, a row), and they are
not weakened. Comments follow `AGENTS.md`, "Comments". `CA1506` limits stay 40 per class and 20 per method. Nothing
becomes public for tests.

## Part R (Routes)

- **R1. One table of route traits.** Add a `RouteTraits` table, one row per `RouteId`, holding:
  - the display name;
  - whether it loads ReShade;
  - whether it places Krish's renodx;
  - whether it offers DXVK;
  - whether it runs the network itself;
  - its base reliability;
  - its plain fit key.

  The scattered per-route lists and branches read from it:
  - `RouteComponents` `PlacesKrishRenodx`, `UsesDxvk`, `:159-196`;
  - `ShownSettings.ShowsDxvk`;
  - `RouteWarnings.Fault`;
  - `RouteIds`' two dictionaries;
  - `RouteFit` `:14`, `:34`;
  - `RouteAddOns._withoutRenodx`.

  Only facts that are fixed per route go in the table; a decision that also reads the game stays code.
- **R2. One owner of the DXVK decision:** `RouteComponents.OffersDxvkBox(route, facts)` (an offered route, and D3D11 or
  known to need DXVK). `UsesDxvk` and `ShownSettings.ShowsDxvk` both use it, with the result unchanged in all four
  cases: DX9/DX8, a known exe, plain D3D11, other APIs.
- **R3. One owner of placing `nvngx_dlss.dll`:** `PlacesDlssFile(route, facts, read)` (the route places DLSS, and the
  game does not keep its own copy). Use it in `Of()` and in `ShownSettings.ShowsDlssBuild`.
- **R4. OptiScaler build keys:** `OptiScalerBuild` gets `OptiScalerBuildKey? Choice` (null for the default). `Key` is
  derived from it, `SettingNames.Build`/`TryParse` look builds up by `Choice`, and the kebab-name round trip goes. The
  enum stays for JSON.
- **R5. Paths through `PathParts`:** `RouteFacts.Of` takes the folder from `game.RecordFolder` and the name from
  `PathParts.FileName`; `Known` compares the name as given. With no executable, keep today's folder `""`: do not let
  `RecordFolder`'s fallback to the game folder leak in. Drop the third separator array.
- **R6.** Drop the Remix check in `SharedSteer:25`: `RouteDecision` already returns for Remix before `SharedSteer` runs.

## Part C (Components, and the runtime families)

- **C1. One way to name a repository:**
  - `FeederPages` uses `FeederSource._repository`;
  - `MirrorPins` uses `MirrorCatalog._repository`;
  - `NvidiaRuntimes` holds a `GitHubRepository`;
  - delete `GitHubReleases`' four string overloads (`GetLatestAsync(string)`, `GetByTagAsync(string, …)`,
    `GetListAsync(string, …)`, `GetPageTagsAsync(string, …)`); tests use `GitHubRepository.Parse`, and the bad-name test
    moves to `Parse`;
  - remove the forwarding layer `TagsOnPagesAsync`/`GetLatestTagAsync`.
- **C2. Members only tests read, deleted:**
  - `ComponentException.Reasons` and `.Label`;
  - `FeederRelease.IsTestBuild`;
  - `OptiScalerBuild.PublishesSums`;
  - `RawDllRejection.Problem` and `RawDllProblem`;
  - `BuildCatalog.NvidiaListUnread`;
  - `Fatbin.KnownSm` becomes private;
  - `DlssnrCheck.Supported`, read by nobody.

  Their tests assert on the message, the note or the row's `Check` instead.
- **C3. One-user helpers folded in:** `FeederPages` into `FeederSource`, and `OptiScalerReleases` into `OptiScalerSource`
  (with its `ListedReleases` constant). Also inline `ReleaseAssets.ByNameAsync` into `ReleaseComponents.UpstreamAsync`.
- **C4. Small fixes:**
  - `BuildCatalog.Candidates`: replace the index loop with the `SkipWhile` form, by reference;
  - `BranchSnapshots`: one private method for the four shared steps of `HeadersAsync` and `ArchiveAsync`;
  - `ReleaseSource.FromPages`, used by `ReleaseResolver` and `StandaloneComponent`.
- **C5. LumeniteFX takes the general path:**
  - add `[ComponentIds.Lumenite] = _branches.LumeniteAsync` to `ComponentSources._resolvers`;
  - delete `ResolveLumeniteAsync`, `SourceAnswers.LumeniteAsync`, `ReleaseResolution.LumeniteAsync` and the `_special`
    row in `Install/Plans/ComponentResolution.cs`;
  - the branch tests call `ResolveAsync(ComponentIds.Lumenite, …)`.
- **C6. NVIDIA's three runtimes listed once:**
  - `RuntimeFamilies` becomes one table of `(RuntimeFamily, BuildFamily, label key)`;
  - `FileNameOf(f)` is `MirrorFamilies.NameOf(build)`, with no `_ =>` fallback that maps an unknown family to ray
    reconstruction;
  - `NvidiaRuntimes` derives its families from the catalog's NVIDIA rows.

  `DlssUpdates/RuntimeStates.cs:56-61`'s switch reads the table too. In the same file, `:111` and `:151` take
  `PathParts.FileName(entry.Path)` instead of `Path.GetFileName`, so a recorded `sub\nvngx_dlss.dll` is recognised on
  every host (with its test).
- **C7. Per-build data, not identity checks:**
  - `OptiScalerBuild.TriesLatestFirst`, set on `Default`, replaces `build.Key == OptiScalerBuild.Default.Key`;
  - each `RenodxPin` carries its own `Applies`, and `IsPin` derives from the table;
  - `BuildEntry.Contents` reads `MirrorFamilies.EntryOf(Family, Publisher).Contents`, with no publisher test.
- **C8.** `MirrorCatalog.GetAsync` starts NVIDIA's HEAD before awaiting the mirror's list, then awaits both.

## Part D (DlssUpdates)

- **D1. One fetch-failure filter:** `ComponentFailures.IsFetchFailure` (`IsSourceFailure`, or `IOException`, or
  `UnauthorizedAccessException`), used by `UpdateFiles` and `NvidiaStamps`. This adds `ArchiveException` to
  `NvidiaStamps`' filter, which cannot change its result (a raw NVIDIA DLL is never an archive); pin that with a test.
  `ComponentFailures.cs` is in `Components/`, but only this part edits it.
- **D2. One ordered guard list** in `UpdateEligibility`: `(kind, cheap, check)`, in the order an update by hand reports
  them.
  - `Refusal` walks it and skips the allowed kinds.
  - `DlssUpdateAll` checks every cheap guard, then "behind", then the costly ones, from the same list.
  - The "Kept allowed" short-circuit lives only in the walk.
  - `Held` stays lazy.

  Tests: a new guard added to the list reaches both paths.
- **D3.** `DlssRestore:97` uses `PathParts.FileName(entry.Path)` instead of
  `Path.GetFileName`. A recorded `sub\nvngx_dlss.dll` is recognised on every host; add the test.

## Part W (wave 2: walks, listings, paths, Library)

- **W1. One listing helper.** Fold `Graphics/FolderListing` into `DrivePaths`: one core that takes the comparer and the
  `EnumerationOptions`. Keep `FolderListing`'s ordinal-by-name order where `RuntimeWalk` uses it (same tree, same answer).
- **W2. Each folder listed once in the runtime walk:**
  - one enumeration per folder splits files from real subfolders;
  - `SharedListings` caches both;
  - each list keeps today's filters and failure behaviour: `Files` lists with the default options, and an unlistable
    folder gives none; `RealFolders` skips reparse points and ignores inaccessible entries.
- **W3. One DLSS search entry** in `RuntimeWalk` for `GameRuntimesReader` and `GameRuntimeFiles`: the beside folders and
  the walk, one call. De-duplicate the beside folders by `ResolvedPath.Of`, so a junctioned install folder counts once.
  This is the one behaviour change in this brief; test it.
- **W4. One bounded walker:**
  - `ExecutableWalk` and `EmulatorWalk` are built on `RuntimeWalk.Search`, generalised to take the bounds, an
    "enter folder" predicate and a "match file" predicate;
  - each keeps its own sort comparer, caps and skip list, so every result and order stays the same;
  - the shared asset-folder names live once.
- **W5. Links resolved once per operation:**
  - `FoundGames` resolves each folder once and carries the resolved folder on `StoreGame`;
  - `SourceListing`, `QuickScan` and `ScanPlan` compare the carried strings;
  - `LibraryOrder`, `ManualGames.AddAsync` and `GameRuntimeFiles` take a resolver memo of resolved prefixes that lives
    for one operation (a scan, a reload, an add, an update-all choice), never longer.
- **W6. Fewer repeated reads in one scan:**
  - one snapshot of the uninstall entries per scan, handed to GOG, Rockstar, Battle.net and the emulator roots;
  - `EmulatorWalk.List` memoized across the roots of one `FindAsync`, with each root's `listed` count kept so the caps
    and order hold;
  - the Unity data-folder check reads the walk's listed folders, falling back to `Directory.Exists` for a reparse point;
  - the install record is probed only in folders the walk saw holding one, plus the record folders it did not list;
  - `CacheReload` stats each folder once;
  - `AntiCheatScan` does not list the install folder twice.
- **W7. Existing helpers, used:**
  - `CacheFile.ReadAsync` becomes `UntrustedJson.ReadAsync`;
  - add `AtomicFile.WriteJsonAsync<T>`, used by `CacheFile`, `KeptStampsFile` and `ApiCache`;
  - `KnownFiles.Set` replaces `BackendSettings.Set` and the inline `ToFrozenSet(OrdinalIgnoreCase)` copies (`RemixRuntime`,
    `GameNames`, `ExecutableWalk`, `EmulatorProfiles`);
  - `SourceLayout` uses `DrivePaths.Subfolders`;
  - `PathParts.FileName`/`Split` replace the hand splits in `EmulatorProfiles:57`, `GameNames:31`, `:37`, `GameEntry:76`.
    Leave `StoreFiles.FolderName` as it is: a drive root must stay nameless;
  - `ExecutablePicker.UnderBinaries` uses `PathParts.RelativeParts`, but only if no store executable outside the game
    folder relies on today's answer. Check, and report;
  - `RecordPaths.KeyBelow`/`Key` replace the three relative-key spellings (`GameRuntimeFiles:52`, `ComponentLayout:18`,
    `Candidate:54`);
  - add `SafePath.TryJoin`/`IsFileName` in `Archives/SafePath.cs`, used by `ExecutablePicker`, `StoreFiles`
    (not `ExistingExecutable`) and `BackendSettings`. The Install callers wait for the Install phase.
- **W8.** `ExecutableFacts.Rederive(entry, choices)` (the emulator, then the choices), used by `CacheReload`.

## Not applied (decided)

- R4 as written (a `Choice` member on `OptiScalerBuild`) would make `Components` reference `Routes`; only the
  round trip in `SettingNames.TryParse` was removed. C3's two folds would break CA1506; `FeederPages` and
  `OptiScalerReleases` stay.

- The cache entry rewritten as `CachedEntry(GameEntry, GameStamp)`: it changes the file layout and forces a full scan on
  first launch.
- Update all's choice run in parallel; NVIDIA files hashed in parallel; the fallback release pages, the pinned tags and a
  component's downloads fetched concurrently. The gain is small, and each brings concurrency or interleaved progress.

## Checks

- Iterate with `dotnet test --project tests/SecondLight.Core.Tests` (filter while iterating).
- `dotnet run gate.cs -- fix` once at the end. Coverage stays at or above `coverage-floor.txt`. Other parts may run their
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
