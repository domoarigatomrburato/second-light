# Brief: M5, every process's image path, elevated and protected ones included

Branch `m5/process-images`, from main (b0c5af2), in the clone `D:\code\second-light` on the Windows laptop. Local gate
unelevated, with Developer Mode on (the Core tests create symbolic links) and `TEMP`/`TMP` pointed at `D:\tmp`, a folder
shaped like the runner's (`gate.yml`, "Put the temp folder on the runner's local disk"). Draft pull request into `main` of
`domoarigatomrburato/second-light`; never push to `main`, never merge.

## Why

The first unelevated gate on the laptop (2026-12-01) failed one test: `WindowsProcessesTests.A_protected_process_still_reports_its_image`
read `null` for `csrss.exe`. `WindowsProcesses` opens each process with `PROCESS_QUERY_LIMITED_INFORMATION` and calls
`QueryFullProcessImageName`; an unelevated tool is refused that right on SYSTEM's processes, so the test passed only on
the runner, which is elevated. The tool itself always runs unelevated (platform.md, "Elevation").

The same refusal hits a game started **as administrator**: its path reads `null`, `RunningGames.Inside` skips it, and
`FolderRefusals.GameRunning` never names it. Phase 1's held-file check and the transaction's rollback still protect the
folder, but the person is told a file is held instead of that the game is running. The Python reference did not have
this gap in the install's check: `core/installer.py:_running_processes` matched the names `tasklist` lists, which
covers every process (with false positives by name); `core/watch.py:_image_path` had the same limited-right read the C#
has.

install.md ("To verify", "Process image paths") asks for exactly this: that a non-elevated process cannot always read an
elevated process' image path, and what the fallback is. watch.md ("To verify" 4) asks that a protected game still
reports its image.

## Settled design

One way to read an image path, for every process: `NtQuerySystemInformation` with `SystemProcessIdInformation` (88),
which takes a process id and returns the image name the kernel recorded at start, with no handle to the process. Not a
fallback beside `QueryFullProcessImageName`: with two ways the NT-to-Win32 conversion would run only on the rare
processes, the ones the check exists for, and a fault there would hide until a game ran elevated.

- The name comes in NT form (`\Device\HarddiskVolume4\Windows\System32\csrss.exe`). `VolumeRoots` turns it into
  Win32 form: one table per `List()` call from every volume (`FindFirstVolume`/`FindNextVolume`, `QueryDosDevice` on
  the volume's name for its device, `GetVolumePathNamesForVolumeName` for its mount points, a drive letter preferred
  over a folder mount); the device must be followed by `\` (`HarddiskVolume1` is not a prefix of `HarddiskVolume10`),
  compared ignoring case. `\Device\Mup\server\share\...` becomes `\\server\share\...`. A device with no mount point, or a
  name that is not a device path (`Registry`, `MemCompression`), reads as no path.
- A process with no image (System, Idle, Registry, Memory Compression), one that has gone, or any status other than
  success: a null path, never an exception, as today. Volumes that cannot be listed throw `Win32Exception`, as an
  unreadable snapshot does: an empty table would read every process as pathless and let an install run beside a game.
- One buffer of the longest Win32 path, `MaximumLength` capped to what `UNICODE_STRING` holds (65,534 bytes).
- Interop with `LibraryImport`, `DefaultDllImportSearchPaths(System32)`, as `Signatures/NativeMethods.cs` does; the
  ToolHelp snapshot stays as it is (the ids and nothing else); `OpenProcess` and `QueryFullProcessImageName` leave
  `NativeMethods.txt`.

A probe on the laptop before the brief (unelevated, 168 processes): 67 processes readable both ways gave the same path
in both (0 differences); 97 were readable only through `SystemProcessIdInformation` (services, `csrss`, `wininit`,
`smss`, Defender, NVIDIA's containers); none only through the old way; Idle refused, System empty, Registry named
`Registry`. The whole list took 12 ms.

## Tests first

`tests/SecondLight.Windows.Tests/Platform`:

1. The four tests of `WindowsProcessesTests` stay as they are; `A_protected_process_still_reports_its_image` must pass
   unelevated.
2. A process started through a symbolic link to `System32` (a folder link in a temp folder, `cmd.exe /c pause` started
   through it) reports its final path, `System32\cmd.exe`: the image path is what `RunningGames` compares with the
   game folder's final path.
3. `VolumeRootsTests` (internal, through `InternalsVisibleTo`, over a table the test builds): a drive-letter volume; a
   volume mounted in a folder; `HarddiskVolume1` against a `HarddiskVolume10` path; a device compared ignoring case;
   a network path through `Mup`, with and without a redirector's own `;` components; an unknown device; a name that is
   not a path. `VolumeRoots.Read()` on the real machine is covered end to end by item 1 and 2 (the test process on
   the Dev Drive, `cmd.exe` and `csrss.exe` on the system drive), with no member kept for a test.

Added in review: the table takes every drive letter's device first (`QueryDosDevice` on `X:`), so a letter no volume
list names (an encrypted container, a RAM disk, `DefineDosDevice`) still converts, as `QueryFullProcessImageName` did;
then each other volume's first folder mount. A volume whose device or mount points cannot be read throws instead of
being left out.

## Stop

If a test above fails for a reason the design does not foresee (a path that differs from what Windows' own conversion
gives, a status other than success for a live process), stop and report the evidence; do not widen the conversion.

## Checks

`dotnet test --project tests/SecondLight.Windows.Tests` while iterating; `dotnet run gate.cs -- fix` once at the end,
unelevated. Then `/simplify` and `/code-review` at `high` on the diff; the draft PR's run on `windows-latest` must be
green.

## Report

The probe's and the tests' evidence for install.md's and watch.md's "To verify" rows; the local gate and the Windows run
(tests, coverage); the PR and the branch head.
