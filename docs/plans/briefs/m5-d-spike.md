# Brief: M5 d spike, the DLSS update against M4's resolver

Worktree `/Users/ale/coding/second-light-d-spike`, branch `m5/d-spike`, from `main`. Work in that tree only; do not edit
`docs/` or anything under `src/`. LSP does not answer in worktrees: grep and ast-grep. macOS, never as root; the .NET SDK
of `global.json` is in `~/.dotnet`. Tests with `DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1
AVALONIA_TELEMETRY_OPTOUT=1`.

This is a **spike**: throwaway tests that run today's code and a written report. Nothing is committed, nothing is
fixed, the gate is not run. The report is the product.

## Why

`docs/plans/rewrite.md`, Decisions, "One install record per game folder, whatever the layer": the DLSS file update
(replacing a game's `nvngx_dlss.dll`, `nvngx_dlssg.dll`, `nvngx_dlssd.dll` with NVIDIA's newest, and putting the game's
own back) writes into the same record and the same transaction as a route's install, each entry marked with the layer
that owns it; a plan keeps another layer's entries unless it takes them over; no layer gets a record, a backup scheme or
a recovery of its own. `docs/spec/dlss-updates.md` still describes the reference's second record and suffixes and will be
rewritten on the one record. Before writing it, we need facts: what today's resolver, transaction, uninstall, recovery
and readers do when a DLSS update is expressed as an install plan.

## Read first

`AGENTS.md`; `docs/spec/install.md` "The install record", "Backups of the game's own files", "Reinstall and update",
"Switching routes", "Uninstall from the record"; `docs/spec/dlss-updates.md` (skim: "Backup decision at update time",
"The states of a file", "Reconciling the record with the disk", "How a DLSS 5 install and the update stack"). Code in
`src/SecondLight.Core/`: `Install/InstallPlan.cs`, `InstallResolver.cs`, `BackupDecisions.cs`, `PriorInstall.cs`,
`FileSteps.cs`, `InstallTransaction.cs`, `Uninstaller.cs`, `InstallReplay.cs`, `VersionCheck.cs`, `Records/` (all),
`Games/GameView.cs` and its readers, `Routes/RouteComponents.cs` (which routes place `nvngx_dlss*.dll`). Tests:
`tests/SecondLight.Core.Tests/Install/TransactionBed.cs`, `UpdateTests.cs`, `Switches.cs`, `UninstallBed.cs`,
`Uninstalls.cs`, `CrashReplays.cs`, `PlanBeds` (wherever it lives).

## The scenarios

Write the spike's tests in `tests/SecondLight.Core.Tests/Spike/` with the existing beds. The game folder: an executable
in `Binaries/Win64/` (the install folder, holding the record), the game's own `nvngx_dlss.dll` (3.7.20) in
`Engine/Plugins/DLSS/Win64/` and its own `nvngx_dlssg.dll` beside the executable; use `GameFolders.Dll(...)` or the
existing fake-PE generator for the bytes. "The update" is a plan whose steps place NVIDIA's newer file over each runtime
(`PlaceFile`, class `component`). Today a `PlanHeader` needs an `InstallReplay` with a route: use `RouteId.Native` as a
stand-in and say what that stand-in costs.

For each scenario, run it, then report what actually happened: the record after each step (state, entries with class,
state, written, original and backup name, header parts: replay, components, notes, config edits, registrations,
graphics preferences, created folders), every file left with its content, and what the readers say. Name the `file:line`
that decides each behaviour.

1. **Update alone.** Commit the update on a game with no record. Then: the uninstall from the record (is the game left
   byte for byte?); a crash at each write point and the recovery (`CrashReplays`); a second update to a still newer
   build over the first (is the game's own kept as the original, never our build?); the game "verified by its launcher"
   in between (the game's own bytes put back over ours) then an update or an uninstall. What do `GameView`, the version
   check and `InstallReplay.IsUnknown` say about the folder?
2. **Update over a route install.** First commit a route install that has entries, a config edit, a layer registration
   and a graphics preference if the beds allow (else the richest the beds give, say which), then the update as a plan of
   its `PlaceFile`s plus a `KeepEntry` for every route entry. What survives in the record: header (replay, components,
   executables, notes), entries, config edits, registrations, preferences, created folders? What is undone at commit?
3. **Route install over an update.** The update first, then a route install (and a route switch) whose plan does not
   name the runtimes. What happens to the update's entries and files (held, deleted, originals restored)?
4. **Same path, both layers.** The update first, then a route plan that places its own `nvngx_dlss.dll` (or `dlssd`) at
   the same path. Is the update's build taken as ours (overwritten, no backup) and the game's own kept as the original?
   Then the route's uninstall: what is on disk at that path? And the reverse order: the route first, then an update
   plan over that path.
5. **Uninstall of a mixed record** (2's end state): what goes. Is there any way today to take back only one layer?

## Then, from the code

- Where an entry's owner would live: can `RecordEntry` take an added optional member (say `layer`, absent meaning the
  route's install) such that every case under `tests/SecondLight.Core.Tests/Records/Format1/` still reads, writes back
  byte for byte and uninstalls the same? Try it in the spike (add the member in a scratch edit to `src/` **only to answer
  this**, run `Format1Tests`, revert), and say what `wire-names.txt` would gain.
- The smallest set of changes that would let (a) a plan keep another layer's entries and the header parts that are not
  entries (config edits, registrations, preferences, created folders, replay, components) without naming them,
  (b) an uninstall or a rollback take back only one layer's entries, (c) a record with no route (only update entries)
  read as "no DLSS 5 install" rather than installed or route unknown. For each: the files and members touched, and a
  rough size. Do not implement them.

## Checks

`dotnet test --project tests/SecondLight.Core.Tests` filtered to the spike's tests (and `Format1Tests` for the member
check). Nothing else. About 80 tool calls. Do not commit; leave the worktree as it is (the main session deletes it).

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. A scenario the beds cannot build: skip it and say why.

## Report

Per scenario: what happened, with the records and files, and the deciding `file:line`. Then the owner-member answer and
the smallest-change list. Mark every guess as a guess. Keep it under about 250 lines.
