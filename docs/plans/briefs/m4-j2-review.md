# Brief: M4 j2, the review round's fixes

Worktree `/Users/ale/coding/second-light-j2`, branch `m4/j2`, at main (`1cdbf64`, j1 included) with j2's work
uncommitted on top. Read `m4-j2.md` for what j2 is. **Do not commit or push**; do not edit `docs/`.
LSP does not answer in worktrees: grep and ast-grep. Gate on macOS: never as root; the .NET SDK of
`global.json` is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.

The `/simplify` round on j2 found the items below. They run in two passes, each by one implementer:
**pass A** is items 1–9 (production, with the tests they move); **pass B** is items 10–18 (tests). Do only
your pass.

## Pass A: production

1. **Flush seam scope:** put `RandomAccess.FlushToDisk` back in `BoundedCopy` and `PartStream`: nothing swaps
   the seam there, and BoundedCopy's private wrapper goes. `DiskSeam`'s doc says it is the install disk's
   (transaction and record writes), not "the tool's writes". No ban in `BannedSymbols.txt` (decided).
2. **No overload cycle:** one internal `AtomicFile.WriteAsync(…, move, flush)`. The public 5-arg overload calls
   it with the real move and flush. Drop the 6-arg `move` overload and `DiskSeam.WriteAsync`/`ReplaceAsync`.
   `InstallDisk` and `InstallRecords` pass `seam.Replace`/`seam.Flush`. The retry tests pass
   `DiskSeam.Real with { Replace = … }`.
3. **`RouteInstallRequest` asks only for what it cannot derive:** drop `RemixRuntime` (the survey takes
   `Facts.Runtimes.RemixRuntime`); derive `GameFolder`, `Executable` and `InstallFolder` from `Game`
   (`GameEntry`) where it holds them. Check `GameEntry`'s fields first, and report what M7 still fills.
4. **One refusal outcome:** `RouteRefused(InstallCheck Check, bool AfterGather)` replaces
   `RouteCheckRefused` and `RouteGatheredCheckRefused`. Add a test that reaches the after-gather refusal
   (uplift's ReShade 6.8 rule, or free space over the real bytes).
5. **Unreadable folder:** a survey or Agility read failure must not hide the folder refusals (missing, denied,
   game running). Pass the failure into `InstallRefusals` as an input it judges after its folder checks, giving
   `Unreadable` only when none of them refuses. The blocker comes from one factory,
   `FolderRefusals.Unreadable(Exception)`, also used where `InstallRefusals` builds it today. Test: a missing
   folder gives `FolderMissing`, not `Unreadable`.
6. **The order in one class:** merge `RoutePhases` into `RouteInstaller` (internal constructor over the pieces)
   if CA1506 allows. Otherwise `RouteInstaller` stays a thin public facade and `RoutePhases` owns the whole
   order. Either way the order is written once.
7. **Manifest check at its depth:** rewrite the layer manifest where the `RegisterLayer` step is built
   (`ReShadeBase`, Vulkan games only, the game's bitness only). The step carries the rewritten bytes and
   `LayerFiles` stops parsing them. A malformed manifest throws there (`ComponentException`, `LayoutChanged`),
   in the plan after the gather, so it still ends as `RouteGatherFailed` before any write. Remove
   `LayerKind.CheckSetup` and its `ReleaseGather` hunk. The stop test moves to a Vulkan game (exempt from the
   stop sentence: this brief changes it). Add one: a Direct3D 12 game with a malformed manifest installs. The
   real manifests in `GatherBed` stay.
8. **Phase 1 reads the record once:** the refusals take the `RecordedInstall` the survey found.
9. **`InstallRefusals`' `GatheredCheck` doc** ("A caller runs, in order: …") points to `RouteInstaller`.

Skipped on purpose: reusing the post-gather check's `ResolvedInstall` in the transaction (the transaction
resolves under its own lock), running the survey and the Agility read in parallel (milliseconds).

## Pass B: tests

10. **Replay, gather once per row:** each crash point runs only survey, plan, expansion and the transaction
    plus recovery, over a folder restored from the row's template. The graphics-preference row clones too:
    `PlanBed.Clone()` copies the fake registries and repoints the layer folder under the clone's data root.
11. **`Untouched`:** do not hash the whole download cache twice per row. Names, sizes and modified times are
    enough for the cache; the request counter covers "no download".
12. **`TouchedAsync`:** share the row's `ComponentRun` with its install, and build `FolderRead` (or whatever
    pass A left) from the survey and the Agility read without running the refusals.
13. **Lean beds:** the stop and installer tests use the smallest bed that serves them
    (`new GatherBed(testContext)`, `.UsualMirror()`), not `Everything`.
14. **Derive the end-to-end rows, don't hand-pick them:** at class init, compute each route's plan for every
    `AgreementShapes` game and keep one game per distinct plan signature (the steps with their paths and
    components, not the bytes). Feed the rows with `DynamicData`. That retires `RouteGames`' hand list and its
    copied constants, so no plan change can slip past. Shape names used in `DataRow`s elsewhere (replay)
    become consts on `AgreementShapes`, also used as its dictionary keys. Report the row count and the time.
15. **`Ends` (replay):** built whole through a constructor; no `null!`, no `private set`. Use
    `CrashReplays.UninterruptedAsync` for the counting if it fits.
16. **One preview-vs-folder comparison:** widen `FolderChange.Between` (every `BackupKind`, edited files,
    patterns) and build `PreviewedChanges.Mismatch` on it, or move `PreviewFidelityTests` onto `Mismatch`.
    Keep one.
17. **`PlanBed` builds its survey, plan and refusal requests through one `RouteInstallRequest`** (its internal
    builders), as `RouteRequests.RequestAsync` does. Same for `PlanBedChecks.CheckGatheredAsync`.
18. **Small shared helpers:**
    - the Agility PE builders shared between `AgilityTests` and `RouteInstallerTests`;
    - `RefusalBed.Space` and `TransactionBed.Records()` used wherever they are rebuilt;
    - `Untouched.AssertUninstallLeavesItAsync` sharing the uninstall-and-compare half of
      `PlanBedChecks.AssertUninstallRestoresAsync`;
    - `HeldPaths.Seam` as `SimulatedCrashDisk.Seam with { … }`;
    - `LayerReleaseTests` on the bed's default seam unless it tests the real flush;
    - the stray blank line after `{` in `RouteInstallReplayTests`.

## Checks, stop, report

- Iterate with `dotnet test --project tests/SecondLight.Core.Tests`; at the end of your pass,
  `dotnet run gate.cs -- fix` once from the worktree root. It must pass (never lower anything).
- Budget: you have about 120 tool calls. Batch reads and edits. If you will not finish, stop at a green build
  with the items done listed, rather than mid-item.
- If an existing test or digest contradicts a rule of this brief, stop that item and report the conflict
  instead of adjusting the fixture, the tolerance or the pin. Ask (`SendMessage` to `main`) rather than guess.
- Report: each item of your pass in a line (done, or skipped and why); for pass B the time per class
  (`RouteInstallEndToEndTests`, `RouteInstallReplayTests`) and the Core suite's; the gate summary; the tree
  fingerprint: `cd /Users/ale/coding/second-light-j2 && { git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
