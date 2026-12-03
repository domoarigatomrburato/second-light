# Rewrite in C# and Avalonia

The tool is rewritten from scratch. The Python app at the tag
`python-reference` says **what** the tool must do for the person using it;
nothing in it says **how**. Its structure, names, workarounds and comments
are not carried over. It was written without engineering review, so every
behaviour taken from it is checked against primary sources (the publishers'
docs, the file formats, Windows' documented behaviour) before it is
specified.

## Decisions

- **Name: Second Light**, the second light an old game gets, with "for
  NVIDIA RTX" as its subtitle; NVIDIA's name appears only in the subtitle,
  never in the name. It replaced "Invidia Claritatis" on 2026-11-29, before
  anything was published. Every name the tool gives a file, folder, mutex or
  request uses `second-light` (the install record, the backup suffixes, the
  data folder, the user agent, the executable); the `dlss5-` names of the
  DLSS 5 feature's own files stay. The project is greenfield and never
  published: nothing reads the reference's records, folders or settings, nor
  any written under the earlier name. The repository is
  `domoarigatomrburato/second-light`; the projects and namespaces are
  `SecondLight.*`.
- **Purpose: a remaster for every game, layer by layer.** An old game gets
  per-game fixes, upscaling and anti-aliasing, neural rendering (DLSS 5),
  HDR, and frame pacing and generation. Each layer has at most one provider
  per game; the route engine picks them all, checks the rules between layers
  (a route that needs Smooth Motion off, an HDR add-on beside a neural one)
  before anything is written, and one install record undoes the whole stack.
  DLSS 5 is the first layer and the only one until parity (M9); the others
  are in "After parity" and become specs only once checked against primary
  sources.
- **Stack.** C# on .NET 11 and Avalonia for the UI, with MVVM through
  CommunityToolkit.Mvvm. .NET 11 is supported until November 2028, as long
  as .NET 10. Every component stays on its current release: SDK, packages
  and actions are bumped when a new version ships.
- **Cross-platform development, Windows product.** The engine, the view
  models and the UI build, run and are tested on macOS and Linux. Windows
  APIs (registry, Win32, Authenticode, notifications, tray) sit behind
  interfaces, with the Windows implementations in their own project; the
  platform analyzer (CA1416) keeps Windows calls inside it. Real games are
  checked on Windows only.
- **Layers are projects.** Project references enforce the layering, so no
  import-linter is needed:

  | Project | Holds | May reference |
  | --- | --- | --- |
  | `SecondLight.Core` | the engine: detection, routes, install and uninstall, downloads, diagnosis | nothing of ours |
  | `SecondLight.Windows` | the Windows implementations of Core's interfaces | Core |
  | `SecondLight.ViewModels` | screens as view models, no UI types | Core |
  | `SecondLight.App` | Avalonia views and the composition root | all of the above |

  The view models never reference Avalonia, so a later move to WinUI costs
  only the views.
- **Tests describe what the tool does for the user**, at the public seam of
  each project: what files an install writes, backs up and restores; the
  route a game gets; the verdict a log yields. Unit tests run offline and
  open no window. Every test has a timeout, 5 seconds by default, raised per
  test with the reason beside it. UI tests run headless.
- **Everything blocks from the first commit.** Nothing is grandfathered,
  because there is nothing to grandfather:
  - warnings are errors;
  - nullable reference types are on;
  - every analyzer is on (`AnalysisLevel` `latest-all`), with each rule
    left out named in `.editorconfig` with its reason;
  - complexity limits apply;
  - formatting is checked;
  - the package lock files are enforced;
  - the tests run with a coverage floor that only rises.
- **JSON through source-generated contexts.** Production code serializes
  JSON through a source-generated context in a `*JsonContext.cs` file
  (reflection is off in `src/`), the one place CA1506 is waived.
- **Idiomatic tooling only:**
  - the `dotnet` CLI and a `.slnx` solution;
  - `global.json` pinning the SDK;
  - central package management (`Directory.Packages.props`) and shared
    build settings (`Directory.Build.props`);
  - lock files restored in locked mode;
  - `dotnet format`;
  - MSTest on Microsoft.Testing.Platform, with its code coverage.

  One root entry point runs `fix`, `check` and `build`.
- **The specs come before the code.** Before an area is written, its
  behaviour is read out of the reference and written down in
  `docs/spec/<area>.md`, as what the user gets and what must never happen,
  with the reference's bugs listed so they are not ported. Fixtures that are
  data (the bug-report corpus and its verdicts, PE files, release answers)
  are stored once, in a form any test can read.
- **Security and correctness are requirements, not phases.** What the
  Python takeover found goes into the specs:
  - no https to http downgrade;
  - size limits on every download;
  - verified hashes or signers where publishers provide them;
  - absolute system paths for the system tools it runs;
  - an install recorded before it writes;
  - rollback of a partial install;
  - restores that keep their backup when they fail;
  - atomic writes that `fsync`;
  - an all-users Vulkan layer never built from a per-user cache;
  - a self-update that refuses a release without verified sums.
- **CI on Windows from M5.** GitHub Actions runs the gate's `check` on
  Windows for every push to `main` and every pull request: nothing written
  so far had run on Windows, and the install's design rests on Windows file
  behaviour (renaming a loaded DLL, holding a file until commit). The gate
  still runs locally before each commit. Releases are built, hashed and
  attested in CI (M7).
- **One install record per game folder, whatever the layer.** The DLSS file
  update (M5) and every later layer write into the same record and the same
  transaction as a route's install, each entry marked with the layer that
  owns it; a plan keeps another layer's entries unless it takes them over.
  No layer gets a record, a backup scheme or a recovery of its own.
  Changed from the reference: its DLSS update kept a second record
  (`dlss5-dlss-update.json`) with its own backup suffixes.
- **The compatibility feed and its page** come back in M8, served by a
  Cloudflare Worker that receives results from the app with no GitHub
  account ([community](../spec/community.md)). Until then the last published
  list stays online and nothing updates it.

## Milestones

- [x] **M0. Scaffold.**
  - [x] solution, projects, shared build settings, `.editorconfig`;
  - [x] the gate (`fix`, `check`, `build`);
  - [x] test projects with the timeout default and coverage;
  - [x] a window, shown by a headless test on macOS;
  - [x] `AGENTS.md`.
- [x] **M1. Network and downloads** (spec: [net](../spec/net.md)): one HTTP
      path with retries, TLS, size limits, no downgrade, a download cache,
      and safe archive extraction. The Windows Authenticode verifier behind
      `ISignatureVerifier` lands with M4 (sub-task k), whose route plans
      place NVIDIA's signed files.
- [x] **M2. Reading games.** PE files: architecture, imports and version
      resources, which decide the graphics API. The game library: Steam,
      Epic, GOG, EA, Ubisoft, Battle.net, Rockstar, Xbox, Amazon, Heroic,
      folders added by hand, emulators (detection only). itch waits for M8.
      Cover art and the library's search, hiding and sorting moved to M7.
- [x] **M3. Routes.** Which route a game gets and why, from what was read;
      the components each route needs, and where they come from. Net gains
      a HEAD that reports a redirect without following it, and a 5xx body
      read when the caller asks (reshade.me). The shared compatibility
      results are an input type until M8 fetches them.
- [x] **M4. Install and uninstall.** The record written first; backups;
      rollback; the preview ("what will happen?") that writes nothing;
      uninstall from the record alone. Implements `IInstallRecords`, and the
      graphics decision's own reading of the record goes through it. Emulator config edits wait for M8.
      Archives gain the zip appended to ReShade's installer and a member
      listing that writes nothing (for the preview); the download cache
      gains cache-only reads and deleting an entry under its lock; storage
      gains a free-space seam tests can fake, structured drive data on
      `DiskFullException`, one atomic-write helper, and archive failure
      texts from resources. From M3: each route's settings and option
      types (the DXVK box, MFG, the ray-reconstruction swap, the motion
      provider, today plain parameters), the refusals before an install
      beyond the reliability level, and the staleness check ("check
      versions"), which needs the record. A run is one job: it owns the
      component memories, which the M3 code kept for the process
      ([components](../spec/components.md), "A run"). Sub-tasks, each
      reviewed on its own diff:
  - [x] a. decided changes: the mirror's `dlssd` family, the `dlssnr`
        trust rule (NVIDIA's signer or a pinned digest) and its label
        table, motion provider 4 out, the Remix runtime pinned to
        `dlssnr-v1`, one catalog row per source, a strict mirror order,
        NVIDIA's redirect failure noted;
  - [x] b1. storage and archives: the atomic-write helper, the free-space
        seam, drive data on `DiskFullException`, ReShade's appended zip, a
        member listing that writes nothing, cache-only reads and deletes
        under the lock, archive texts from resources;
  - [x] b2. platform seams for install (processes, access and lock checks),
        the per-game state store, the run, the test beds (game folders from
        a description, tree snapshots, crash points);
  - [x] c. the install record: contract, reader (states, `Unreadable`),
        writer, `IInstallRecords`; the one home of which files are ours;
  - [x] d. the transaction: journal before every write, one backup
        mechanism, rollback, hold until commit, verify, recovery,
        cancellation;
  - [x] e. uninstall from the record and without one; "verify";
  - [x] f. refusals and the preview as a reader of the same plan; each
        route's settings and option types;
  - [x] i. shared registrations (Vulkan, OpenXR) and the Windows graphics
        preference;
  - [x] k. the Windows Authenticode verifier behind `ISignatureVerifier`:
        it reports whether Windows trusts the signature and who signed it,
        not only yes or no (M7's self-update needs the signer); its tests
        build everywhere and run on Windows;
  - [x] g. route plans: the ReShade base, native, upstream, bridge, renodx,
        DXVK, REFramework, the "route not offered" refusal;
  - [x] h. route plans: feeder, standalone, uplift, optiscaler, remix, MFG;
        in four parts, h1 first, then h2, h3 and h4 side by side:
    - [x] h1. what the h routes share: the survey's per-file facts below
          the executable, the plan and the gather agreeing on components,
          pattern steps expanded after the gather with the gathered
          refusals and a second free-space check, the config-edit step and
          its undo;
    - [x] h2. feeder and standalone;
    - [x] h3. optiscaler (with the person's own frame-generation files)
          and uplift;
    - [x] h4. remix and RTX 40 multi-frame generation;
  - [x] j. the staleness check, the end-to-end tests (preview equals
        install, byte-for-byte survival, crash-point replay), one
        cross-cutting `/simplify`; j1 and j2 side by side, then j3:
    - [x] j1. the staleness check ("check versions");
    - [x] j2. the install as one call and the end-to-end tests;
    - [x] j3. the cross-cutting `/simplify` over the whole of M4.
- [x] **M5. DLSS files kept current.** Every game's DLSS runtimes against
      NVIDIA's newest; update and restore original. Before that, from the
      architectural review at M4's end, the first run on Windows and the
      engine's first real caller. Sub-tasks, each reviewed on its own diff:
  - [x] a. CI on Windows: the gate's `check` on a Windows runner, with probes
        for the file behaviour the transaction rests on (a loaded DLL
        renamed, deleted, overwritten, and what `FileLocks` reports; a
        replace over a read-only target; the sharing-violation codes); each
        failure triaged before b;
  - [x] b. one game, one call: a per-game service in Core that reads the
        record, the runtimes and the facts, builds the offer and the
        request, and previews, installs, uninstalls, checks versions and
        recovers; the cross-process job lock ([platform](../spec/platform.md),
        "Jobs") taken by every writing entry point; the CLI
        ([cli](../spec/cli.md)) on top, with the Windows implementations it
        needs; the Windows runner installs into a synthetic game folder and
        removes it, byte for byte. In two waves: b1 (the service and the
        lock, Core) beside b2 (the Windows registry, processes, folder
        access and GPU reader), then b3 (the CLI) and b4 (the runner's
        install through it);
  - [x] c. the record for the long run: a reader that keeps uninstall exact
        when the route or the choices no longer read (strict on what
        uninstall needs, lenient on the rest), format-1 records checked in as
        files that must read forever, each enum's wire names pinned; the
        record's contract in a namespace of its own below Library, Graphics
        and Routes, and the allowed namespace directions under a test. In
        two steps: c1 (the `Records` namespace, the replay kept untyped by
        the contract and read by install, the lenient reading, the
        direction test), then c2 (format 1 frozen: checked-in records of
        every shape, enum wire names pinned);
  - [x] d. the DLSS update as a layer of the record: dlss-updates.md
        rewritten on the one record (an entry's owner, a header without a
        route, how it stacks with a DLSS 5 install), checked first with a
        spike against M4's resolver; then the walk, the newest build, update,
        restore original, update all. In waves: d1 (the layers in the record
        and the transaction: an entry's layer, a record with no route, a plan
        that keeps the other layer, the take-over of one path, taking back one
        layer) beside d2 (the walk for every runtime, the versions, NVIDIA's
        newest with each file's stamp), then d3 (update and restore original
        for one game, its guards, the command line), then d4 (keep its own,
        stored in the settings, and update all);
  - [x] e. one cross-cutting `/simplify` over M5.
- [ ] **M6. Diagnosis.** Logs to a verdict and a next step, driven by the
      report corpus: only the verdicts the corpus exercises; the bug-report
      text. "Try another route", the cost measurement and the report's
      delivery (clipboard, browser, zip) come with the app in M7. Sub-tasks,
      each reviewed on its own diff:
  - [ ] a. the catalogue and the corpus: verdict ids as data (stage, actor,
        flags, text in resources, a test that every id has a class), the case
        format, the 184 reports checked in under the Core tests with a
        redaction check, the `ReportReader` that makes a case from a report,
        and the one-off migration of each baseline sentence to its id (a
        sentence with no id is a hole, reported). In two steps: a1 (catalogue,
        case format, reader) then a2 (the 184 cases and their expected ids);
  - [ ] b. the evidence: each log read from its tail, cut to its last
        session, with a golden log per line kind and its negative; the
        folder's evidence (the record through install's reader, files present,
        the game's own writes since the install, the configs' switches, the
        machine's facts behind Core interfaces). b1 (ReShade, feed, helper,
        bridge) beside b2 (OptiScaler, standalone, Remix, DXVK, configs, the
        folder walk, the machine);
  - [ ] c. the ladder: rules as named, ordered objects; `Analyse` with the
        post-pass, the person's answer and Windows' fault correction as
        inputs; the corpus test (verdict id, `Ran`, `NeverRan`, route,
        findings by id and level) and the ordering pairs;
  - [ ] d. Windows' crash record: the description, the session attribution
        and the closing-fault exemption in Core, over event fixtures (DST
        included), beside the Windows reader (the .NET event log reader, a
        hard timeout, one answer per executable and install time);
  - [ ] e. the bug report: sections with budgets, the keep-list derived from
        the rules, the redaction pass, the issue link and its cut; a built
        report read back by `ReportReader` reaches the same verdict;
  - [ ] f. one cross-cutting `/simplify` over M6.
- [ ] **M7. The app and autopilot.** Library (with cover art and search), game page, DLSS page,
      settings; the game watcher, the "did it work?" answer after a
      session, "try another route", and autopilot
      ([watch](../spec/watch.md)); the Windows implementations; the first
      release built in CI. Sums files match a member by its base name
      (`dist/second-light.exe`). One cache-root object feeds both
      `NetClient` and `DownloadCache`. The atomic write's rename gains
      Windows' write-through flag (`MOVEFILE_WRITE_THROUGH`). The job queue
      ([platform](../spec/platform.md), "Jobs") comes with the app, on M5's
      job lock and per-game service.
      `IUserRegistry`, the current user's 64-bit registry the install
      writes (layer values, the graphics preference), and `IRegistry`'s
      value-name and DWORD reads get their Windows implementations; the
      transaction's shared places (that registry, the machine's and the
      layer folder) and the start-up layer-file cleanup are wired.
      Checked on Windows: `FileLocks`' write open reports a DLL another
      process has loaded; the per-game store's named mutex, created by the
      elevated CLI, still opens from the unelevated app (and the reverse);
      `GameIdentity` expands 8.3 path parts; an install record set read-only
      is replaced and removed.
- [ ] **M8. Beyond the core.** "Aim for" and compare; RTX Remix; VR; the
      tray; the shared compatibility results (the Cloudflare Worker);
      emulator config edits; itch; verdicts outside the report corpus, as
      data; the log drawer's pop-out. Net gains a JSON POST (community
      results).
- [ ] **M9. Parity.** Every behaviour of the reference is either done or
      dropped on purpose and listed. The README is written for users.

## After parity

Ideas to expand into specs once M9 is done; none of them is in scope before
it.

- **Frame generation on its own**, configurable per game: OptiScaler used only
  for frame generation, without neural rendering, in any game that ships an
  upscaler (DLSS, FSR 2+, XeSS), on any card. Frame generation needs the
  upscaler's motion vectors and depth, so a game without one is not covered.
  The first to do.
- **The remaster stack**, the layers beyond DLSS 5 (Decisions, "Purpose"),
  each one more choice for the route engine:
  - upscaling and anti-aliasing: Luma's mods add DLSS to games without it
    (its generic Unreal Engine mod replaces UE4's TAA), which moves such a
    game to a route with its own DLSS;
  - HDR: RenoDX's per-game add-ons first, Special K's retrofit where none
    exists, RTX HDR through the driver; each route states whether HDR and
    neural rendering go together;
  - frame pacing: a limiter and Reflex injection (Special K, GPL: installed
    as a component, its code never copied), and a frame cap for games whose
    physics breaks at high frame rates;
  - per-game fixes as data: launch arguments and driver profile settings,
    applied and undone like any install step, with the preview and the
    record;
  - the per-game knowledge (which game has which mod, fix or cap) comes from
    a curated catalog in the repository, refreshed by a script and reviewed
    by hand, never read live from the wikis, whose tables are written for
    people and whose licences decide what may be copied.
- **DLSS preset per game** through the driver profile (render preset, the
  transformer model), next to M5: an updated runtime without the preset it
  was built for gives half the gain.
- **NVIDIA Smooth Motion per game** through the driver profile, for games
  with no upscaler (D3D11 and D3D12, RTX 40 and 50); the routes already say
  where it must be off.
- **Per-game profiles** exported and shared, on top of M8's shared results.
- **One in-game panel**: today each route shows its own overlay and keys
  (ReShade's, OptiScaler's, the add-ons' hotkeys, Remix's Alt+X); one place
  that shows what is active and switches each feature on or off.
- Every feature that injects into a game refuses games with anti-cheat, as
  DLSS 5 does.

## Dropped

Out of scope: the tool is about games.

- Video: DLSS 5 on video playback ([video](../spec/video.md) keeps the
  reference's behaviour as a record).
- YouTube.
- Webcam.
- Screen capture.
