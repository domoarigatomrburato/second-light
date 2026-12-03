# Brief: M6 sub-task b, the evidence

Three parts: **b0** (the shared log machinery) first, then **b1** and **b2** side by side, each in its own worktree from
`main` once b0 is on `main`. Each part names its worktree and branch below. Work in that tree only; do not edit
`docs/`. LSP does not answer in worktrees: grep and ast-grep. Local gate on macOS: never as root; the .NET SDK of
`global.json` is in `~/.dotnet`, `typos` and `gitleaks` come from Homebrew. Tests with
`DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`. Git author: Alessandro
Burato <ale.burato@icloud.com> (the clone's local setting). The Python reference is checked out read-only at
`/Users/ale/coding/second-light-reference` (tag `python-reference`); never edit it.

## Why

`docs/plans/rewrite.md`, M6 b. The rules of c weigh evidence; b turns each log and the folder into typed evidence, with
no verdict in it. The reference read log lines inside its rules (`core/diagnose/chain.py`, `routes.py`, `evidence.py`,
`live.py`, `helper.py`), so a line the report dropped made replays disagree; here every line a rule can read is a named
**line kind** of a reader, which e's report will keep by construction.

## Read first

`AGENTS.md`; `docs/spec/diagnosis.md`: "Every log and file the tool reads" (the table is the contract), "What the
diagnosis reads from the install record", "The order evidence is weighed in" (what each step needs from the evidence),
"Did the game write anything since the install", "What must never happen", "Fixtures" ("A golden log per line kind",
"The folder walk"). Code: `src/SecondLight.Core/Diagnosis/` (the catalogues from a), the corpus under
`tests/SecondLight.Core.Tests/Diagnosis/Corpus/` (`ReportCorpus`, `CorpusCase`, the cases' `inputs.logs`), `Platform/
PathParts.cs`, `Records/` (`InstallRecords`, the record contract), `State/` (`GameStateStore` and the failure note),
`Library/HostFolders.cs`, `Platform/IRegistry.cs`/`IUserRegistry`, and how existing Core code reads files and is tested
on real temp folders (`TestBeds/`).

## Settled design (all parts)

- **Namespace** `SecondLight.Core.Diagnosis.Evidence` (readers and evidence types). It may reference `Diagnosis`,
  `Resources`, `Platform`, `Records`, `State` and `Library` as the readers need; update the direction test and say which.
- **No verdicts, no findings, no text** in b: evidence is facts (bools, counts, versions, sizes, names, clocks, stop
  reasons) each with the **line it came from** (`LogLine`: the kind, the text, the line's clock when stamped), so c can
  cite it and e can keep it. A fact the spec's table lists and no case exercises is still read (the table is the
  contract); say which ones no corpus log carries.
- **Windows paths** in logs, records and sightings are split with `PathParts` on every host, never with `Path`'s host
  rules.
- **Reading never throws** on content: an unreadable number is "not a number" (`1.2.3` refused), a log that cannot be
  opened is "unreadable" (a distinct state, never "empty"), and an exception inside a reader is caught at the reader's
  edge and returned as a reader failure c turns into a finding.
- **Tests** are offline and host-neutral; golden lines come from the corpus (quote the case id beside each). Per line
  kind: one test that it is read, one negative (the look-alike that is not it; the spec lists some). Plus one corpus test
  per reader: every case's log of that kind reads without a reader failure.

## b0: the log machinery (worktree `/Users/ale/coding/second-light-m6b0`, branch `m6/b0`)

1. **`LogText`**: a log as read: its text, its last write time, whether the tail cap cut it, or unreadable. A file read
   from its end up to a cap (and, for the bridge, its first 64 KiB plus its last 1,000,000 bytes), decoded as UTF-8 with
   replacement, CRLF normalised. Tests on real temp files (cap, cut inside a multi-byte character, the head+tail join).
2. **Last session**: cut a log's text at the last line matching its session marker (the whole tail when the marker
   fell out of it), as a function each reader passes its marker to.
3. **`LineKind`** (a name such as `feed.frame-delivered`, a `[GeneratedRegex]`, the reader it belongs to) and
   **`LogLine`**; a reader declares its kinds in one static list, so e can enumerate every kind of every reader.
   A test: kind names are unique across readers and well-formed.
4. **Clocks**: the stamps the logs carry (ReShade `hh:mm:ss:mmm [pid]`, the feed's and bridge's `hh:mm:ss.fff`, the
   helper's), parsed to a time of day; spans across midnight (modulo 24 h); "tied" tests (`a` within `-x .. +y` seconds
   of `b`, past midnight) for the spec's bridge and helper rules.
5. **Numbers**: a decimal reader taking `0,75` and `7.41`, refusing `1.2.3`, never throwing; sizes `WxH`.

Commit; the gate once; report (below). Then b1 and b2 start from `main`.

## b1: ReShade and its add-ons (worktree `/Users/ale/coding/second-light-m6b1`, branch `m6/b1`)

Readers for the ReShade log, the feed log (its NGX block removed first), the helper log, the bridge log (its reprinted
previous crash dropped), each extracting what the spec's table lists for it, plus the ties the spec asks: the bridge
log only when its `attached.` line falls 5 s before to 120 s after ReShade's `Registered add-on "DLSS 5 Bridge"` line;
the helper log only within 10 s before to 180 s after the feed's `host spawned`. The "is this log stale" test against
the install time (minus 60 s) is one helper used by every reader of b1 and b2: put it in b0 if b1 starts first, else
take b0's.

## b2: the other logs, the folder and the machine (worktree `/Users/ale/coding/second-light-m6b2`, branch `m6/b2`)

1. Readers for the OptiScaler log (its session cut by a clock that jumps back more than 60 s, not a midnight wrap;
   `OptiScaler.log` beside the exe, else the newest `Logs\*.log`), the standalone log (one file for every game: evidence
   about this folder only when this is the only standalone install the tool made and the log was written after this
   install; the path resolved at call time from `HostFolders`, never read at start-up), the Remix log (found through the
   `.trex` runtime), the DXVK logs (existence and age), and the configs: `ReShade.ini` (the add-on's own switch: on,
   off, absent), `OptiScaler.ini` (`[Log] LogToFile`, `[DlssNr] Enabled`, `WorkingScale`), `dlss5-feed.cfg`
   (`work_resolution`). A config that cannot be read is not a value.
2. **The folder**: the record through install's reader (its answer: none, installing, installed, removing, unreadable,
   with whether it holds a DLSS 5 install), the failure note from the per-game state, which recorded files are present,
   our marker files (spec, `install.nothing`'s list), the route read off the files when the record is gone (spec, ladder
   1.2's order).
3. **The game's own writes since the install**: the bounded walk (4,000 entries, 400 per folder, 1 s), its roots and
   name rules, what counts and what does not; the clock and the roots come from the caller. Tests on real temp folders
   (the user-data roots given as temp folders), the container climb that stops at the game's root, both caps.
4. **The machine**: the exe's compatibility flags (`RUNASADMIN`) from both registry views of `HKCU` and `HKLM`
   `...\AppCompatFlags\Layers`, and the ReShade Vulkan layer's registration (for this user, on the machine's list, per
   bitness), behind the existing Core registry interfaces, with their Windows answers already in `SecondLight.Windows`
   where they exist; a missing Windows implementation is added there with its Windows-only test.

## Checks

- Iterate with `dotnet test --project tests/SecondLight.Core.Tests` (filter while iterating).
- `dotnet run gate.cs -- fix` once at the end; coverage at or above `coverage-floor.txt` (the Windows run sits near
  98.2%: keep the new production code fully covered by host-neutral tests). CA1506 limits 40 per class and 20 per method
  stay as they are.
- Commit on the part's branch (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`). Do not push, do not
  merge.
- About 150 tool calls per part. If you will not finish, commit a state whose gate passes and report what is left.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. A rule of `diagnosis.md` a corpus log contradicts, or a line kind the
spec names that no reference source spells out: list it and ask the main session (`SendMessage` to `main`) rather than
guess. Reports and case files are never edited.

## Report

- What each item became (types, members, files), the line kinds per reader, the facts no corpus log carries, anything
  decided beyond this brief, with why.
- The local gate's summary (tests, line coverage), the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
