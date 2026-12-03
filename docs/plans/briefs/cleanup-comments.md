# Brief: the cleanup, phase 1 (comments)

Part of the cleanup in `docs/plans/handoff.md`, "M6 (diagnosis), in progress". Four parts run side by side, each in its own
worktree and branch from `main`, on folders that do not overlap:

| Part | Worktree, branch | Folders |
| --- | --- | --- |
| A | `../second-light-cmt-a`, `cleanup/comments-a` | `src/SecondLight.Core/Install` |
| B | `../second-light-cmt-b`, `cleanup/comments-b` | `src/SecondLight.Core/` `Components`, `Diagnosis`, `Library`, `Routes`, `DlssUpdates` |
| C | `../second-light-cmt-c`, `cleanup/comments-c` | the rest of `src/SecondLight.Core`, `src/SecondLight.Cli`, `src/SecondLight.Windows`, `src/SecondLight.App`, `src/SecondLight.ViewModels` |
| D | `../second-light-cmt-d`, `cleanup/comments-d` | `tests/` |

Rules for every part:

- Work only in your worktree and your folders. Do not edit `docs/`. LSP does not answer in worktrees, so use grep.
- Local gate on macOS: never as root. The .NET SDK of `global.json` is in `~/.dotnet`; `typos` and `gitleaks` come from
  Homebrew.
- Run tests with `DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1 AVALONIA_TELEMETRY_OPTOUT=1`.
- Git author: Alessandro Burato <ale.burato@icloud.com> (the clone's local setting).

## The rule

`AGENTS.md`, "Comments": comment only what the names cannot say. The build does not require docs (CS1591 is off). About
8,000 lines of `///` in `src` restate names; this pass removes them and keeps every comment that carries something.

**Remove:**

- a `<summary>` that says the member's name in prose ("The folder's evidence." on `FolderEvidence`; "Whether the tool
  runs elevated." on `ToolElevated`);
- a `<param>`, `<returns>` or `<typeparam>` that repeats the signature or the type;
- an `<exception>` for an exception the name or the type already makes obvious;
- an `//` comment that narrates the next line ("// loop over the files");
- an empty `<remarks>`, or a doc block left with nothing in it.

**Keep, word for word** (shorten only when a sentence restates the name before saying something):

- why a rule, a value or a limit exists;
- where something comes from: `docs/spec/...`, a section name, a reference file and line, an issue number;
- "Changed from the reference" and every note on the Python reference;
- a trap: an ordering that matters, a thread or lock rule, an encoding, a Windows quirk, host differences, a security
  reason;
- what null, empty, zero or a sentinel means when the type does not say it, plus units and ranges;
- the contract of a public or interface member whose name does not say what a caller needs: what it does on failure, and
  whether it throws or returns a state;
- `<inheritdoc/>`, `<see cref>` that a kept sentence uses, analyzer suppressions and their justifications, `#region`
  and pragma lines, licence headers;
- every comment in a test that says which corpus case, report or incident a test pins.

When unsure, keep it. A summary that mixes a restatement with a real point keeps only the point.

**Nothing but comments changes.** No code, no formatting of code, no `using` lines, no blank-line shuffles outside the
removed comments.

## Checks

1. **Comments only.** This must print nothing:

   ```sh
   git diff -U0 main -- <your folders> | grep -E '^[-+]' | grep -vE '^(\+\+\+|---) ' | grep -vE '^[-+]\s*(//|$)'
   ```

   A removed comment can leave a blank line behind; remove a blank line only where two would otherwise follow each other.
2. `dotnet run gate.cs -- fix` once at the end. It must pass, and it must change no file in your folders beyond yours.
3. Count `///` lines in your folders before and after, and report both.

Commit on your branch (trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`). Do not push, do not merge.
Make about 150 tool calls at most. Work file by file, editing with your editor tools or a careful script; if you use a
script, read its diff before committing.

## Stop

If an existing test or digest contradicts a rule of this spec, stop that item and report the conflict instead of
adjusting the fixture, the tolerance or the pin. If a comment's meaning is unclear (it may hold a reason you cannot
see), keep it and list it in the report.

## Report

- The `///` count before and after, and the number of files touched.
- Five examples of a removed comment and five of a kept one, with their `file:line`.
- The comments you were unsure of and kept.
- The gate's summary, the branch head, and the tree fingerprint
  `{ git diff HEAD; git ls-files -o --exclude-standard | xargs cat; } | shasum`.
