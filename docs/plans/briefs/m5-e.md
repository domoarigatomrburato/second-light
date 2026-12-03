# Brief: M5 sub-task e, the cross-cutting clean-up of M5

Two sub-tasks, one after the other: e1, then e2 on top of it. Each in its own worktree from `main` as it then is
(`/Users/ale/coding/second-light-e1`, branch `m5/e1`; then `-e2`, `m5/e2`). Work in that tree only; do not edit
`docs/`. LSP does not answer in worktrees: grep and ast-grep. Local gate on macOS: never as root; the .NET SDK of
`global.json` is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`. Git author: Alessandro
Burato <ale.burato@icloud.com> (the clone's local setting).

## Why

`docs/plans/rewrite.md`, M5 e. Each M5 sub-task (a to d4) had its own review; a cross-cutting `/simplify` over M5's
`src` (`git diff 1145f95~1..HEAD -- src`) found the same ideas built twice across sub-tasks, seams one left and a later
one worked around, and work repeated between them. This is behaviour-preserving clean-up: every output, text, record
and refusal stays as it is, unless an item below says otherwise. `m4-j3.md` was the model.

## Read first

`AGENTS.md`; `docs/spec/install.md` "Layers", "Uninstall from the record"; `docs/spec/dlss-updates.md` "Update, one
game", "Restore original", "Update all"; the briefs `m5-d1.md`, `m5-d3.md`, `m5-d4.md` (what those sub-tasks built).
Code: `src/SecondLight.Core/Install/` (`InstallPlan`, `ResolvedInstall`, `JournalOpening`, `InstallChecks`,
`InstallRun`, `Failures`, `FailureNote`, `PriorReleases`, `PriorInstall`, `Releases`, `InstallAction`, `FileSteps`,
`LayerTakeBack`, `TakeBackReport`, `Uninstaller`, `InstallTransaction`, `InstallRefusals`, `FolderRefusals`,
`OwnedFiles`), `Records/`, `DlssUpdates/` (all), `Games/` (all), `src/SecondLight.Cli/`.

## e1: Install's layers, taking back and the transaction's inputs

1. **One plan kind.** `InstallPlan`'s `Layer`, `TakesBack` and `LeavesDlss5` describe four kinds and are branched on in
   about 14 places (`ResolvedInstall.cs:38,47,107`, `JournalOpening.cs:19,36,42-43`, `InstallChecks.cs:89,124`,
   `InstallRun.cs:55`, `Failures.cs:69`, `PriorReleases.cs:82`, `InstallAction.cs:126`, `Releases.cs:31-34`,
   `FileSteps.cs:37`, `LayerTakeBack.cs:91,180`). Replace them with one closed kind on the plan (route install, DLSS
   update, taking back a layer) whose members answer the questions those sites ask (where the report's notes come
   from, whether update conflicts are checked, which failure note it makes, ...). Install stops knowing the DLSS
   update's wording: the caller supplies the restore's cancel text (`Failures.cs:69`, `DlssRestoreCancelled`).
2. **A layer's entries, one way.** One helper over a record that gives a layer's entries inside the game folder
   (resolved through `InstallPaths`, deduplicated as `OwnedFiles` does: the first entry per path) and those outside,
   used by `PriorInstall.Own`, `TakenBack` (`LayerTakeBack.cs:137-159`), `DlssRestore.cs:90-99`, `RuntimeStates.cs:114`
   and `Releases.cs:34`. `RecordPaths.Comparer`, an `IEqualityComparer<string>` over the key form ignoring case,
   replaces the `Key(..)`-on-both-sides sets (`TakeBackReport.cs:33`, `DlssRestore.cs:47-56`, `UpdatePlans.cs:79,97`,
   `RuntimeStates.cs:127,141-147`, `LayerTakeBack.cs:137,157`, `PriorInstall.cs:65`); `GameRuntimeFilesReader` emits
   the key form once (`GameRuntimeFiles.cs:53`). Behaviour change, intended: the runtime read sees an entry that
   leaves the folder through a link as outside, as every other reader already does.
3. **`Uninstaller` behind `LayerTakeBack`.** Make `Uninstaller` internal; delete its public constructor
   (`Uninstaller.cs:33-36`, no caller) and the public `RunAsync` (`:74-80`, tests only). Its refusals run once, in
   `LayerTakeBack` (`:56-64`); the internal entry (`Uninstaller.cs:84-87`) assumes they passed (today a second process
   listing per removal). `IsUninstall` is evaluated once outside recovery. The uninstall tests
   (`tests/.../Install/Uninstalls.cs`) go through `LayerTakeBack.RemoveDlss5Async`.
4. **Restore speaks install, not uninstall.** Split `LayerTakeBack`: taking back a layer returns `InstallOutcome` plus
   `TakenBack`, which `DlssRestore` maps once (as `UpdateTransaction` maps an update's outcome); only
   `RemoveDlss5Async` maps to `UninstallOutcome`. `UninstallFinished.Released` and the dead arm `DlssRestore.cs:66`
   go. One `UninstallFinished.Nothing` for the four `new UninstallFinished(0, [], 0)`.
5. **Finish an open record, once.** One `InstallTransaction` member that recovers an open record, reads it again and
   applies the record refusals, returning the record or why it stopped; `LayerTakeBack` (dropping `RecoveredAsync`),
   `DlssJobParts.FinishedRecordAsync` (left as the translation only) and `UpdateGuards` use it. A `LayerTakeBack`
   overload takes the record already finished, so a restore reads it once and recovers in one place
   (`DlssRestore.cs:21` then `LayerTakeBack.cs:55`).
6. **The transaction's inputs, one record.** `Uninstaller`, `InstallTransaction` and `LayerTakeBack` take the same
   eight (`records, store, space, processes, time, logger, steps, seam`) plus `Shared`: one internal record holds them,
   built once in `FolderJobs` (`:27,37,45`), with each job's logger named where the job is built (today a
   `LayerTakeBack` logs as `Uninstaller`, the restore as `DlssRestore`, update all's choice as `DlssUpdate`).
7. **A failure note's cause travels as a value.** `Failures.Keep` joins the opening and the cause (`Failures.cs:91`)
   and `FailureNote.CauseParagraph`/`OpeningEnd`/`Opening` split it again (`FailureNote.cs:41-48`). Carry the
   `NoteCause` on `InstallFailed` (internal) and remove the split; `DlssJobParts.Failure` reads it.
8. **A running program, one mechanism.** The `textId`/`runningTextId` strings threaded through
   `FolderRefusals.GameRunning`, `InstallRefusals.GameRunning`/`FolderBlockers`/`FolderAndPlanAsync` and
   `DlssJobParts.FinishedRecordAsync` (where `null` also means "skip") go: the `GameRunning` blocker carries the
   program's path, and each caller words it (as `UninstallRefused.Program` already does).
9. **Resolve once, read once.** The update's last check resolves the plan and throws it away, and the transaction
   resolves it again, hashing every target and backup twice (`UpdateChecks.cs:28`, `InstallTransaction.cs:85,103`,
   `InstallRun.cs:21`); the route install does the same (`RoutePhases.cs:142-150`). An internal transaction entry
   that applies a resolution already made, resolving again only when recovery ran. `InstallCommitted` carries the
   committed record (internal), so `DlssUpdate.cs:164` does not read it again.
10. **One file-version reader.** `ReplaceOurs.TakesOverAsync` (`InstallAction.cs:126-128`) and the DLSS update
    (`RuntimeVersions.ReadX64Async`) read a version through two wrappers of `VersionResource.ReadAsync`: one, in
    `Executables`.

## e2: the games service, the DLSS jobs and the command line

1. **One per-job factory.** `JobParts` is both a bag reached through (`GameDlss.cs:65`, `UpdateAllWork.cs:20`,
   `DlssReads.cs:15,20`) and a facade of one-line forwarders (`JobParts.cs:45-66`); `DlssReads` and `UpdateAllWork`
   only hold wiring; `JobSources` returns half-used tuples (`:53,60`); update all builds its parts twice
   (`UpdateAllWork.cs:13,20`). One internal factory (split by what it builds if CA1506 needs it) whose members return
   ready engines (installer, take-back, recovery, version check, DLSS update, restore, update all's choice, the
   newest); `GameService` and `GameDlss` hold it and the lock. `DlssReads`, `UpdateAllWork`'s forwarding, the
   forwarders and the tuples go.
2. **One locked run.** `GameService.cs:95-101,116-122,146-152,164-170` and `GameDlss.LockedAsync` repeat "take the lock,
   run on the pool": one internal helper; `JobLockTaker` and `UpdateAllWork.TakeTurnAsync` go (`TurnLock` stays: the
   namespace direction keeps `DlssUpdates` from `Games`).
3. **One translation into `DlssRefusal`.** `DlssJobParts.cs:26-41,71`, `DlssUpdateAll.cs:127-134` (the same
   FailureKind switch), `UpdateChecks.cs:32-39`, `UpdateEligibility.cs:34`, `UpdateGuards.cs:42-50`,
   `DlssRestore.cs:63-71`: one internal static class in `DlssUpdates` with one overload per source; update all and the
   single update then word the same failure the same way (today update all uses the raw cause text: align it on the
   single update's wording, the one intended change of this item).
4. **Warnings stay warnings.** `DlssUpdate.cs:107` merges install's warnings into notes; `DlssUpdateOutcome` gains
   `Warnings`. The CLI keeps printing both as cli.md says.
5. **The game's folders, normalised once.** `GameEntry.FullFolder` (internal, `RecordPaths.Folder(Folder)`) beside a
   `RecordFolder` that trims too; the callers that normalise again (`DlssUpdate.cs:36`, `DlssRestore.cs:20`,
   `DlssUpdateAll.cs:55`, `RuntimeStates.cs:86`, `GameRuntimeFiles.cs:40`, `FolderJobs.cs:28,33`, `GameReads.cs:29,60`,
   `RouteInstallRequest.cs:59`) use them.
6. **Keep its own's identity, one place.** `GameIdentity.Of(game.Folder)` at `UpdateEligibility.cs:36`,
   `RuntimeStates.cs:79`, `DlssReads.cs:20`: one helper naming the deliberate game-folder key, computed once per game
   in update all's choice; `BehindAsync` drops its unused `held` (`DlssUpdateAll.cs:57-58`).
7. **The choice's order.** Free checks first (bitness, kept, running against the snapshot), then the walk (behind),
   then the anti-cheat scan (`DlssUpdateAll.cs:51-52`, `UpdateEligibility.cs:23-36`); the single update's refusal
   order stays as it is.
8. **Update all hashes NVIDIA's files once per pass** (`UpdatePlans.cs:55-64`): the facts memoized in the pass's
   `DlssUpdate` by cache path, length and last write time.
9. **The stores side by side.** `GameStateStore` on `ServiceHost` beside `Settings`, built by the composition roots
   from the same data folder (`GameService.cs:35` today).
10. **Families.** `RuntimeFamilies.OrAll(families)` for "every family when none" (`GameDlss.cs:133`,
    `DlssReports.cs:38`).
11. **The public surface.** Engine types reached only through `GameService` become internal: `Uninstaller` (if e1 left
    it), `RouteInstaller`, `VersionCheck`, `InstallVerification`, `GameRuntimeFilesReader`/`GameRuntimeFiles`/
    `RuntimeFile`, `RuntimeVersions`; the outcome and value types `GameService` returns stay public. The namespace
    direction test gains "DlssUpdates references nothing of `Install.Plans`".
12. **The command line reads what it needs.** `--dlss-update`, `--dlss-restore` and `--remove` use only the entry, yet
    `CliRunner.cs:76-83` reads the full view (GPU, the route walk, the loader folder, the decision) and the cancelled
    remove reads it again (`JobReports.cs:49`): a service read of the entry alone (`GameReads.cs:28-32`), the full view
    only for install and `--check`. `CliRequest` holds the given anyway options as one set of kinds instead of two
    bools mapped back and forth (`DlssArguments.cs:28-37,77`, `CliArguments.cs:176-177`, `DlssReports.cs:39`), if
    `ParseTests` still holds as it is.
13. **Test beds.** The library bed and other DLSS tests run a real Bridge route install as setup only to have a DLSS 5
    entry over a runtime (`LibraryBed.cs:53-56`, `RuntimeStateTests.cs:37,61`, `UpdateRefusalTests.cs:98`,
    `UpdateGameTests.cs:141`, `tests/SecondLight.Cli.Tests/DlssUpdateCliTests.cs:150`): build that state from a plan
    on a `TransactionBed` as `Install/UpdateLayerBed.cs:46-49` does (or a written record), keeping the route install
    only where stacking is what the test checks (`UpdateStackTests`). Report the DlssUpdates suite's time before and
    after.

Left out on purpose: renaming `RecordLayer` (the specs call both "layer"); moving the route install's types into an
`Install.Routes` namespace; exceptions for the DLSS steps' refusals; caching the Windows volume roots.

## Tests

Behaviour-preserving: the existing suites are the net. Add a test only where an item changes behaviour (e1.2's link
case, e2.3's update-all wording) or where code moves to a seam with no test. Transcripts, format-1 cases and
`wire-names.txt` do not move.

## Checks

- Iterate with `dotnet test --project tests/<project>` (filter while iterating).
- `dotnet run gate.cs -- fix` once at the end of each sub-task; coverage at or above `coverage-floor.txt` (Windows sits
  at 98.08%: removed code must not leave its tests behind, moved code keeps its coverage); CA1506 limits 40 per class
  and 20 per method stay as they are.
- Commit on the sub-task's branch (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`), one commit per
  item group if they separate cleanly. Do not push, do not merge.
- About 200 tool calls per sub-task. If you will not finish, commit a state whose gate passes and report what is left.

## Stop

If an existing test or digest contradicts a rule of this brief, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. Exemptions: tests that call a member this brief makes internal or
removes move to the public seam named (e1.3's uninstall tests to `RemoveDlss5Async`); the intended behaviour changes
of e1.2 and e2.3 move the tests that pin the old behaviour, each named in the report. An item whose fix turns out to
change behaviour elsewhere: stop it and ask the main session (`SendMessage` to `main`).

## Report

- What each item became (types, members, files), anything skipped with why, and the tests that moved, by name.
- The local gate's summary (tests, line coverage), the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
