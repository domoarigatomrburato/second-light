# Brief: M5, two findings of the first `--check` on a real game

Branch `m5/check-fixes`, from main (b0c5af2), in the clone `D:\code\second-light` on the Windows laptop; independent of
`m5/process-images`. Local gate unelevated, Developer Mode on, `TEMP`/`TMP` at `D:\tmp`. Draft pull request into `main`
of `domoarigatomrburato/second-light`; never push to `main`, never merge.

## Why

`second-light "C:\Games\Steam\steamapps\common\Battle Chasers Nightwar" --check` on 2026-12-01 (notes in
`D:\code\second-light-lab\2026-12-01-battle-chasers-check.md`):

1. **`API: OpenGL (imports opengl32.dll, no DXGI)`**, then the OpenGL feeder as the only route. `BC.exe` is a Unity 5.5.3
   player linked into the executable (22 MB, no `UnityPlayer.dll`; `BC_Data\globalgamemanagers` beside it); it
   statically imports `opengl32.dll` and names `d3d11.dll`, `d3d9.dll`, `vulkan-1.dll` in its bytes. pe.md's Unity row
   is detected by `UnityPlayer.dll` only, so rule 8 falls to OpenGL: the mistake pe.md's own note (issues #46-#48)
   describes, on the player layout before Unity 2017.2. Unity picks Direct3D 11 on Windows unless started with a
   `-force-*` switch (pe.md, "To verify").
2. **`--help` mixes languages**: System.CommandLine's own words come out in the machine's UI language ("Utilizzo",
   "Argomenti", "Opzioni" on this Italian Windows) beside the tool's English text. platform.md: English only in v1. The
   build copies System.CommandLine's satellite assemblies (`it`, `de`, `fr`, ... in the output folder), and the parser
   picks the one matching `CurrentUICulture`.

## Settled design

1. pe.md's Unity row (Ale agreed on 2026-12-01): detected by `UnityPlayer.dll` beside the executable **or**
   `<exe stem>_Data\globalgamemanagers` (an older player linked into the executable); same result, DX11. The reason
   names what was found. Unity 4's `mainData` layout stays out: its default on Windows was Direct3D 9, which no rule
   here would know. `EngineRules` asks the folder for the data file only when `UnityPlayer.dll` is absent.
2. `SatelliteResourceLanguages` = `en` in `Directory.Build.props`: no package's translated resources ship, so every
   word the tool prints is English on every Windows. A translation (platform.md) adds its language there.

## Tests first

1. `EngineTests`: an executable importing `opengl32.dll` with `<stem>_Data\globalgamemanagers` and no
   `UnityPlayer.dll` is DX11 with reason Unity, the explanation naming the data file; a `_Data` folder of another stem,
   or a `_Data` folder without `globalgamemanagers`, does not make a game Unity (rule 8 stays OpenGL).
2. `HelpTests`: under `CurrentUICulture` it-IT, `--help` prints System.CommandLine's English headings ("Usage:",
   "Options:") and none of the Italian ones.

## Checks

`dotnet test --project` for Core and Cli while iterating; `dotnet run gate.cs -- fix` once at the end. `/simplify`, then
`/code-review` at `high`. Then `--check` on Battle Chasers again: the `arch` line must read DX11 with the Unity reason.

## Report

The two `--check` outputs, before and after; the local gate; the PR and its Windows run.
