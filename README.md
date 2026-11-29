# Second Light for NVIDIA RTX

A Windows tool that gives your games a second light. It starts with NVIDIA's
DLSS 5 neural rendering: it sets it up in your games, checks that it works,
and keeps every game's DLSS files current. HDR, frame pacing and per-game
fixes come after.

**Status: being rewritten from scratch in C# with Avalonia.** Nothing here is
usable yet. The plan is in [docs/plans/rewrite.md](docs/plans/rewrite.md).

This project began as a fork of
[Kizzuwatnaa/DLSS5-Autopilot](https://github.com/Kizzuwatnaa/DLSS5-Autopilot),
whose Python app works today. That app, as it stood when the rewrite began,
is the tag `python-reference`: the rewrite takes what it does, not how.

Licence: MIT ([LICENSE](LICENSE), [NOTICE](NOTICE)).
