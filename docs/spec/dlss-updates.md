# DLSS files kept current

NVIDIA's DLSS runtimes (super resolution, frame generation, ray
reconstruction) are shipped by games and then left at whatever build the
studio released, often for years. This area finds those files in every
64-bit game of the library, including games DLSS 5 was never installed
into, reads their versions, compares them with NVIDIA's newest, replaces
them on request, and puts the game's own back on request. Read from the
reference's `core/dlssupdate.py`, `core/dlss.py` (the file walk),
`core/sources.py` (NVIDIA's build list), `core/ui/ctl_dlss.py` and
`core/ui/dlsspage.py` (behaviour only), the README sections "Keeping a
game's DLSS up to date", "The dlss page" and "Is it safe", the old suite's
dlss-update section and its dlss-page check (both in the history before the
`python-reference` tag), and the 10 bug reports that show a game updated on
this page.

Related specs: [net](net.md) (downloads, archive safety),
[components](components.md) (NVIDIA's build list), the game-reading spec
(the file walk's budgets, the anti-cheat markers) and [install](install.md):
the update is a layer of the one install record, written by install's
transaction with install's backups ("Layers"). Where this spec
depends on them it says what it needs.

## What the user gets

### The three runtimes

| Family | File | Label shown |
| --- | --- | --- |
| super resolution | `nvngx_dlss.dll` | super resolution |
| frame generation | `nvngx_dlssg.dll` | frame generation |
| ray reconstruction | `nvngx_dlssd.dll` | ray reconstruction |

(`dlssupdate.py:89-97`.) Always listed in that order. Neural rendering
(`nvngx_dlssnr.dll`) is not among them: NVIDIA's SDK does not carry it
(`sources.py:1107-1110`). Streamline files (`sl.*.dll`) are never touched.

### Which games and which files are listed

- **Games.** Every library game that has an executable, is not hidden, is
  and is 64-bit. A game whose bitness is not read
  yet is neither checked nor skipped: it is read once the library knows it.
  32-bit games are counted ("N 32-bit games skipped") and never listed or
  updated, because NVIDIA publishes these runtimes for 64-bit Windows only
  (`ctl_dlss.py:55-68`, `dlssupdate.py:494`, `dlssupdate.py:705-709`).
- **Files.** Each file with one of the three names, found by the bounded
  walk the game reader uses (see below), plus the same names directly in the
  game folder and the install folder, plus every path the install record's
  `dlss-update` entries name (the record knows where a file this tool
  changed is, even when the walk ran out of budget before reaching it). A file counts only when its PE
  header says x64: a 32-bit runtime inside a 64-bit game is not listed
  (`dlssupdate.py:454-482`, `:505`).
- **Never listed:**
  - anything under the feeder's `host64` helper folder;
  - a runtime a DLSS 5 install wrote where the game had none (its entry has
    no original): it is ours, not the game's (`:503-509`, `:390-419`);
  - the second and later spellings of one file (junction, 8.3 name, absolute
    and relative): one file, one entry, keyed by its resolved path.
- **Copies.** The same runtime in two folders of one game (an engine's
  plugin folder and a storage folder) is two entries, listed as one line
  that says "2 copies" per family. An update replaces every copy; each copy
  has its own backup and record entry.
- **A game with no such file** has no row. The page says how many games
  were checked and how many 32-bit games were skipped
  (`dlsspage.py:147-178`).

### The walk (shared with game detection)

These parameters come from the reference and are what finding DLSS evidence
needs; the game-reading spec owns them. The update area needs these
properties from it:

- File names, case-insensitive: the three above (detection also looks for
  `sl.interposer.dll` and `sl.dlss.dll`; this area filters to the three).
- Depth 9 below the game folder, at most 6000 folders, and a cancellation
  token; never a wall clock, so what is found does not depend on the disk's
  speed (`dlss.py:162-164` had a 6 s limit; aligned with
  [library](library.md)'s walk).
- Folders that never hold DLLs are skipped by name (`content`, `paks`,
  `saved`, `logs`, `movies`, `sounds`, `music`, `videos`, `localization`,
  `shadercache`, `derivedcache`, `cache`, `textures`, `maps`, `levels`,
  `audio`, `data`, `assets`, `mods`, `screenshots`, `steamapps`, `redist`,
  `_commonredist`, `host64`, `reshade-shaders`) and dot-folders, except a
  skipped folder that has a direct child named `streamline`, `dlss`,
  `nvidia`, `ngx`, `nvngx`, `binaries`, `plugins`, `win64`, `x64` or `bin`,
  which is entered and then followed only through such children
  (NBA 2K27 keeps Streamline in `data\streamline`) (`dlss.py:117-161`).
- The install folder is skipped by detection (what is there is ours); this
  area adds it back by direct lookup.
- One walk per game per run is remembered; an install, an update or "check
  again" forgets it.

Changed from the reference: the walk stops after 6 matches
(`dlss.py:334`). A game with more than six matching files (several engine
plugin folders, each with three runtimes) silently shows only some of them,
and an update then leaves the others on the old build. The stop is a
detection shortcut ("one hit is enough to know the game has DLSS") and must
not apply to this area: ask for every match, bounded by the folder and time
budgets only.

Changed from the reference: when the folder budget ends the
walk, the game's row says "search stopped early: more files may exist"; the
reference only logs it (`dlss.py:301-307`). A read that may be incomplete
must say so, because "every game is on NVIDIA's newest" would otherwise be
a claim about files nobody looked at.

### Reading a version

The version of a runtime is the file version stamped in its version
resource (the fixed file info, four numbers), shown without a zero fourth
part: `310.8.0.0` reads `310.8.0`, `310.0.0.0` reads `310.0.0` (`pe.py:63-74`). Versions compare as
numbers part by part, never as text: `310.10.0` is newer than `310.9.0`, and
`310.10.0` and `310.1.0` must not read as equal (`installer.py:1435-1445`).
A file with no readable version has the empty version: it is listed, never
called outdated, and never offered an update.

The reference reads the resource through a Windows API and returns nothing
on any other host (`pe.py:75-76`). Changed from the reference: the C#
reader parses the PE resources itself, so the unit tests read real version
stamps on macOS and Linux (see Fixtures).

### Which build is NVIDIA's newest

- The list is [components](components.md)' "NVIDIA runtimes" resolution,
  owned there and remembered per run; this area adds no source of its own
  and does not fall back to the mirror: the page promises NVIDIA's newest.
- NVIDIA publishes the three runtimes in its public SDK repository
  `NVIDIA/DLSS`, in the folder `lib/Windows_x86_64/rel`, at each release
  tag. The tag is found from the redirect of
  `https://github.com/NVIDIA/DLSS/releases/latest` (a HEAD request, which
  costs no API request and still answers when the 60 anonymous API calls an
  hour are spent). Each file is
  `https://raw.githubusercontent.com/NVIDIA/DLSS/<tag>/lib/Windows_x86_64/rel/<name>`
  (`sources.py:188-206`, `:1111-1157`).
- One tag supplies all three families. The build is labelled
  `<tag without v> (NVIDIA SDK)`, for example `310.9.1 (NVIDIA SDK)`: the
  label says which SDK, because NVIDIA versions each runtime separately and
  the label must not claim to be each file's own version
  (`sources.py:1137-1140`).
- An unreachable redirect gives no list. That answer is never remembered, so
  one blip does not hide NVIDIA's builds for the rest of the session
  (`sources.py:1131-1135`).
- The newest is remembered for the run once it has an answer. **check
  again** asks again, so a window left open for days sees a build published
  meanwhile. What was known stays until a new answer replaces it, so an
  update right after a failed check still has a build to take
  (`dlssupdate.py:564-601`).
- The last known newest is saved with the scan. When NVIDIA cannot be
  reached, rows are still shown with the last known newest and the band says
  "offline: newest from an earlier check". With no earlier answer the page
  says "the newest builds could not be read - versions are shown as found",
  claims no game is behind, and an update is refused with: "NVIDIA's build
  list could not be read. Check the connection and try again."
  (`ctl_dlss.py:457-462`, `dlsspage.py:176-181`, `dlssupdate.py:965-972`).

### Is a file behind

A file is outdated, and only then offered an update, when all of these hold:

1. there is a newest build for its family;
2. its state is not "install" and not "missing";
3. it has a readable version, and
4. its version is lower than the version stamped in NVIDIA's published file
   of its family at the newest tag.

A version equal or higher is current: a game that ships a newer preview
build is never downgraded.

Changed from the reference: it compared a file with the SDK tag number and,
since NVIDIA versions each runtime on its own and a file can stamp lower
than the tag, skipped a file whose recorded label was the newest's
(`dlssupdate.py:604-612`). A file copied by another tool or by the game's
own patch, though NVIDIA's current file, was then offered an update again
and again. The published file's own stamp is read once per NVIDIA tag: the
three files of a new tag are downloaded once (they are needed for the
update anyway), their versions read, and the result cached by tag in the
per-user cache ([net](net.md)), so a check makes no further download until
NVIDIA publishes a new tag.

### Update, one game

Pressing update on a game's row, or the game page's line, replaces the
game's outdated runtimes with NVIDIA's newest. **The update is an install
transaction of the `dlss-update` layer** ([install](install.md), "Layers"):
the one record, the one backup step, the one recovery. Changed from the
reference: it replaced file after file with a record and backups of its own,
so a failure part way left some runtimes updated and the text had to say
which (`dlssupdate.py:943-1015`, `:810-940`, `:160-161`). Here a game's update
commits whole or rolls back whole, and "Nothing was changed" is true of
every failure. Steps, in order; the first failing step stops it and says
why:

1. **Guards.**
   - Not a 64-bit game: "Only 64-bit games are offered: NVIDIA publishes
     these runtimes for 64-bit Windows."
   - A process is running out of the game's folder (or its install folder),
     children of such a process included: "`<name>` is running from this
     game's folder. Close it first - Windows does not let anything replace a
     file a running program has open." Refusal kind: running.
   - Anti-cheat present and not allowed: see Online games.
   - Install's refusals for any write into the folder ([install](install.md),
     "Refusal checks"): an open record is recovered first; a record of a
     newer format, or damaged, is refused with install's texts; the folder
     must be writable (install's access check, worded for Xbox and Game Pass
     folders, kind: readonly) and the drive must have room for the new files
     beside the backups. A record whose replay is unknown is no reason to
     refuse ("Layers").
2. **Read the game's files live** (not the cached row) and keep the
   requested families (a game's update takes every outdated family unless
   the caller limits it). Nothing found: "No 64-bit DLSS runtime of this
   game was found to update." (kind: nothing).
3. **Fetch NVIDIA's newest.** None: the offline message above (kind:
   offline).
4. **Per file**, in this order:
   - "set by the DLSS 5 install" is skipped: "set by the DLSS 5 install -
     change it in the game's settings";
   - "missing" is skipped: "the file is gone - restore original puts the
     game's own back";
   - no newest for the family: "NVIDIA publishes no build of it";
   - not outdated: "`<version>` is current";
   - otherwise it is replaced. None left: nothing is written and each
     file's reason is the answer (kind: nothing).
5. **The plan**: one placed file per runtime to replace (NVIDIA's file,
   class `component`, layer `dlss-update`); every other entry of the record
   kept as it is, of either layer, except a `dlss-update` entry whose file
   and backup are both gone, which is dropped with the line "`<name>` and its
   backup are both gone. Verify the game's files in its launcher to get it
   back."
6. **Gather** NVIDIA's files through the shared download path and cache
   ([net](net.md), [components](components.md)): each must be signed by
   NVIDIA Corporation (see the requirements below), be a 64-bit Windows DLL
   of at least 200,000 bytes, and stay under the size ceiling (an HTML error
   page, a cut transfer and a 32-bit file fail). Failure: "`<file>` could not
   be downloaded: `<first line of the cause>`. Nothing was changed." (kind:
   offline). A bad download never reaches the game folder.
7. **Read the targets again.** Another writer may have been at them during
   the download: each must still exist and still have the version step 2
   read. Otherwise: "`<file>` changed while the update was downloading
   (`<old>` -> `<now or gone>`). Nothing was changed; check again."
8. **The transaction**, as install runs it: the record written first, each
   game file backed up by install's backup step before it is replaced (next
   section), each new build written beside its target and renamed over it,
   the record committed last. A failure rolls the game back: "Windows
   refused to replace `<path>` (`<reason>`). Nothing was changed. Close the
   game and its launcher; a read-only file needs its attribute cleared."
   (kind: readonly), or install's own text for a backup that cannot be
   made, a full disk or a held file.
9. The report line per file is `<family label>  <old> -> <new>`, plus "(the
   game's own is kept beside it)" when this update backed up the game's
   file.

#### What happens to each file

Install's backup rules decide ([install](install.md), "Backups of the
game's own files"); for the three runtimes they mean:

| On disk now | What the update does |
| --- | --- |
| the game's own: no entry names the path | backs it up as the game's own (`.second-light-backup`), then writes the new build |
| a `dlss-update` entry, the file as this tool wrote it (by hash) | writes the new build; the backup stays, so the original is still the game's own |
| a `dlss-update` entry, the file is the game's original again (a launcher verified its files) | writes the new build; the backup stays |
| a `dlss-update` entry, another file (the game patched itself; another tool wrote a build) | the old backup is superseded (`.second-light-superseded`, named in the report); the file there now is backed up as the game's own; the new build is written |
| a file under the backup name that the record does not list | not trusted: held until commit, as install says |
| a DLSS 5 install's entry | not updated ("set by the DLSS 5 install") |

"Ours" is decided by the recorded hash. Changed from the reference: it used
version plus size to recognise its own file when keeping a backup, when
settling and when restoring (`dlssupdate.py:378-384`, `:854`, `:756`,
`:1063`, `:1104`) and the hash only when withholding a backup (`:364-375`);
two files of equal version and size but different bytes (a modded or
re-signed copy) were therefore taken for ours.

### The record

The update writes the one install record ([install](install.md), "The
install record"), in the game's install folder, so a game folder that is
moved takes record and backups with it. Its entries are the `dlss-update`
layer's: path, class `component`, what was written (hash, size) and the
game's own file as the original (hash, size, attributes, modified time, its
backup). A record the update alone wrote has no DLSS 5 install part.

- The family comes from the file name. The game's own version is read from
  the backup, the written one from the file: the record holds no versions
  and no build label. Changed from the reference: it recorded `original`,
  `written`, `label` and `at` per file; the versions stamped in the files
  say the same and cannot drift from them.
- Reading goes through install's reader: entries outside the game folder
  are ignored, a damaged record is refused for the update and the restore,
  as for an install. A `dlss-update` entry whose file name is not one of the
  three runtimes is listed nowhere on this page and logged; install's
  uninstall still handles it.

### The states of a file

Each listed file is in exactly one state, read from the record and the
disk; a read hashes nothing:

| State | When | Offered |
| --- | --- | --- |
| original | no entry names the path | update, when outdated |
| updated | a `dlss-update` entry names it and the file is there | update when outdated; restore original |
| install | a DLSS 5 install's entry names it, with the game's file as its original | nothing here: "set by the dlss 5 install" and a link to the game's settings |
| missing | a `dlss-update` entry names it, the file is gone, and its backup is there | restore original |

A DLSS 5 install's entry with no original (a runtime the install placed
where the game had none) is ours, not the game's: it is not listed.

Changed from the reference: a separate pass reconciled its record with the
disk at the start of every update and restore, with a table of its own
(`dlssupdate.py:732-793`). The transaction decides each entry from the disk
and the hashes as install does, when it runs; a read never writes.

### Restore original

Puts the game's own runtimes back: install's taking back of the
`dlss-update` layer ([install](install.md), "Layers"), all of it or only
some families. It is driven by the record and the backups, not by the scan,
so a runtime that is gone, unreadable or no longer 64-bit still has its
original put back. No `dlss-update` entry for the families asked: nothing
happens. A running game is refused ("`<name>` is running from this game's
folder. Close it first."). Restore has no anti-cheat guard (it puts the
game's file back) and no 32-bit guard. It is always a transaction that keeps
everything else on the record and deletes the record when nothing remains;
it commits whole or rolls back whole.

Per entry taken back:

| On disk | What happens | Report |
| --- | --- | --- |
| the file as written, backup valid | the game's own back from its backup; the backup deleted | `<family>  <was> -> <restored version>` |
| the file gone, backup valid | the game's own back | `<family>  missing -> <restored version>` |
| the game's original again (a launcher verified its files) | the now redundant backup deleted; the file stays | "the game's own `<version>` was already back" |
| another file (the game patched itself, another tool wrote) | the file stays; the backup superseded | "`<name>`: changed to `<version>` since the update - left as it is; the earlier original is kept as `<superseded name>`" |
| the game's original again, backup changed | the file stays; the backup left as it is; the entry dropped | "`<name>` is the game's own again; `<backup name>` is not the file that was recorded and is left as it is" |
| the file as written or another file, backup changed | the whole restore refused, nothing written | "the backup of `<name>` is not the file that was recorded, so nothing was changed. Verify the game's files in its launcher, then try again." |
| the file as written, backup gone | ours deleted; the entry dropped | "the backup of the game's own `<name>` is gone, so the updated file was removed. Verify the game's files in its launcher to get the original back." |
| another file, backup gone | the file stays; the entry dropped | "the backup of the game's own `<name>` is gone - the `<version>` there now stays" |
| both gone | the entry dropped | "`<name>` and its backup are both gone. Verify the game's files in its launcher to get it back." |

Deleting our build when the game's own is lost keeps one rule for every
layer, and keeps the update's build from ever being taken for the game's own
by a later update (no entry would name it). Changed from the reference: it
left the updated file in place.

A failure rolls the restore back whole: "Windows refused to replace
`<path>` (`<reason>`). Nothing was changed. Close the game and its
launcher."

### How a DLSS 5 install and the update stack

One path has one entry and one owner ([install](install.md), "Layers"):

| Order | Result |
| --- | --- |
| update, then a DLSS 5 install that leaves the runtime alone (most routes; "keep the game's DLSS") | the entry stays the update's; the file reads "updated"; the game runs the updated build under DLSS 5 |
| ...then removing DLSS 5 | only the DLSS 5 install is taken back; the record keeps the update's entries; the file still reads "updated" |
| ...or restore original while DLSS 5 stays | only the update is taken back; DLSS 5 stays as it is |
| update, then a DLSS 5 install that places its own build at the path (a pinned `nvngx_dlss.dll`, the ray-reconstruction swap) | the install takes the entry over: the update's build goes at commit, the game's own stays the original; the file reads "install". Removing DLSS 5 puts the game's own back, not the update, and this page then offers the update again |
| a DLSS 5 install swapped the file first, then an update | refused for that file: "set by the DLSS 5 install"; after removing DLSS 5 it can be updated here |
| a DLSS 5 install adds a runtime the game never had | not listed here |

Changed from the reference: its two records stacked by suffix, so removing
DLSS 5 put the update's build back, and a restore under DLSS 5 was refused
until DLSS 5 was removed (`dlssupdate.py:43-58`). One entry per path makes
the install's take-over drop the update; the update is one press away
again.

After a DLSS 5 install, uninstall, autopilot run or library-wide update,
the affected game is read again (queued, one at a time, a game not queued
twice) so its row and its page do not show the build from before.

### Online games and anti-cheat

Both a changed DLSS file and a swap by a launcher's verify can trip an
anti-cheat; for anything played online the README's advice is to leave the
game's own files alone (README "Keeping a game's DLSS up to date").

- **Detection** is [library](library.md)'s one detector, by files in and
  around the game and install folders (BattlEye, Easy Anti-Cheat, Riot
  Vanguard, GameGuard, XIGNCODE3, Denuvo Anti-Cheat, PunkBuster, FACEIT AC,
  Ricochet including Call of Duty's `cod.exe`, EA Javelin, ...). It returns
  the product name and the files it found. It **fails closed**: a folder it
  cannot read is treated as an anti-cheat present, as in
  [watch](watch.md). Changed from the reference: a detection failure read as
  no anti-cheat (`dlssupdate.py:666-679`).
- **update all never takes** a game with an anti-cheat.
- **Updating one game by hand** asks first, naming the product and the files
  it rests on: "`<product>` - update anyway?" / "`<game>` ships `<product>`
  (`<files>`). An anti-cheat can read a changed DLSS file as tampering, and
  online that can mean a ban. The game's own files are kept either way."
  with the buttons "update anyway" (danger style) and "cancel". The
  guard refuses the update with "`<product>` is installed with this game. An
  anti-cheat can treat a changed DLSS file as tampering; for anything played
  online, keep the game's own." when the caller did not allow it, so a path
  that skips the question cannot skip the guard (kind: anticheat).
- **Keep its own.** A per-game switch ("keep its own" under the game's
  update; "allow updates" takes it back), stored by the game folder in the
  user's settings (`settings.json`'s `dlss_hold`, the game folder normalised
  and compared as [platform](platform.md)'s game identity; a folder written
  by hand that does not normalise is ignored, never an error). update all
  leaves such a game out; updating it by hand
  asks "`<game>` is kept as it is - update anyway?" ("You marked this game to
  keep its own DLSS files, so update all leaves it out. The game's own files
  are kept beside the new ones either way."). As for an anti-cheat, the guard
  refuses the update with "`<game>` is kept as it is: you marked it to keep
  its own DLSS files." when the caller did not allow it (kind: kept). Anti-cheat takes precedence
  over this question when both apply. This switch exists because a game can
  be online with no file the tool can recognise (a Black Ops 7 update all
  went through before the marker `cod.exe` was known, #856).
- A game's page line for an anti-cheat or kept game is drawn without the
  accent: it is information, not a suggestion.
- Hidden games are listed nowhere on this page and update all never changes
  their files.

### Update all

`dlss_todo` = rows that are behind, with no anti-cheat, not kept, not
running (as of the last process snapshot), not hidden
(`ctl_dlss.py:153-159`). Update all stays opt-out (every game behind, unless
kept), because the anti-cheat detector fails closed: a game whose folder
cannot be read is left out like one with an anti-cheat. Behaviour:

- The button reads "update all (N)" and is absent when N is 0.
- A confirmation lists up to four names and "and N more": "update dlss in N
  games?" / "`<names>`. Each game's own files are kept beside the new ones;
  restore original puts them back." with "update" and "cancel".
- Games are updated one after another, never in parallel, each under the
  job lock installs, autopilot and uninstall take ([platform](platform.md),
  "Jobs"; the app's queue waits on it in M7): two writers of one runtime at once is how the game's own file gets
  lost. A job that waits for another says so in the status line ("waiting:
  update all").
- Each game runs the whole single-game update above, so every guard
  applies again at that moment: a game that started running meanwhile is
  refused and counted as failed.
- A game's update is one transaction: a failed game is rolled back whole and
  the next game goes on.
- A game that finished with nothing to do (everything current by then) is
  not counted. The status line ends "dlss: N updated" and, when some
  failed, ", M failed - `<up to three names>`" (`ctl_dlss.py:706-716`).

### The page and the game page

- **Page rows** are ordered once per scan, then kept (a row that jumps
  while its update runs loses the person's place): first the games that can
  be updated now, then games that are behind but need a look (anti-cheat,
  running, kept), then the rest, each by name; new rows after the ordered
  ones (`ctl_dlss.py:129-151`).
- **Header** says "N games behind NVIDIA's newest" with "N to update now, M
  need a look first", or "every game is on NVIDIA's newest", or the offline
  texts above. The band says "newest from nvidia: `<versions>`", how many
  games were checked and how long ago, how many 32-bit games were skipped,
  and "offline: newest from an earlier check" when it applies.
- **Empty states:** no library ("no games yet" and a way to the games);
  never read ("not checked yet" and "check my games"); reading ("reading N
  of M - `<game>`"); no 64-bit games ("no 64-bit games in the library");
  none found ("none of the N games checked ship NVIDIA DLSS files").
- **A row** shows, per runtime, `<version>  ->  <newest>` with the family
  label; "updated" with "the game's own `<version>` kept"; "running:
  `<process>`"; the anti-cheat name; "kept as it is"; "set by the dlss 5
  install" with a link that opens the game's page; "missing"; "N copies".
  A failed update leaves its reason on the row, with the game's folder
  replaced by "the game folder" in the text.
- **The game's page** carries a line while the game is behind:
  `<first behind family> <version> -> <newest> [and N more] [- <anti-cheat> |
  - kept as it is]`, where N counts the other behind families (families, not
  files) (`ctl_dlss.py:172-196`). Pressing it shows the dlss page and runs
  the update; when a scan of every game is running, the update waits for the
  scan to end instead of being dropped (`:546-557`, `:489-496`).
- Progress of a download is reported as a percentage, at most about every
  0.15 s.
- A job that raises while its answer is shown still ends the job and clears
  the busy flag; otherwise a "working" row would block every later job
  (`ctl_dlss.py:626-640`).

### Stale reads

What the page shows is the last read, and a read goes stale. The rules:

- **Writes never trust a stored row.** The rows are for display. Update and
  restore read the files live just before acting, and replace-time checks
  (above) read the target again after the download. "Behind" in the cache
  never authorises a write by itself.
- **When games are read.**
  - A few seconds after the window opens, quietly, when the last full read is
    older than 24 hours or the library has games not read yet (a game whose
    bitness is not known is waited for). If the library scan or an install
    is running, try again 15 s later (`ctl_dlss.py:203-260`).
  - When the page is opened under the same conditions.
  - On **check again**: every game, with the newest builds asked for again
    and every walk forgotten.
  - A read started only because the library has new games reads those games
    and the games whose folder changed since their last read; it keeps the
    time of the last full read, so the day-old read still comes when due.
  - A read does not start while another job holds the busy flag, nor while
    the library is being read (a game mid-enrichment has no bitness and was
    once counted "32-bit skipped" for a day); it starts when that ends,
    once, however often it was asked.
- **After a change** the affected game is read again at once (its own job,
  an install, an uninstall), not at the next day-old read.
- **Rows read while a scan runs** go on top of the scan's answer, which may
  have read that game before its files changed.
- **Running games** are re-checked from one process snapshot (shared by all
  games, never one per game) when the page is shown, so "running:" does not
  outlive the game.
- **Saved read.** `dlss-scan.json` in the settings folder holds the last read
  so the page opens with rows at once and is usable while a new scan runs.
  It holds the time, NVIDIA's newest per family (label and version), per
  game folder its entries (path, family, version, state, the game's own
  version when updated, whether a backup exists), anti-cheat and its files, the running process,
  a stamp, the counts of 32-bit games and of games seen, the row order and an
  offline flag. It is written atomically; a file that is not that shape reads
  as empty (`dlssupdate.py:1149-1170`).

Changed from the reference: the stamp that decides whether a game is read
again is the newest modification time of the game folder and the install
folder themselves (`ctl_dlss.py:71-83`). A directory's time does not move
when a file deep inside it is replaced, which is what a launcher's verify
does to `Engine\Plugins\...\nvngx_dlss.dll`. Such a change stays unseen
until the day-old read. Keep a stamp per runtime file instead (path, size,
last write time of each file the read listed) and compare those few files on
a partial read and when the page is shown; a mismatch re-reads that game.

### Online and offline

The only hosts this area talks to are `github.com` (the tag redirect),
`raw.githubusercontent.com` (the files) and, through the shared path, the
API fallbacks. No game name or path is sent anywhere.

## What must never happen

- The game's own runtime is lost. At every moment of every operation the
  game's own file exists as the runtime, as its `.second-light-backup`, or
  under a superseded or held name of install's; nothing deletes a runtime
  that is not a build this tool wrote (by hash), or a backup that is not an
  exact copy of the recorded original.
- A backup is never overwritten, and never made from our own build.
- A DLSS 5 install's entry is never touched by an update or a restore.
- A running game's files are never replaced.
- An update never starts without its guards and the post-download re-read,
  and never half-writes a runtime (write beside, then rename).
- A download that is not a 64-bit DLL, or not NVIDIA's, never reaches a
  game folder.
- A record entry never leads outside the game folder and never supplies a
  backup path (install's reader).
- Update all never takes an anti-cheat game, a kept game, a hidden game or a
  running game.
- A game is never left part updated: its update commits whole or rolls back.
- Two jobs never write at once.
- "Nothing was changed" is never said after something was.
- Reading never writes (no record writes, no cleanup of backups), apart from
  the saved read itself.
- The update has no record, no backup suffix and no recovery of its own.

## Requirements added by the takeover and the rewrite

- **Verify what is written into a game.** A download is replaced only after
  it passes: the DLL checks above, and on Windows an Authenticode check that
  the file is signed by NVIDIA Corporation with a valid chain (an interface,
  so the test host supplies a fake). A cached download is checked again
  before use, not trusted for having been fetched once. The reference checks
  shape only, and `size` is always unknown (zero) for these files, so even
  the published-size check never runs (`sources.py:1150`,
  `dlssupdate.py:826-831`).
- **A size ceiling** of 256 MiB for one runtime (the largest published
  runtime plus a wide margin), enforced while streaming (see [net](net.md)).
- **Unsigned is refused.** A runtime not signed by NVIDIA Corporation never
  reaches a game folder, with: "`<file>` is not signed by NVIDIA - refusing
  to install it." A warning would still put an unverified DLL into a game.
- **Pin to the commit.** The file URL uses the tag the redirect named; a
  moved tag would change what a build means. Resolve the tag once and use
  that value for all three files of one answer (as the reference does) and
  for the cache key, so two files of one answer never come from different
  tags.

## Bugs and questionable choices in the reference not to port

- `dlssupdate.py:604-612`: the version rule compares file stamps with the
  SDK tag; see Is a file behind.
- `dlss.py:334`: the walk stops after 6 matches, hiding files from an
  update; `dlss.py:301-307`: an exhausted budget is only logged.
- `dlssupdate.py:378-384`, `:231-236`: ownership by version and size.
- `dlssupdate.py:796-806`: the copy is checked by size only.
- `ctl_dlss.py:71-83`: the stale-read stamp is a directory time.
- `dlssupdate.py:438-447`: detection's walk cache is reached into by its
  private key tuple to avoid a second walk. A shared walk result with a
  named interface replaces the reach-in.
- `dlssupdate.py:560-601`: the newest is kept in two process-wide caches,
  one in each module; "refresh" resets the other module's cache by hand
  (`:579`). One owner, one cache, one refresh.
- `dlssupdate.py:989-1000`: the update can take a specific older build
  (`build`), but nothing in the reference calls it with one. Dead: not
  ported. There is no "step back one build": restore original is the way
  back, and one way back is easier to keep correct.
- `dlssupdate.py:943-950`: `update` takes a `catalog` argument only so tests
  can pass one; the C# takes NVIDIA's list through an interface.
- `dlssupdate.py:160-161`, `:1010`: the "Nothing was changed" sentence is
  removed from an error text with a regular expression when some runtimes
  went through, and after the first refused runtime the others are not
  tried. A game's update is one transaction here: nothing is left part done.
- `dlssupdate.py:837`, `:846-849`: two of the failures raise with no refusal
  kind, so the page cannot draw them as their own state; give every refusal a
  kind.
- `dlssupdate.py:682-691`: the write probe creates a file in the game
  folder, and a crash leaves `.dlss5-dlss-write-test-*`; install's access
  check writes nothing.
- `ctl_dlss.py:55-68`: library "kind" and hidden-set are read from the UI
  controller; the game list must come from the library service so the
  engine (and its tests) do not need the window.

## To verify against primary sources

| Claim | Source that settles it |
| --- | --- |
| NVIDIA publishes `nvngx_dlss.dll`, `nvngx_dlssd.dll`, `nvngx_dlssg.dll` at `lib/Windows_x86_64/rel` of the `NVIDIA/DLSS` repository at each release tag, as plain files (not Git LFS pointers) | the repository tree and `raw.githubusercontent.com` answer for one tag; its README and licence |
| NVIDIA versions each runtime separately: whether a runtime's stamped file version can read lower than the tag, and by how much, for each family | the version resources of the three files at several tags; the SDK's release notes and version table |
| How to read a published file's version without downloading all three files (a ranged read of the resource section, a manifest in the repository, the release notes) | the repository; GitHub raw Range support |
| The published files are Authenticode-signed with a stable subject (`NVIDIA Corporation`) | `Get-AuthenticodeSignature` on the files; NVIDIA's signing documentation |
| Frame generation and ray reconstruction runtimes can be swapped independently of the game's Streamline plugin (`sl.dlss_g.dll`, `sl.dlss_d.dll`, interposer) without breaking the game | the Streamline programming guide's compatibility rules; reports of swaps (DLSS Swapper's notes); the 10 reports in the corpus that show swapped frame-generation files (1014, 289, 497, 579, 723, ...) |
| `https://github.com/<repo>/releases/latest` redirects to the newest non-prerelease, non-draft release by creation date, and a HEAD request is not counted against the API limit | GitHub docs on releases and rate limits |
| Windows reads the fixed file info's four numbers as NVIDIA's displayed version (and a string `FileVersion` can differ) | the version resource of real NVIDIA files; `VS_FIXEDFILEINFO` documentation |
| A running game, any process holding the DLL open, blocks replacing or renaming the file; a launcher's verify does not delete unknown files such as `*.second-light-backup` (Steam, Epic, GOG, EA, Ubisoft, Xbox) | each launcher's verify behaviour, tested; Windows file-sharing documentation |
| Anti-cheat treatment of a changed `nvngx_*.dll` per product | each vendor's FAQ; reports |
| Xbox and Game Pass folders refuse writes unless the publisher allows mods | Xbox app documentation for "Enable mods" |

## Fixtures

- **Runtime files with real version stamps:** the reference's `tests/fake_pe.py`
  (a PE32+ or PE32 with one `.rsrc` section holding a version resource,
  padded to a runtime's size, machine 0x8664 or 0x14C). Port it as a
  generator in the test project and keep the generated files out of the
  repository.
- **NVIDIA's list:** a tag answer `v310.9.1` and a catalog entry per family
  (`dlss`, `dlssd`, `dlssg`) with the label `310.9.1 (NVIDIA SDK)` and a raw
  URL; one answer with the tag `v310.9.16` (report 1014); the empty answer
  (offline). The old dlss-page check built these (`cat()` in
  `_tools/dlss_page_check.py`, history at `17d8a94~1`).
- **Game folders** the old page check built: Alpha Unreal (nested
  `Engine/Plugins/Runtime/Nvidia/DLSS/Binaries/ThirdParty/Win64/nvngx_dlss.dll`
  3.7.20 and `nvngx_dlssg.dll` 3.5.0 beside the executable), Bravo Current
  (310.9.1), Charlie Online (EasyAntiCheat folder, a read-only file), Delta
  Running (a running process), Echo 32-bit, Foxtrot no DLSS, Golf Storage
  (two copies of one build), Hotel Installed (a record whose DLSS 5
  install swapped `nvngx_dlss.dll`), Lima Partial (second runtime
  refused).
- **The old suite's dlss-update section** (`test_all.py` lines 12958-13383
  at `17d8a94~1`): about 45 checks over the reference's stacking and
  reconciling; each row of this spec's tables ("What happens to each file",
  "Restore original", "How a DLSS 5 install and the update stack") becomes a
  behaviour test.
- **Records:** install's format-1 cases gain a record the update alone
  wrote and one holding both layers, read, written back and taken back the
  same forever ([install](install.md), "Format 1 is frozen").
- **Real corpus lines:** the 10 reports listed above have the page's "updated
  on the dlss page to 310.9.1 (NVIDIA SDK); the game's own 3.7.0 kept beside
  it" evidence lines, in `_tools/reports/` (1014, 289, 275, 412, 461, 497,
  515, 579, 311, 723). The diagnosis area owns their text; this area
  supplies the facts (file path, the game's own and the written versions,
read from the backup and the file).
- **Anti-cheat folders:** from the diagnosis area's marker fixtures.

## Decided

1. **Frame generation and ray reconstruction** are offered by default, with
   super resolution, as the reference did and as the corpus's swapped
   frame-generation files show working; the Streamline row in "To verify"
   stays open, and a game it breaks is reported, not guessed at.
2. **Scan scope:** every library game with an executable, folders added by
   hand included; emulator entries are not games of their own and are left
   out.
