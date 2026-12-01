# Brief: the Core suite's time limits on the Windows runner

Worktree `/Users/ale/coding/second-light-ci`, branch `m5/ci-speed`, from main. Work in that tree only; do not edit
`docs/`. LSP does not answer in worktrees: grep and ast-grep. Local gate on macOS: never as root; the .NET SDK of
`global.json` is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.

**You commit and push this branch** and open one draft pull request into `main` of
`domoarigatomrburato/second-light` (always `--repo domoarigatomrburato/second-light`; never the upstream
`Kizzuwatnaa/DLSS5-Autopilot`). Each push runs `.github/workflows/gate.yml` on `windows-latest`. Never push to
`main`, never merge.

## Why

On `windows-latest` the Core suite takes about 215 s against 62 s on the Mac, and a different few tests time out on
each run, so no run is reliably green. Run 46687132927 (main, `--report-trx` on; the failure artifact `test-results`
holds the `.trx` files with each test's duration) failed:

- `A_crash_at_any_change_of_a_switch_releasing_a_graphics_preference_at_commit_is_recovered_to_one_route`: 20.03 s
  (limit 20 s; 1.92 s on the Mac);
- `A_crash_at_any_change_of_an_install_registering_the_vulkan_layer_is_recovered_to_no_layer_or_the_installed_one`:
  5.01 s (0.76 s on the Mac);
- `A_setup_whose_layer_manifest_is_not_one_stops_a_vulkan_game_as_a_changed_layout_before_anything_is_placed`:
  5.01 s (**0.08 s** on the Mac);
- among those that passed: `A_malformed_release_answer_for_a_required_component_stops_the_install_as_a_failed_gather`
  3.68 s (0.07 s on the Mac); the route-switch replays 5-9 s (about 4 s at most on the Mac).

Already tried: Defender's real-time scan excluded for the workspace, the temp folders and the NuGet cache (in
`gate.yml` now): no visible change. Unverified guess: the 60× cases are the first test of a class whose
`[ClassInitialize]` builds a bed (`RouteInstallBeds.Everything`, component servers, zips) and MSTest charges that to
the first test's limit; and something in bed building or in the replays is much slower on Windows (file creation,
`FlushToDisk`, real delays in a retry such as `HeldFileRetry`, a file held by another process, process listing).

## Scope

1. Find where the time goes on Windows, with evidence: the `.trx` durations of every run, and timing you add in a
   test run (a `Stopwatch` around bed construction and the replay loop printed through `TestContext`, removed
   before the last push). Compare with the Mac.
2. Fix the cause at its depth:
   - bed work charged to one test (move it where MSTest does not count it against one test, or make it cheap);
   - avoidable slowness in the beds or the replays (a real delay where a fake clock should run, a flush the
     simulated disk should skip, a repeated copy).
   Product code changes only if the product itself is slow on Windows for a reason the user would feel; ask
   (`SendMessage` to `main`) before any.
3. Only then, a `[Timeout]` still needed is raised with the measured Windows time beside it (the M5a style); never a
   blanket raise, never a change to `tests/testconfig.json`'s 5 s.

## Checks

- Locally `dotnet test --project tests/SecondLight.Core.Tests` (filter while iterating); the Mac stays green.
- On Windows by pushing to the PR. Wait for a run with one bounded background command
  (`gh run watch <id> --exit-status --repo domoarigatomrburato/second-light`), never by polling. Read failures with
  `gh run view <id> --log-failed`; download the `.trx` with `gh api .../actions/runs/<id>/artifacts` (the artifact is
  kept only for failed runs). Batch changes: each run costs about 6 minutes.
- Before the last push, `dotnet run gate.cs -- fix` once. **Two** consecutive Windows runs on the last head must be
  green (re-run the second with `gh run rerun <id>`), with the suite's time reported for each.
- About 120 tool calls. If you will not finish, push what you have and report what you found.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. A test must keep checking what it checks: fewer crash points,
fewer rows or a weaker assertion is not a fix.

## Report

- Where the time went on Windows (with the numbers) and what you changed for each cause.
- Every `[Timeout]` raised, with its measured time.
- The Core suite's time on Windows before and after; the two green runs' ids; the local gate's summary; the PR
  number; the branch head.
