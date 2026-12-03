# Brief: M6 sub-task c, the ladder

Five steps, one after the other on one branch: **c0** (the inputs, the rule machinery, the corpus harness), then **c1**
to **c4** (the rules, in the ladder's order). Worktree `/Users/ale/coding/second-light-m6c`, branch `m6/c`, from `main`.
Each step is a separate implementer run: commit it, report, and stop. The main session reviews each step's diff before
the next one starts. Work in that tree only; do not edit `docs/`. LSP does not answer in worktrees: use grep and ast-grep.

Setup:
- Local gate on macOS: never as root. The .NET SDK of `global.json` is in `~/.dotnet`; `typos` and `gitleaks` come from
  Homebrew.
- Run tests with `DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.
- Git author: Alessandro Burato <ale.burato@icloud.com> (the clone's local setting).
- The Python reference is checked out read-only at `/Users/ale/coding/second-light-reference` (tag
  `python-reference`); never edit it.

## Why

`docs/plans/rewrite.md`, M6 c. The verdict catalogue and the corpus (a), and the evidence (b), are on `main`. c turns
evidence into the answer:
- the ladder of `docs/spec/diagnosis.md`, "The order evidence is weighed in";
- written as named, ordered rule objects, each returning a result or no opinion. They replace the reference's 236-branch
  chain (`core/diagnose/chain.py`, `routes.py`, `live.py`, `helper.py`, `process.py`, `layer.py`);
- proved by the corpus: all 184 cases reach their expected verdict id, stage, `ran`, `neverRan`, route and findings
  (by id and level, in order).

The reference is a source of **what each rule decides and from which evidence**, not of structure. Question it.
Wherever you port a reference choice you judge wrong, mark the code "Changed from the reference" and list it in the
report.

## Read first

- `AGENTS.md`.
- `docs/spec/diagnosis.md` whole. Above all:
  - "The answer", "Verdict classes", "The verdict catalogue";
  - "The order evidence is weighed in", "Did the game write anything since the install";
  - "The person's answer", "What must never happen";
  - "Bugs and questionable choices in the reference not to port";
  - "Fixtures", "Decided questions".
- `docs/spec/watch.md`, "The sighting" (what the diagnosis reads of a running game).
- `docs/plans/handoff.md`, "M6 (diagnosis), in progress": the carry-overs this brief turns into items below.
- Code:
  - `src/SecondLight.Core/Diagnosis/`: the catalogues; `Evidence/` holds the readers, `FolderEvidence`, `MachineFacts`,
    `DecisiveEvidence`, `LineKind.Keep`;
  - the corpus under `tests/SecondLight.Core.Tests/Diagnosis/Corpus/`: `ReportReader`, `CaseInputs`, `CorpusCase`,
    `ReportCorpus`, the cases;
  - `tests/SecondLight.Core.Tests/Diagnosis/Evidence/ExcerptReplayTests.cs`;
  - `Routes/RouteId.cs`, `Records/`, `State/` (the failure note).

## Settled design

1. **Namespace** `SecondLight.Core.Diagnosis.Rules` holds the rules, the inputs, `Analyse` and the result. It may
   reference `Diagnosis`, `Diagnosis.Evidence`, `Resources`, `Records`, `State`, `Routes` and `Platform`; update the
   direction test.
2. **Inputs** (c0), one record `DiagnosisInput`. Everything a rule reads is in it, already read; no rule touches a file,
   the registry or the clock:
   - the install time;
   - the folder's evidence (`FolderEvidence`, the record's answer, the failure note);
   - each log's reading (`LogReading<T>` or `EvidenceReading<T>`, so a reader failure is visible);
   - the configs, the machine's facts, the game's writes;
   - an optional **sighting**: a Core data type, shaped as `watch.md`'s table, which M7's watcher will produce;
   - the **person's answer** to "did the game start": `PersonsAnswer` with `None` (no answer, or the template line left
     untouched), `Ran` (it started and ran), `ClosedItself` (it started, then closed itself) and `NeverStarted`;
   - an optional **Windows fault**: exe, module, exception code and time. Already attributed: d brings the attribution
     and the closing-fault exemption; c takes what d will hand over;
   - the anti-cheat the install found.
3. **The result**: one record holding:
   - the verdict (its `VerdictKind` and its arguments);
   - `Ran`, `NeverRan`;
   - the route (`RouteId`, or unknown);
   - the findings, each a `FindingKind`, a level (bad, warn, ok, info) and its arguments, with the `LogLine` it rests on
     when it rests on one;
   - **the name of the rule that gave the verdict**, so a test can ask which rule fired.

   Arguments are values (a module, a name, a count, a size), never an English fragment chosen by code.
4. **Rules**:
   - Each rule is an object with a stable name (`identity.no-record`, `decisive.frames-delivered`, ...) and a
     precondition. It returns a verdict, findings to add (the spec's "adds a finding" steps), or no opinion.
   - The ladder is **one ordered list**, in the spec's step order. `Analyse` walks it: first verdict wins, added findings
     accumulate. Then the post-pass (step 11) and the callers' corrections (step 12: the person's answer, then the Windows
     fault) run inside the same `Analyse`, in that order.
   - Each rule resolves its verdict and finding kinds once, in `static readonly` fields, so an id typo fails on first
     use.
   - Judgements across line kinds are named rules, not evidence: the feed's `StillCompiling`, and the bridge's `Called`
     and `AskedNone`.
   - `Analyse` is pure and synchronous over `DiagnosisInput`.
   - The production entry that gathers a folder's evidence from disk and calls `Analyse` comes in c4 (below). It runs
     its reading off the caller's thread (`Task.Run`), so the readers stay synchronous.
5. **Texts**: no verdict or finding text takes an English fragment chosen by code as a placeholder. Split each of the six
   left after a by kind, as their rules land, the way `install.beside-launcher` and `process.starter` were split into
   `.named` ids:
   - c1: `install.disk-full`, `install.stopped-by-reason`, `install.net-stopped`, `remix.neural-never-started`;
   - c3: `unseen.addons-loaded-confirm`;
   - c4: `driver.616-64-fault`.

   The catalogue tests (placeholders numbered from 0, no gap) keep holding. A split changes a case's `expected`
   verdict id only where the split id is the one the case meant. Say each such case in the report: it is the one
   exemption to "case files are never edited", and it is limited to the verdict id.
6. **The corpus harness** (c0):
   - **Case to input:** a test-side `CaseEvidence` builds a `DiagnosisInput` from a case's `inputs`, without the disk:
     - logs through each reader's pure `Read(LogText, installed[, owner])`, with the case's relative times anchored at
       one fixed install instant;
     - the folder from the case's file list and record;
     - the machine facts from the header and the folder's layer lines;
     - the sighting from the case's sighting;
     - the answers through the new reader fields (item 7).
   - **The corpus test** compares `Analyse(CaseEvidence.Of(case))` with `case.expected`: verdict id, stage, `Ran`,
     `NeverRan`, route, findings by id and level in order.
   - **The pending list:** `Corpus/Pending.txt` holds the case ids not reached yet, one per line, each with the ladder
     step expected to reach it. The test asserts:
     - every case not listed matches exactly;
     - every listed case still differs, so a case that starts to pass must leave the list.

     The list only shrinks. c4 removes the file.
   - A failing case prints its id, the rule that fired, and the expected and actual results side by side.
7. **`ReportReader`'s first step** (c0, from the handoff). The reader reads:
   - the person's answers into the typed answer (none when the template line is untouched);
   - the machine facts: the layer on the machine's list, the tool elevated, the exe's flags;
   - the anti-cheat fallback, by the exe's name;
   - the record's state (none, installing, installed, removing), with 438 and 956 settled in the reader.

   `WindowsFault.Utc` moves out of `inputs`. Then the cases' `inputs` are regenerated through the reader; `expected` is
   not touched. Every `inputs` change the regeneration makes is explained by the new fields; list any other.
8. **Rules by step**:
   - **c1:** steps 1–5: identity of the folder (with the route read off the files when the record is gone), the
     unfinished record, the crashed re-install, the other build's info finding, and the route readers that own their
     logs (OptiScaler, Remix).

     OptiScaler's scaling-ratio line `... UltraPerformance=refused` is not an `optiscaler.nr-failure`. A rule excludes
     it (cases 020 and 579; the reference's #20 was misled by it).
   - **c2:** step 6: the ReShade routes, the "no log" ladder 6.1 to 6.9, and the live and remembered process evidence
     (6.7). `process.elsewhere` comes before "layer route not reached" (Decided questions 1).
   - **c3:** steps 7 and 8: the findings added when logs are present, and the early whole-folder verdicts (D3D12 redist,
     standalone, upstream, GITC).
   - **c4:** steps 9–12: the decisive part from `DecisiveEvidence`, the D3D9 or helper-mismatch replacement, the
     post-pass (`second-hook.beside-ours`), and the callers' corrections:
     - the person's answer: the "look in the game" list replaced, the anti-cheat answers, the `answer.*` ids;
     - the Windows fault: `crash.windows-recorded`;
     - "never ran" findings removed when proof the game ran exists.

     Then:
     - **the gather entry:** `FolderEvidence` and every reader run from a game folder on disk, then `Analyse`. One test
       on a real temp folder goes through it;
     - **the ordering tests:** the named incidents in "Other fixtures to build" are in the corpus except 577, 637, 750
       and 1035. Each of those four gets one hand-built case: test-side, built from `DiagnosisInput` directly, from the
       reference's comment that names it. Each asserts the verdict the incident settled;
     - `Pending.txt` removed.

   A step may reach a case another step owns (a later rule is not needed for it). Take it off the list.
9. **Golden lines per rule:** each rule has one test that it fires and one negative (the look-alike that must not fire
   it; the spec lists some in "Other fixtures to build"). Where a corpus case already proves the firing, the test names
   the case instead of repeating it.

## Checks

- Iterate with `dotnet test --project tests/SecondLight.Core.Tests` (filter while iterating:
  `--filter "FullyQualifiedName~Diagnosis"`).
- `dotnet run gate.cs -- fix` once at the end of each step. Coverage must stay at or above `coverage-floor.txt`; the
  Windows run sits near 98.3%, so keep the new production code fully covered by host-neutral tests. CA1506 limits (40 per
  class, 20 per method) stay as they are: split a rule group rather than suppress.
- Commit each step on `m6/c` (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`). Do not push, do not
  merge.
- About 150 tool calls per step. If you will not finish, commit a state whose gate passes, with the cases you did not
  reach left in `Pending.txt`, and report what is left.

## Stop

- If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
  adjusting the fixture, the tolerance or the pin.
- If a case's `expected` looks wrong, or the ladder as the spec orders it cannot reach a case's expected answer, do not
  bend a rule to fit and do not edit the case. Ask the main session (`SendMessage` to `main`) with the case id, the rule
  that fires, and the evidence.
- Reports are never edited. Case files change only through item 7's regeneration (`inputs`) and item 5's split ids.

## Report

- What the step became: types, members, files. The rules in ladder order, each with its name and the cases it reaches.
  Anything decided beyond this brief, with why. Every "Changed from the reference".
- `Pending.txt`'s count before and after.
- The local gate's summary (tests, line coverage), the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
