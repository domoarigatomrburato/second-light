# Brief: M6 sub-task a, the catalogue and the corpus

Worktree `/Users/ale/coding/second-light-m6a`, branch `m6/a`, from `main`. Work in that tree only; do not edit `docs/`.
LSP does not answer in worktrees: grep and ast-grep. Local gate on macOS: never as root; the .NET SDK of `global.json`
is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`. Git author: Alessandro
Burato <ale.burato@icloud.com> (the clone's local setting). The Python reference is checked out read-only at
`/Users/ale/coding/second-light-reference` (tag `python-reference`); never edit it.

## Why

`docs/plans/rewrite.md`, M6 a. The diagnosis (M6 b to e) is driven by the report corpus: 184 real bug reports and the
verdict the reference gives each. Before any reader or rule exists, the verdicts get stable ids with their class as
data, and every report becomes a case a C# test can read. Two steps, one after the other, the same branch:

- **a1**: the verdict catalogue, the case format, the `ReportReader`, the reports checked in, and a handful of cases
  that pin the reader;
- **a2**: all 184 cases, each baseline answer migrated to ids (verdict and findings), and the catalogue cut to the
  verdicts the corpus exercises.

Commit a1 before starting a2 and report after each.

## Read first

`AGENTS.md`; `docs/spec/diagnosis.md` whole, above all "The answer", "Verdict classes", "The verdict catalogue",
"Fixtures" and "Decided questions"; `docs/spec/platform.md` on resources (texts keyed by id). Reference:
`_tools/replay_report.py` (how a report becomes a folder and machine facts: port its parsing, not its folder
building), `_tools/verdict_check.py`, `_tools/verdict_baseline.json`, `_tools/reports/*.txt`, `core/verdicts.py` (the
reference's classes, for the stage of each sentence; do not port the word matching). Code: `src/SecondLight.Core/
Resources/` (`Texts`, `Strings.resx`), `tests/SecondLight.Core.Tests/Architecture/NamespaceDirectionTests.cs`, and
how `tests/SecondLight.Core.Tests/Records/Format1/` keeps checked-in data.

## Settled design

1. **Namespace** `SecondLight.Core.Diagnosis`, referencing nothing of ours for now; add it to the namespace direction
   test as a leaf.
2. **The verdict catalogue** (a1). A verdict id is a string (`install.nothing`, `crash.feed-recorded`, ...) in one
   internal-or-public static table, `VerdictCatalogue`, one entry per id of the spec's tables (including
   `feed.no-runtime-resource-build`, `feed.old-compiler` and the decided `unseen.bordered-window`), each with:
   - `Stage` (an enum of the spec's 12 stages, named for what they mean, not numbered);
   - `Actor` (none, us, the person's antivirus, upstream, the person, NVIDIA);
   - `RouteFailed` and `NotARoute` as the spec's table and "not-a-route" list give them;
   - the outcome it yields with no person's answer (`Worked`, `Failed`, `Unknown`, `NotAResult`), derived from the
     stage as "Verdict classes" says, never stored twice;
   - its text, in `Strings.resx` under `Verdict.<id>`, English, the next step in the person's terms, with numbered
     placeholders for what it names (game, module, route, path...). Write each text from the spec's "Next step"
     column; `hook.protected-by-anticheat` is plain (Decided questions 6), for example "An anti-cheat protects {0}:
     no route can load into it. Uninstall it to play as before."
   The ids the `crash.*` helper family and `process.*` family share are one id each with the name as a parameter
   (spec, "One verdict id per next step"). Tests: ids unique and well-formed; every id has a stage, an actor and a
   text; every placeholder a text uses is numbered from 0 with no gap; the not-a-route list is exactly the spec's;
   the outcome per stage as the spec says.
3. **The case format** (a1), test-side types in `tests/SecondLight.Core.Tests/Diagnosis/Corpus/`, read with
   System.Text.Json (reflection is allowed in tests). One file per report, `Cases/<nnn>.json`, shaped as the spec's
   "The language-neutral fixture" sketch, with these choices:
   - every time is seconds relative to the install time (record, logs' last writes, the sighting, the Windows event);
   - paths are kept as the report wrote them (both slash styles occur); nothing parses them with the host's rules;
   - `printed`: the verdict sentence the person's machine printed, kept for reference (not asserted);
   - `inputs` (everything `ReportReader` derives) and `expected` (verdict id, stage, `ran`, `neverRan`, route, and the
     findings as `{level, id}` in order) are two separate objects, so a test can compare `inputs` with a fresh parse.
   If something a report carries has no field, add one rather than drop it; name every field in the report.
4. **The reports** (a1): copy `_tools/reports/*.txt` to `tests/SecondLight.Core.Tests/Diagnosis/Corpus/Reports/
   <nnn>.md` unchanged. A test scans every report for what must not be published (spec, "Privacy"): a profile path
   with a name other than `<user>` (`\Users\<name>\` or `/Users/<name>/`), a UNC host, `userdata\<digits>`. A report
   that fails gets the spec's redaction applied by hand (`<user>`, `<pc>`, `\\<host>\`), nothing else changed; list
   each in the report.
5. **`ReportReader`** (a1), in the same test folder: `Parse(string reportText) -> CaseInputs`, porting
   `replay_report.py`'s reading: the answers, the header keys (spec, "How a report is turned into a replayable folder"),
   the files list (present/MISSING, "install record: MISSING", layer registration), "What ran, and what it loaded"
   (the sighting, dated two minutes after the record as the reference does), each log block (ignored when `(none)` or
   empty), `**Last error**`, the `windows event:` line, the anti-cheat line, the install-finished inference. Machine
   facts come from the report, never from the host. It must accept redacted text.
6. **Pinning cases** (a1): five hand-checked cases, chosen to cover a feeder crash with a stack, an OptiScaler log, a
   missing install record, a sighting with a DLL loaded from elsewhere (#328), and a Windows event line; each with its
   `expected` filled by hand from the baseline and the catalogue. Test: `ReportReader.Parse(report) == case.inputs` for
   every case present.
7. **The 184 cases** (a2): a one-off migration, run outside the repository (a script in
   `~/coding/second-light-lab/m6-migration/`, any language; it is not checked in), that writes each case's `inputs`
   through `ReportReader` (a test-only generator entry point is fine) and its `expected` from
   `_tools/verdict_baseline.json`:
   - the baseline sentence → verdict id by the catalogue's evidence ("When" column) and the reference's stage for that
     sentence. A sentence that fits no id is a **hole**: list it in the report with its reports, do not default it;
   - the 27 reports with the extra `host64\` hook finding take the baseline as it is (no such finding); #328 takes
     `process.elsewhere` (Decided questions 1, 2);
   - findings → `{level, id}`: give each distinct finding kind a finding id (`reshade.addon-loaded`,
     `install.not-finished`, ...), a table `FindingCatalogue` in `SecondLight.Core.Diagnosis` beside the verdicts with
     each id's text in `Strings.resx` under `Finding.<id>` (the same placeholder rules), and map each baseline finding
     to one. A finding that fits no id gets one; list the ids created;
   - the `ran`, `neverRan` and route come from the baseline.
   Then every case is checked in, and the `Parse == inputs` test covers all 184.
8. **The catalogue cut** (a2): verdict ids no case expects are taken out of `VerdictCatalogue` and its resources (the
   spec defers them to M8 as data), except the ones a typed input produces whatever the corpus holds: the install
   failure note's kinds (`install.crashed`, `install.disk-full`, `install.stopped-by-reason`, `install.net-stopped`,
   `install.unfinished`, `uninstall.incomplete`) and `unseen.bordered-window`. List the ids taken out.

## Tests first

The catalogue tests and the privacy scan before the catalogue and the copy; the five pinning cases before
`ReportReader`.

## Checks

- Iterate with `dotnet test --project tests/SecondLight.Core.Tests` (filter while iterating).
- `dotnet run gate.cs -- fix` once at the end of each step; coverage at or above `coverage-floor.txt` (the Windows run
  sits near 98.2%: keep the new production code fully covered by host-neutral tests). CA1506 limits 40 per class and 20
  per method stay as they are.
- Commit each step on `m6/a` (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`). Do not push, do not
  merge.
- About 150 tool calls per step. If you will not finish, commit a state whose gate passes and report what is left.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. A rule of `diagnosis.md` the corpus cannot meet as written, or a
baseline answer that looks wrong: do not fix it, list it and ask the main session (`SendMessage` to `main`) rather than
guess.

## Report

- After each step: what each item became (types, members, files), anything decided beyond this brief, with why; for
  a2, the holes, the finding ids created, the redacted reports, the ids taken out, and the count of cases per stage
  against the spec's "Fixtures" numbers.
- The local gate's summary (tests, line coverage), the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
