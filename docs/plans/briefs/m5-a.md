# Brief: M5 sub-task a, the gate green on Windows and the file-behaviour probes

Worktree `/Users/ale/coding/second-light-m5a`, branch `m5/a`, from main. Work in that tree only; do not edit
`docs/`. Unlike earlier briefs, **you commit and push this branch**: Windows runs only in CI. Open one draft pull
request from `m5/a` into `main` of `domoarigatomrburato/second-light` (always pass
`--repo domoarigatomrburato/second-light`: the repository is a fork and `gh` must never touch the upstream
`Kizzuwatnaa/DLSS5-Autopilot`). Each push to the PR runs `.github/workflows/gate.yml` (`dotnet run gate.cs --
check` on `windows-latest`). Never push to `main`, never merge the PR; the reviewer squashes it.

LSP does not answer in worktrees: grep and ast-grep. Local gate on macOS: never as root; the .NET SDK of
`global.json` is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.

## Why

Nothing had run on Windows before. The first run of the gate there (run 46638319010, log at
`/private/tmp/claude-501/-Users-ale-coding-second-light/7b13f015-f622-4032-970c-92a867de63fa/scratchpad/win-run1.log.clean`;
`gh run view 46638319010 --log-failed --repo domoarigatomrburato/second-light` if it is gone) gave Core 3171
passed, 60 failed, 24 inconclusive, and Windows.Tests 5 passed, 4 failed. The install's design rests on Windows file
behaviour no test has checked yet (`docs/spec/install.md`, "To verify", above all: renaming a loaded DLL).

## Read first

`AGENTS.md`; `docs/plans/rewrite.md` (Decisions; M5); `docs/plans/handoff.md`; `docs/spec/install.md` ("Writing a
file", "Backups of the game's own files", "Rollback of a partial install", "Disk full", "To verify");
`docs/spec/platform.md` (paths, "To verify"); `docs/spec/net.md` (the path comparison rule);
`docs/spec/library.md` (how a game's folder and executable are given). `Storage/IoErrors.cs`,
`Storage/HeldFileRetry.cs`, `Install/InstallDisk.cs`, `Platform/FileLocks` (or wherever `FileLocks` lives).

## Scope

1. **Triage every failure and inconclusive of the first run,** each into one of:
   - **a test assuming the host** (a `/` in an expected full path, a Unix errno, a fixture binary whose signer
     differs on the runner): make the test host-neutral without weakening what it checks;
   - **a product defect on Windows** (a rollback refused on its own `.tmp`, a full drive classed `Unexpected`,
     a path handed out half in `/` and half in `\`): test first, fix at its depth;
   - **a test that cannot run on Windows as written** (the inconclusives that take access away with Unix file
     modes): give it a Windows way to do the same (an ACL deny, a file held open with `FileShare.None`, a read-only
     attribute) where one exists; leave it inconclusive only with the reason in its message.
   Known groups, unverified, as a starting point (re-check each):
   - library, emulator and cache tests compare full paths built with `/` with paths the product returns with
     `\` (`ExecutableChoiceTests`, the emulator config tests, `CacheSaveTests`, `ManualAddTests` or wherever
     `Adding_an_executable_adds_it_as_the_only_candidate` lives). `Adding_an_executable…` shows the product
     returning `Executable` with `/` and `Folder` with `\` in one entry: that looks like a product
     inconsistency, not only a test's. Find the spec's rule for full paths the library hands out; if none
     settles it, use: **full paths are in the host's form (`Path.GetFullPath`); paths relative to a game
     folder use `/`**, and report it as a decision for the spec;
   - `A_full_drive_at_any_step_leaves_the_folder_as_it_was_and_names_the_drive ("Errno28",False)`: DiskFull
     expected, `Unexpected` given;
   - `RollbackTests.A_temporary_file_gone_before_the_rollback_deletes_it_does_not_stop_the_rollback`: access
     denied on the rollback's own `.tmp`;
   - `An_installed_dxgi_keeps_the_games_original_on_the_record`: the recorded attributes (likely `Archive`);
     decide which attributes the record keeps and restores (install.md: read-only must survive);
   - `An_answer_that_cannot_be_moved_into_place_leaves_no_temporary_file` timed out (5 s);
   - the three crash-replay rows that timed out (`RouteInstallReplayTests`: the feeder fresh install, the
     feeder→standalone switch, the graphics preference release). The Core suite took 3m06 on the runner against
     about 1m on the Mac: find where the time goes before raising any `[Timeout]`; one raised only with its
     reason beside it;
   - Windows.Tests: `A_microsoft_binary_is_valid_and_signed_by_microsoft` and its siblings expected
     "Microsoft Corporation" and got ".NET" for the binary they picked: pick a binary whose signer is stable
     (a Windows system file in `System32`), keep the checks.
2. **Probes of the file behaviour the install rests on,** as tests that run on Windows only (inconclusive
   elsewhere, as the existing Windows-only tests do), through the production code where it exists:
   - a DLL loaded by a running process (load one with `NativeLibrary.Load` in the test process, or start a small
     helper process): renamed, deleted, overwritten, replaced by `AtomicFile`'s move; and what `FileLocks`'
     write open reports for it (rewrite.md M7 listed this as "to check on Windows");
   - a replace over a read-only target, and a delete of a read-only file, through `InstallDisk`;
   - the error codes Windows gives for a sharing violation, a lock violation, access denied and a full disk, as
     `IoErrors` and `HeldFileRetry.IsHeld` classify them.
   Each probe states in its name what the install relies on. **If a probe shows the design does not hold** (above
   all: a loaded DLL cannot be renamed aside), stop and report with the evidence; do not redesign.
3. **The coverage floor on Windows:** report the line rate the Windows run gives once green. Never lower the
   floor or exclude code; if Windows' number is under 98, report it and stop there.

## Checks

- Iterate locally with `dotnet test --project tests/SecondLight.Core.Tests` (the Mac must stay green), and
  on Windows by pushing to the PR. Wait for a run with one bounded background command
  (`gh run watch <id> --exit-status --repo domoarigatomrburato/second-light`), never by polling. Read failures with
  `gh run view <id> --log-failed`. Batch fixes: each run costs about 6 minutes.
- Before the last push, `dotnet run gate.cs -- fix` once locally. The last Windows run must be green.
- About 150 tool calls. If you will not finish, push a green-on-Mac state and report what is left.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. **Exempt:** a test's expected value that encodes the host
(separators, errno, attribute bits the host adds, the signer of the fixture binary) may become host-neutral; list
every such change with its reason in the report. A product behaviour that changes on macOS too is not such a
change: ask (`SendMessage` to `main`) before it.

## Report

- Each failure and inconclusive of the first run: its class, what you changed, where (a table is fine).
- Each product defect: the scenario, the fix, its test.
- Each probe: what it showed on Windows.
- Decisions for the spec (the path form above, the attributes kept).
- The Windows run's id and summary (tests, coverage) and the local gate's summary; the PR number; the branch head.
