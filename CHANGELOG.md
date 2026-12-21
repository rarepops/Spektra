# Changelog

All notable changes to Spektra are documented here. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.27.3] - 2026-12-22

### Changed
- `spektra-cli diff` counts everything when the two files have different sample rates. Its `Spectral` line (`MeanAbsDb`, `RmsDb`, `MaxAbsDb` and `WithinTolerancePct` in `--csv`) compared only the range both files can hold, so a 192 kHz file and a 48 kHz copy of it looked closer than they are; it now covers the higher rate's whole range. SAME or DIFFERS, and so the exit code, is decided as before, and nothing changes for two files with the same rate.
- The guides, the privacy policy and the npm page are corrected where they no longer matched the tools. Among others, the GUI guide named the wrong program for `spektra-cli audit` and `spektra-cli manifest`, the npm page did not mention `imposters`, and the README's command for checking a download now works when you downloaded only one of the files.

### Fixed
- `Compare…` shows both files in full when their sample rates differ ([#30](https://github.com/rarepops/Spektra/issues/30)). The two spectrograms share one frequency scale, and it stopped at the lower file's limit: next to a 48 kHz MP3, a 192 kHz FLAC was cut off at 24 kHz and looked like a 48 kHz file itself. The scale now runs up to the higher limit and the other file is blank above its own. `Diff` left that part out too, and now shows what only one of the files holds up there. When a difference cannot be worked out, the status bar says why; the view used to stay black, which there means identical.
- Spektra says so when ffmpeg or ffprobe cannot start, for example because an antivirus blocks it or the computer is out of memory. A tab used to hang on `Reading metadata…` or `Analyzing…`, and a folder analysis or a command broke off. A tab now shows the reason, a folder analysis and `audit` give the file an error row and carry on, and Duplicate Detective, Imposter Buster, `dupes` and `imposters` stop and say why (exit code `2`), because a library that was never read would look free of duplicates. The app never takes a failed start for damage to the file.
- On Linux, the command-line tool keeps its cache in your own folder on a machine where `~/.config` does not exist yet, such as a container, a server or a new account. It used to create a `Spektra` folder in whatever folder it was run from, start over with an empty cache when run from another one, and even look there for an ffmpeg to run. You can delete such a folder: it holds only that cache.
- `sha256sum -c SHA256SUMS.txt` works on Linux. The list published with every release so far had Windows line endings, so the check looked for files that do not exist.
- The npm package is current again. 0.27.2 never fully reached npm: the registry took longer to show one of its packages than the release waited, and the release stopped before the last one. It now waits up to half an hour for each. `npm install -g spektra-cli` kept installing 0.27.1 in the meantime.

## [0.27.2] - 2026-12-21

### Added
- A privacy policy, `PRIVACY.md`: Spektra collects nothing and sends nothing about you or your files. It names the three times the desktop app goes online (the update check, an update download and the ffmpeg download, each only when you ask for it or switch it on), what each one sends and to whom, and what Spektra keeps on your computer. The command-line tool never connects at all.

### Changed
- Nothing you can see. Spektra now runs on .NET 11 instead of .NET 10, and the downloads stay self-contained, so there is still nothing to install first. The command-line tool prints byte for byte what 0.27.1 printed across 103 invocations, and the app's first view of a test file is pixel for pixel the same as 0.27.1's. .NET 11 is supported until November 2028, as long as .NET 10 is, and needs nothing newer on macOS or Linux than 0.27.1 did; Windows Server 2012 and 2012 R2 drop off its supported list.
- Dependencies brought current, none of which changes behaviour: Avalonia 12.2.0, Microsoft.Data.Sqlite 11.0.0 (which now brings the patched SQLite library that Spektra used to pin by hand), Tmds.DBus.Protocol 0.95.2, and TUnit 1.90.1 for the test suite. Nothing in the dependency tree carries a known advisory.

## [0.27.1] - 2026-11-21

### Fixed
- The `Download ffmpeg` button, offered when Spektra cannot find ffmpeg, checks its download against a checksum again. Spektra pins one ffmpeg build by its checksum, but gyan.dev, where the download comes from, stopped serving the pinned 8.1.2 build when it moved on to 9.1, so the download fell back to gyan.dev's latest build, which Spektra has no checksum for, and installed it unchecked. It now downloads ffmpeg 9.1 and checks it before installing it.

## [0.27.0] - 2026-11-20

### Added
- A `Same name, different audio` section above the columns of Duplicate Detective's `Only differences` view. It lists every pair of files under different folders whose names say one track while the scan did not group their audio, which is the shape a cover sold under the original's name takes (another master or a remix can take it too, so nothing there calls a copy fake). Each pair is labelled by how the first 10 seconds of its two copies line up (`Doesn't line up`, `Can't compare`, `Partly the same`, `Same performance`), the pairs to hear first on top. Double-click a pair to open both copies side by side, and `Save listening playlist…` writes the pairs to hear first as an `.m3u8` playlist for your own player. `Hide name matches` never hides a row there.
- `spektra-cli dupes --diff A B` prints the same view as text, `--json` or `--csv`: the same-name pairs, the weak matches, what each folder alone holds and what could not be analyzed, with every group the scan is confident is the same recording left out whatever its format or quality. It exits `1` when anything differs, and `--playlist out.m3u8` also writes the pairs to hear first.
- A new window, `Imposter Buster…` in the Analyze menu (or `spektra --imposters <reference> <folder>...`, which also starts the scan), checks the copies in some folders against a reference folder you trust, such as a rip you made yourself, which a folder diff cannot (a wrong recording both folders hold passes it unseen). Each file is paired with a reference file by Spotify track ID, ISRC or name and graded by its audio into one of six grades; only `The reference recording` confirms a copy, and an ID never does, since a copy can carry its reference file's own ID and hold something else. Four views (`To hear`, `All clear`, `No reference`, `Not in the checked folders`) split the result, and a star marks each song's best real copy, ranked only among the reference file and the confirmed copies. Double-click a copy to open it beside its reference file; `Export` writes the rows as CSV or JSON and the best copies as a plain list, and `Save listening playlist…` the songs to hear as an `.m3u8` playlist. Grades describe evidence, never a verdict, and nothing is changed, moved or deleted.
- `spektra-cli imposters --reference <reference> <folder>...` prints the same report as text, `--json` or `--csv`, writes the playlist with `--playlist`, and exits `0` when every checked copy is confirmed, `1` when one is not and `2` on a usage or environment error. Analysis, fingerprints and each file's track IDs are kept in the audit cache, so a file seen before is not analyzed or read again, while the grades are worked out afresh on every run; `--fresh` reads everything again. Like the window, it never changes a file.

### Changed
- The Claude Code plugin teaches Claude Code the new `dupes --diff` and `imposters`: the first for what one folder has that another lacks and for same-named copies that may be another recording, the second for which download is the recording you have and which copy is the best real one, each with its listening playlist. It presents their labels and grades as evidence to judge by ear, never as a verdict that a copy is fake, and still uses its by-hand recipe for the folder question on a `spektra-cli` older than 0.27.0, which rejects `--diff`.

### Fixed
- A file with a `Mixed` bandwidth verdict (fine overall, with a lossy wall in part of it) now ranks with the proven transcodes in Duplicate Detective and `dupes`, below an honest lossy file, and is described as having a lossy wall in part of the file. The ranking was written before that verdict existed: a lossless file with it ranked with the files whose bandwidth could not be judged, below even the proven transcodes, and was described as having unjudgeable bandwidth although it had been judged, while a lossy one ranked as an honest lossy copy.
- Duplicate Detective's folder diff finds a folder however its path was typed. It matched each file to its folder by comparing path text, so a folder given relative to the current folder, with `..` in it or with forward slashes (typed into the path box or given on the command line) matched none of its own files: its column read `nothing only here` while it held files only it had, those files were missing from the view, and its name matches could be missed too. Every folder is now read as a full path before the scan starts.

## [0.26.0] - 2026-11-01

### Added
- A Claude Code plugin for the command-line tool. Add this repository as a plugin marketplace and install the plugin from inside Claude Code (`/plugin marketplace add rarepops/Spektra`, then `/plugin install spektra-cli@spektra`), and Claude Code learns to use `spektra-cli` for you: which command answers which question (are these FLACs real, is anything corrupt, what do I have twice, what does one folder have that another lacks), how to read the verdicts and exit codes, how to work through a whole library without flooding the conversation, and never to delete, move or rename a file on Spektra's say-so without asking you first. It installs neither the tool nor ffmpeg, and its version follows Spektra's, so it describes this release's behaviour. Claude Code leaves automatic updates off for third-party marketplaces by default; `docs/cli.md` says how to update it.

### Changed
- The command-line tool's exit codes now say what happened, which scripts that call it may notice. A path that does not exist, or a folder given together with other paths, stops `report`, `check`, `audit` and `loudness` with exit code `2` before anything is analyzed, as the help always promised: a mistyped folder used to come back as one unreadable "file" and exit `1`, or `0` from `report`, so a typo in a script read as a finished scan. `report` and `scan` now exit `1` when a file cannot be read, as `check`, `audit` and `loudness` already did, instead of `0` with the failure visible only inside the output. `scan` takes exactly one folder and exits `2` otherwise, where `scan A B` used to scan `A` and silently ignore `B`.

### Fixed
- A lossy file renamed to look lossless is no longer passed as genuine. Spektra judged a file by its codec alone, so an MP3 renamed `.flac`, `.wav`, `.aiff`, `.aif`, `.ape`, `.wv` or `.alac` passed `audit` as an honest lossy file and read `Clean` in the Folder Manifest, exactly the fake the tool exists to catch. A lossy codec under a lossless file name now counts as a problem whatever its spectrum looks like: `audit` counts it and ends its line with `· holds mp3` (or whatever the file really holds), the Folder Manifest shows the real codec and `Problem`, the folder audit grid turns the Codec cell red, and the HTML report marks the same cell. Files already in the audit cache are judged by the new rule as soon as they are read, without being analyzed again.
- `image` never replaces a file it was not given. Without `-o`, `image song.flac` wrote `song.png` beside the audio and silently replaced any file already called that, cover art included. It now refuses with exit code `2` when that file exists, checking before the render and again at the moment it writes, so a file that appears during a long render is safe too, and the message says how to choose another name. An explicit `-o` still replaces what it names, except the audio file itself and a blank path: `image song.flac -o song.flac` used to overwrite the recording with its own spectrogram, and a blank `-o` crashed after the whole render.
- `dupes --json` and `--csv` no longer leave files out in silence. Files too short to fingerprint (under 20 seconds) and files that could not be read were listed in the text output but simply missing from the JSON and CSV, so an empty result looked like proof that a library had no duplicates. The rows are unchanged, so scripts that count groups still count correctly, and a line on stderr now says how many files were left out and how to list them.
- The status bar ends the same way every time a file opens, on `Done in ... · N columns`. The overview and the automatic integrity check both wrote it when they finished, so it ended on whichever happened to finish last; the automatic check now leaves the status bar alone, since its result already has its own banner. A check you start yourself with Ctrl+I still shows `Checking integrity…` and then its result.
- The command-line help no longer says `--json` and `--csv` work on every command (`image` takes neither), and the `dupes` and `manifest` examples in `docs/cli.md` show the absolute paths both commands really print.
- Building from source survives a brief outage at the ffmpeg download site. `tools/get-ffmpeg.ps1` used to fall back to an unpinned ffmpeg build after a single failed download, without saying why, and CI could then keep that unpinned build in its cache. Every download is now tried up to three times, a fallback names its reason, and CI refuses the fallback outright, so it only ever tests against the pinned build.

## [0.25.1] - 2026-10-13

### Changed
- Nothing you can see. The code behind the analysis engine, the command-line tool, Duplicate Detective and the spectrogram view is reorganised so it is safer to change: the most involved methods are broken into named steps, the command-line tool keeps one file per command, and the rules for what a folder diff shows and how a zoomed view is cut into tiles now sit where tests can reach them. The command-line tool prints byte for byte what 0.25.0 printed across 99 invocations, and Duplicate Detective's folder diff gains tests that drive it through its views and its filter, checked against 0.25.0's behaviour as well.
- Dependencies brought current, none of which changes behaviour: Microsoft.Data.Sqlite 10.0.12, Tmds.DBus.Protocol 0.95.1, and TUnit 1.72.10 for the test suite. Nothing in the dependency tree carries a known advisory.

## [0.25.0] - 2026-09-22

### Added
- A `Difference` entry in the channel list of any file with two or more channels, beside `Mix`. Mix shows what the file sounds like; Difference shows only what its left and right channels do not share, which answers three questions the mix cannot. A stereo file carrying mono content shows nothing at all. A lossy source dressed up as lossless often gives itself away here first, because joint-stereo encoders spend the fewest bits on exactly this part of the signal, so it stops lower than the mix does. And a file with one channel wired backwards, which cancels its vocals and bass out of the mix and looks broken, shows its whole track. The loudness check and the two-file comparison tools decode whichever channel is selected, so they see the difference too when it is picked. It is a view rather than an audit column on purpose: most stereo files carrying mono content are recordings that were simply made in mono, so flagging them across a library would be noise.
- Right-clicking a file offers `Play in default player`, in the audit grid and folder tree, in the Folder Manifest, and on both halves of Duplicate Detective. Spektra draws audio and never plays it, so choosing between two copies meant leaving the window, finding the file again in Explorer and opening it from there, at exactly the moment the spectrogram has said the two differ and only listening will say which one to keep. The file goes to whatever the system already opens it with: the file association on Windows, `open` on macOS, `xdg-open` on Linux. In the Folder Manifest, which lists every file in a folder rather than only the audio, the verb is greyed out for everything that is not audio, so nothing else can be launched from it. If nothing is registered to play the file, or the file has been deleted since the scan that listed it, the window says so on its own status line rather than doing nothing.

### Changed
- A folder diff tells "the other folder has not got this" apart from "the other folder has it under a name that says so". The columns used to hold every file that matched nothing by audio, and audio is a strict judge: on the owner's library 278 of the 319 files in those columns were sitting on the other side all along, under the same name or under one crediting a different set of featured artists, leaving 41 the other folder genuinely lacked. Finding those 41 meant reading past 278 that were never missing. A file with a counterpart is now labelled with the name it goes by over there, sorted below the files without one, counted separately in its column's summary and in the footer, and hidden by default behind a new `Hide name matches` box beside `Only differences`. Grouping is untouched and stays what it has always been, audio and nothing else, because a name is not evidence worth deleting a file over; a diff asks a different question, where a wrong "you already have it" costs a second look and a wrong "you are missing it" costs a hunt through hundreds of files, so it may use evidence the grouper may not. Names are compared as sets of words with the release-format noise dropped, so `Blood Stain Child` finds `BLOOD STAIN CHILD` and `Red Dawn.opus` finds `Red Dawn.flac`. Two names match when their words are the same, or when one name's words sit wholly inside the other's and at least three of them do, which is what separates `Thomas Bergersen; Two Steps from Hell - Heart of Courage` from `Thomas Bergersen - Heart of Courage` (the same track) while keeping `Alexei Scutari - Dacia` and `Alexei Scutari - Spirit` apart (two tracks that merely share an artist).
- Clear all in Duplicate Detective clears the results too, not just the folder list. It used to leave the last scan on screen, footer included, still counting groups found in folders that were no longer listed anywhere; nothing about that display looks stale, so it reads as current. Removing a single folder still keeps the results, because that is usually recomposing a set they still describe, while clearing everything means starting over. Clearing after emptying the list one folder at a time now works as well, which it did not: the button gave up early whenever the list was already empty, results or no results.
- The Windows installer leaves a copy of the license beside the program. It has always shown the license and refused to continue until it was accepted, but left nothing on disk, so an installed copy of Spektra was the only one that came without its terms: the portable zip, every command-line zip and every npm package have always carried LICENSE.md. That file now also ends with a `Required Notice:` line naming the copyright holder, which PolyForm Perimeter obliges anyone passing this software on to carry with it, and which nobody was obliged to carry while none was provided. The license text itself is unchanged, and still matches the published PolyForm Perimeter 1.0.1 word for word.

### Fixed
- The `possibly the same · check these yourself` list in a folder diff can actually be checked. Each entry was a line of text that named a group and gave no way into it, so the files it asked you to check could not be opened, played, compared or even copied from there, and the only way to reach them was to leave the diff for the ordinary view and find the group again. Each entry is now the same foldout the ordinary view uses, closed by default and only as tall as its text, so the list still reads as a list of names, with every file inside carrying the full right-click menu, and the entry itself offering `Copy name` and `Copy all paths`. It deliberately leaves out `Copy loser paths`: these are the matches Spektra is unsure of, and that verb exists to feed a delete. The list is alphabetical now, like the two columns above it, where it used to follow how much space each group would reclaim, which is the duplicate hunt's question and meant nothing in a diff. `Copy name` is on the ordinary view's groups as well.
- Duplicate Detective finds duplicates it used to walk straight past, including files whose fingerprints are identical. Matching votes on how far apart two files start and scores them at that alignment, and it counted the votes for each candidate alignment together with its two neighbours, so that a real alignment falling between two frames is not split in half. That sum then decided the alignment as well as ranking it, and a window centred one frame off a peak still contains that peak, so it could out-total the window centred on it. Music makes that the normal case rather than the exception: a word recurs two frames back far more often than one frame back. Worse, two copies of one track have a perfectly symmetric vote histogram, so both neighbours tie and one wins outright. Every such pair was then scored one frame out of step, which agrees no better than two unrelated tracks do. On the owner's library this lost 146 pairs of byte-identical fingerprints, each scored zero, and re-matching that library recovers 96 groups and 224 files, leaving 316 unmatched files where there were 540. The alignment is now the best single offset inside the winning window, and the largest group is unchanged at six members, so nothing new is being chained together.
- A folder diff's columns can be told apart by their headings. Each column was headed with its folder's last path segment, which is the one part two copies of a library are guaranteed to share: comparing `D:\FLAC\Album` with `D:\MP3\Album` produced two columns both headed `Album`, distinguishable only by hovering for the full path, in the view whose entire job is telling two folders apart. Each heading is now the shortest ending no other scanned folder shares, so those two read `FLAC\Album` and `MP3\Album`, only the headings that actually collide grow, and folders differing solely by drive fall back to their whole paths, because a drive letter is not a path segment and no amount of growing would ever reach it.
- Weak matches no longer crowd a folder diff off the screen. The `possibly the same · check these yourself` panel grew to fit however many it had, and it sits in the row that the columns hand their leftover height to, so a scan with a long weak-match list squeezed the columns, which are the reason the view was opened, down to a sliver. It now scrolls inside a height of its own, set by dragging the panel's top edge and remembered, with the count above the scroll so it stays readable.

## [0.24.4] - 2026-09-04

### Fixed
- Installing from npm works on Linux. It did not in 0.24.1 or 0.24.3, because the package holding the Linux binary is one npm accepts publishes to and then never serves: both versions were taken, both reported success, and the registry returns 404 for the package and its tarball while refusing a republish because versions are immutable. Nothing on this side can repair that, and 0.24.3 proved a new version does not route around it, so the Linux binary now ships as `@rarepops/spektra-cli-linux-x64-glibc`, which is a fresh package and honest anyway, since the build needs glibc and refuses to run on musl. Windows and macOS were never affected and are unchanged. `npm install -g spektra-cli` is still the whole command.
- A release can no longer publish a tool that cannot be installed. `npm publish` exits 0 and prints `+ name@version` for a package the registry then 404s, which is how 0.24.3 announced "5 published" with one package missing and shipped a dispatcher naming a dependency nobody could fetch. Every package is now read back from the registry before the next one is published, and the dispatcher goes last, so a swallowed publish stops the release instead of completing it. Slowness is not failure: a package has taken over four minutes to appear after a successful publish, so the read-back waits about ten and says how long it has been waiting.
- The post-publish smoke test no longer reports a slow package as a broken one. It retried the dispatcher 404ing, but a platform package that is not being served yet produces no error at all: the dependency is optional, npm skips it in silence, and the install succeeds. It now retries the check that matters rather than the install, which is what turned a macOS package that was two minutes late into a failed release.

## [0.24.3] - 2026-09-04

### Added
- The command-line tool can be installed from npm: `npm install -g spektra-cli`, or run once without installing as `npx spektra-cli audit ~/Music`. It is the same self-contained binary the releases page carries, one package per platform, and npm downloads only the one your machine can run: Windows x64 (and ARM64 under emulation), Linux x64 with glibc, and macOS on Intel or Apple silicon. Nothing is fetched at install time and there is no install script. A machine with no build for it, an Alpine container for instance, is told which platforms have one instead of failing on a missing library. ffmpeg is still yours to install, as with every other way of getting the tool. Releases publish themselves, so npm carries a provenance attestation tying each package to the commit and the workflow run that built it, which `npm audit signatures` checks; the only version not covered by one is the first, published by hand to claim the names.

### Fixed
- npm installation works on Windows and macOS, with a provenance attestation on every package. Linux is still missing here, for the same reason it was missing in 0.24.1: the package holding the Linux binary is one npm takes publishes for and never serves. That was assumed at the time to be fallout from a registry incident on 3 September, and publishing 0.24.3 into it disproved that, so it is fixed in 0.24.4 rather than here. Every other way of getting the tool, Linux included, is unaffected.
- Releasing no longer depends on whichever npm shipped that morning. The 0.24.2 release reached npm and stopped: `npm pack --json` answers with an array up to npm 11 and with an object keyed by package name from npm 12, the publisher read the array form, and the release job installed whatever npm was newest. Both halves are fixed: the publisher reads either shape and refuses anything it does not recognise instead of guessing, and the job pins the npm it publishes with, so upgrading that is now a deliberate change.
- A failed release keeps the packages it had already built. The npm tarballs were uploaded as workflow artifacts only on manual runs, which is the run that least needs them; they are now kept from a tagged run too, and specifically when the publish failed. Without them there is no way to finish a partly published release by hand, because a re-run rebuilds the binaries, that output is not byte-reproducible, and the publisher then refuses to republish the packages that did land.

## [0.24.2] - 2026-09-04

Downloads on this release are complete and unaffected. Its npm publish failed
before anything reached the registry, so there are no npm packages for 0.24.2
at all; `npm install -g spektra-cli` gives you 0.24.3 or later.

## [0.24.1] - 2026-09-03

### Fixed
- The SHA256SUMS.txt published with each release no longer lists Spektra-version-Setup.wixpdb, a WiX build by-product that no release ever uploaded. Every checksum list from 0.21.0 to 0.24.0 carried that line, so `sha256sum -c SHA256SUMS.txt`, the check the README suggests, reported one missing file even when every download was fine.

## [0.24.0] - 2026-09-03

### Added
- Each release also carries the Windows installer inside a zip, Spektra-version-Setup.zip, for a browser or mail filter that refuses a bare .msi download. The bare installer stays, and the extracted file matches its own line in SHA256SUMS.txt.
- Check for Updates can now fetch the update for you. Beside View release there is a Download button that saves the right file for your machine into your Downloads folder, with progress and Cancel: the installer when Spektra runs from Program Files, the portable zip otherwise, and the command-line tool's zip on Linux and macOS. The file is checked against the release's SHA256SUMS.txt before anything else happens; a mismatch deletes it and says so. A verified installer gets an Install button that closes Spektra and starts the setup, a zip gets Show in folder, and a file already in Downloads that matches the checksum is used as is. The in-window update banner has the same Download button and starts fetching straight away.

## [0.23.0] - 2026-09-02

### Added
- Coming back to a file is instant. Finished analyses now stay in memory across tabs, so stepping back with Ctrl+Left to a track you looked at a moment ago, comparing two files you just viewed with Ctrl+D, or opening a file a second time shows its spectrogram at once instead of running ffprobe and the decode all over again, and the integrity result comes back with it rather than costing a second decode of its own. Until now everything a tab had computed lived in that tab alone, and stepping to the next file replaced the tab, so reviewing an album back and forth paid for every track every time. How much to keep is a Preferences slider (Keep in memory, in the Analysis section): 512 MB by default, which is about ten stereo tracks at the default FFT size, and Off means what it always did. The budget counts spectrogram data only and lets go of the least recently viewed file first, whole, so a half-remembered file never happens; it applies live, and it never touches what an open tab is showing, only whether the next load is instant. A file that has changed on disk since it was analyzed is never served from memory, F5 always reads the file again, and switching the FFT size away and back finds the earlier analysis still there.

## [0.22.1] - 2026-09-02

### Fixed
- Enter in a folder tab's grid opens the selected file, as the guide has always said and as double-click does. The grid took Enter for itself first, as "commit and step to the next row", and marked it handled, so the handler meant to open the row never saw the key: Enter moved down one track instead of opening one.

### Changed
- Dependencies brought current, none of which changes behaviour: Avalonia 12.1.2 (two fix-only patches, among them the tooltip flicker and a memory leak when binding to observables), Microsoft.Data.Sqlite 10.0.11 with the bundled SQLite engine at 3.53.4, and TUnit 1.65.68 for the test suite. Nothing in the dependency tree carries a known advisory.

## [0.22.0] - 2026-09-02

### Added
- Keyboard shortcuts can be changed. Drop a `keybindings.json` beside your settings in `%APPDATA%\Spektra` naming the commands you want to move, and every key except `F1` and the positional `Ctrl+1`..`Ctrl+9` tab jumps is yours to place. An empty string unbinds a command; comments and a trailing comma are allowed, because the file is meant to be edited by hand; and binding a command onto a key another command holds gives it to the newcomer, which is what remapping means and what makes swapping two keys work as written. Spektra reads the file and never writes it, so nothing you put there is reformatted or lost, and it never fails over it: an entry it cannot understand is listed in the Controls window and skipped, leaving that command's default alone, so one typo costs a line rather than a keyboard. The Controls window (`F1`) now reads the same table the keys do, so it shows what your keyboard actually does rather than what shipped, names the file to edit, and reports anything wrong with it. The menus show their real gestures for the same reason. Until now the same shortcut was written out in four places nothing kept in sync, which is why the file navigation added below was missing from the README's table until someone went looking for it.
- Move to the next or previous file without leaving the spectrum view: **View → Next File / Previous File**, or Ctrl+Right / Ctrl+Left. Reviewing a folder track by track used to mean opening a tab per file and closing it again, because nothing in the app moved between files at all: Ctrl+Tab moved between tabs and Ctrl+Up / Ctrl+Down between the channels of one file, and that was the whole vocabulary. The next file now replaces the current one in the same tab, so a forty-track album costs one tab and keeps its position in the tab strip, leaving Ctrl+1..9 meaning what it meant. For a file opened from a folder tab the sequence is exactly what that tab's grid is listing, walked in the order the tree shows it, so the drilldown scope and the severity filter both apply and filtering to Problems only turns Ctrl+Right into "next problem". The sequence is re-read on every press rather than fixed when the file opened, so re-analyzing, re-filtering, or drilling down between two presses simply takes effect. A file opened any other way walks its own folder in name order. The walk stops at either end instead of wrapping and says which end it reached, and a neighbouring file that already has its own tab is selected rather than opened a second time.

## [0.21.0] - 2026-08-23

### Added
- `spektra --diff "A" "B"` opens two folders straight into a folder diff: both become scan roots, the scan starts, and Only differences is already on. The folder diff was the one documented view with no way in from a command line, because `--compare` deep-links a file comparison and `--dupes` a duplicate scan, but a diff draws a column per scan root and `--dupes` takes exactly one folder. A one-off diff leaves your saved root list alone, the same way the Explorer "Find duplicates" verb does. Naming two spellings of the same folder gives one column rather than a pretend comparison.
- Compare two folders that are already open, from the Analyze menu. With a folder tab in front of you, Compare 'Album' with lists every other folder open in the window; picking one opens the pair as a folder diff with Only differences already ticked. Until now the second side could only be named by finding a folder on disk that was often already on screen, and the diff itself only by opening something called Duplicate Detective, which is not where anyone looks for it. A tab you have drilled into offers the subfolder you are looking at, matching what the rest of the Analyze menu acts on, and a folder is never offered against itself. The submenu ends with a browse item, so the command still works with one folder open or none.
- A crash log. When something unexpected ends Spektra, what happened is now written to `crash.log` under `%LOCALAPPDATA%\Spektra` before the process goes: when it happened, which build, and the full error with its stack. Until now a crash left nothing behind at all, so a bug report could only say "it disappeared"; attaching this file says the rest. The log is capped and keeps one previous generation beside it, so it never grows without bound, and background errors that do not end the app are recorded in the same place, since a bug that fails silently is still a bug.

### Changed
- A folder tab's progress bar shows how much of the folder has been analyzed, not how far along the current run is. It fills the moment the tab opens, from what the cache already knows, and stays there: a folder analyzed last week reads full before you touch anything, and clicking Analyze on it no longer looks like nothing happened. It used to measure progress through the work one run had to do, so analyzing ten stragglers in a hundred-file folder swept it from empty to full while the folder itself barely moved, and it sat at zero whenever nothing was running. Drilling into a subfolder re-reads it for that subfolder, and the severity filter does not affect it, because hiding clean rows does not make those files unanalyzed. The percentage and time remaining beside the bar are unchanged and still describe the run in progress.
- The File column in a folder tab stops growing with the window. It was the only column allowed to stretch, so it absorbed everything the other nine left over: on a wide window that reached roughly 1370 units for a path needing about 300, and the same greed pushed the verdict columns off the right edge of a narrower one. It now takes the slack up to a limit and leaves the rest as blank grid. A width you set by dragging is unaffected and still persists.

### Fixed
- File > Compare… works with nothing open. It used to insist that two files already be open as tabs, and refuse otherwise by writing one line to the status bar at the foot of the window, a long way from the menu that was just clicked. The item stayed enabled while doing so, in a menu where every other conditional command dims, and it kept the ellipsis that everywhere else means "this opens a dialog". It now opens one. Two files chosen there are compared without being opened as tabs first, which is what the `--compare` switch has always done from the command line; only this entry point insisted otherwise. Choosing a single file asks what to compare it with rather than refusing, since clicking one file and pressing Open is a fair reading of "choose two files", and choosing more than two says so instead of quietly comparing a pair you never named. With two or more files already open the existing chooser still appears, because picking from a list beats finding them on disk again.
- The folder diff fills the width of the window. Its columns were sized to their own contents and pinned to the left edge, leaving the rest of a wide window empty. The window gives its remaining space to the last of its stacked children, and which child that is depends on the order the two result views are written, not on which one is on screen: the ordinary group list happened to be written last, so it always filled and the diff never could.
- Duplicate Detective and Folder Manifest reopen at the size you left them, never maximized and never larger than most of the screen. Closing one maximized could record the full-screen size as the size to come back to, because maximizing can outrun the window's own bookkeeping, and the record then kept itself alive: reopening applied the size and the maximized state together, nothing could correct the remembered size while the window stayed maximized, and un-maximizing produced a full-screen "normal" window with no real size to return to. A tool window is transient besides, so coming back full-screen every session is rarely what anyone meant. The main window still reopens maximized when you leave it that way; it now just cannot mistake the maximized size for the one to un-maximize to.
- CSV exports neutralize spreadsheet formulas. A report's file names and tags are chosen by whoever made the files, and a cell starting with `=`, `+`, `-` or `@` is a formula to Excel and LibreOffice the moment the export is double-clicked, able to reach the network or, behind one generic warning, run a command; quoting does not defuse it, because the cell is evaluated after unquoting. Such cells now carry a leading apostrophe, the spreadsheet convention for "this is text, not a formula", so a hostile artist tag renders as its own characters. Only text columns are guarded, so numbers keep their minus signs, and the same name is guarded identically in every export, so joining an audit to an inventory on the path column still matches. A tag holding a bare carriage return also no longer bends the row shape. JSON exports are unchanged, having never had the problem.
- One unreadable probe can no longer take a whole run down. ffprobe is trusted to exit 0 and still emit something unusable: killed mid-write, or a different program answering to the name on PATH. Output that was not JSON at all already read as a per-file decode error, but output that was valid JSON in the wrong shape (a list where the report goes, a stream entry that is a bare number, a channel count written as text) threw an exception the analysis pipelines do not catch, which ended an inventory or audit mid-walk with a stack trace instead of finishing with one error row. Every wrong shape now reads as that file's own decode error, the same as a corrupt file, and the run carries on to the files that are fine.
- The update check is harder to turn against you and harder to crash. Its View release button launches whatever URL the GitHub API handed back; it now refuses anything that is not an https page on github.com, the only place a Spektra release can live, so a tampered or garbled payload yields a hidden button rather than the operating system opening an arbitrary target. A payload whose fields carry the wrong types (a number where the tag or the notes belong) now reads as a failed check instead of throwing from under the JSON reader and taking the app with it.
- Scans no longer wander through folder links. A junction or directory symlink inside a scanned folder was followed by every walk: analysis, Duplicate Detective, Folder Manifest, inventory. Following one widens the scan to files you never chose (a link to a whole drive pulls the drive in), lists the same file under two names so a track can look like its own duplicate, and a link pointing back at an ancestor recurses until Windows runs out of path length. Links are now listed but never entered: the manifest shows one with a link chip instead of pretending its contents live here, and the other walks skip past it. Choosing a link itself as the folder to scan still works, because that is you choosing its target. Files that are reparse points, such as OneDrive placeholders, are unaffected and keep appearing everywhere they did.
- A stray keypress can no longer fail a file. The streaming decode left ffmpeg listening to the terminal for its own interactive commands, unlike every other pass, so typing into the console mid-audit (a `q` above all) could abort the decode in flight, and the file was then reported as failing to decode. All passes now tell ffmpeg to ignore the keyboard.
- One misbehaving program can no longer break "opening a file brings up the window you already have". Later launches hand their command line to the running instance over a pipe, and the listener waited forever for whoever connected to say something: any process that connected and went silent parked it for good, after which every launch quietly opened another window instead. A connected client now gets five seconds, generous next to the instant a real handoff takes, and then only that connection is dropped. Verified by holding the pipe open silently and launching anyway: the launch handed off the moment the timeout freed the listener, and the next one was instant.

## [0.20.0] - 2026-08-21

### Added
- `spektra inventory <folder>`, a machine-readable picture of a whole library: one row per file with its tags, its stream facts, and whether it carries embedded cover art. It exists so another program can do the librarian work Spektra deliberately does not, such as renaming from tags or finding albums with no artwork, without running its own probe across thousands of files. Nothing is decoded, so it runs in seconds whatever the size of the library. Files that are not audio get rows too, which is how a folder's `cover.jpg` turns up beside the tracks and one export answers both "does this track have a thumbnail" and "does this album have artwork on disk". Tags are normalized rather than passed through, because taggers disagree: `5/12` becomes a track and a total, the separate Vorbis `TOTALTRACKS` fills the total when the slash form is absent, any date shape becomes a plain year, and a tag that is present but blank reads as absent. Bandwidth and integrity verdicts are deliberately absent, since those need a full decode; `spektra audit` still has them and exports the same folder-relative path, so the two files join on one column.
- Only differences, a folder diff inside the Duplicate Detective window. Point it at two folders holding nearly the same music and tick the box beside the filter: every track the scan is confident both folders have disappears, and the results become a split view with one column per folder, listing the tracks only that side holds. A folder with nothing unique still gets a column saying so, because "this folder has no extras" and "this folder is not in the comparison" must not look alike. Matches too weak to take on trust sit underneath rather than being hidden, since that is the one call a diff cannot make for you. It ignores format and quality entirely, because a FLAC and the MP3 made from it are the same track; choosing which copy to keep is what the ordinary group view is for, one untick away. The footer counts what was hidden as well as what is shown, so an empty diff reads as "these folders hold the same music" instead of as a scan that found nothing.

### Changed
- **The command-line tool is now `spektra-cli`, and the installer ships it.** It was published only as a separate archive, while the MSI's "Add to PATH" option put the *app* on your PATH under the name `spektra`. So every command-line example in the README and the CLI guide, run on a normal install, opened a window and printed nothing. Renaming rather than shipping a second `spektra` is deliberate: the two programs share an argument vocabulary, since the app takes the dupes and manifest switches as launch arguments, so the same command line meant different things depending on which binary PATH happened to resolve to. Now `spektra` opens the app, `spektra-cli` runs the tool, the installer puts both in place, and the Options page says which is which. If you already had the CLI archive on your PATH, the binary inside it is renamed too, so scripts calling `spektra scan …` need `spektra-cli scan …`.

### Fixed
- The command-line tool's analysis cache works in released builds. Every published archive was missing the native SQLite library: the publish left it beside the executable and the packaging step copied only the executable itself. The tool then fell back to "cache unavailable" and re-analyzed everything from scratch on every run, whole libraries included, saying so in a single line on stderr that was easy to miss in a redirect. The library is now built into the executable, so an archive really is the one self-contained file it always claimed to be.
- Duplicate Detective no longer groups different songs that happen to share a key. Twelve of every fingerprint word's 32 bits compare pitches inside a single moment, so they describe a track's key and chord colour rather than its tune, and two unrelated songs in the same key agreed on most of them from start to finish: one reported group held five files that were really two different songs, every member scored 0.41. Each pair is now scored against how much it would agree by chance, measured by scoring the same pair a second time with one side played backwards and keeping only the excess. Backwards rather than time-shifted, because a sweep or a loop still resembles itself at any offset. On the same measurements a true copy held at 0.93 while same-key strangers fell from 0.29 to 0.10, widening the distance between a real copy and a coincidence from about three times to nine. Fingerprints themselves are unchanged, so nothing re-analyzes; rescanning an existing library simply reports the corrected numbers.
- The Duplicate Detective filter row no longer vanishes when a scan finds no duplicates. It appeared only once there was a group to narrow, which hid the Only differences box in exactly the case a folder diff is for: two folders that share nothing still differ, and loudly.

## [0.19.0] - 2026-08-03

### Added
- The Analyze menu knows which folder you are looking at. In a folder tab its three folder commands name the folder and act on it: Analyze 'Album', Find Duplicates in 'Album', Manifest of 'Album'. Drill down into a subfolder and the names follow, so the commands act on the drilldown scope rather than always on the whole tab. Duplicate Detective and Folder Manifest open already pointed at that folder instead of opening empty and asking you to pick it again. The two track-only items, Check Integrity and Measure Loudness, now dim in a folder tab: they were always inert there, but nothing said so, and clicking them looked like the app ignoring you.
- Rescan in the Folder Manifest window, as a button or F5. It lists the current folder again and picks up files added or removed on disk, which previously meant clearing the path box and choosing the folder a second time.
- Refresh in a folder tab, as a button beside All/None or Ctrl+F5. It re-reads the folder from disk and keeps the checkboxes you ticked: files that still exist stay checked, files added since appear unchecked, and deleted ones disappear. Cached verdicts repaint without re-analyzing anything. Closing the tab and dropping the folder again was the only way to do this before.

### Changed
- Analysis is about 1.6 times faster per file. A five-minute track goes from roughly 396 ms to 250 ms of analysis, because the spectrogram now transforms real input at half size instead of running a full complex transform and discarding the mirrored half, and reads levels from power directly rather than taking a square root per frequency bin only to hand it to a logarithm. Levels are arithmetically the same but not bit-identical: on broadband material they agree to about 0.0003 dB, while individual near-silent bins of a pure tone can differ by a few tenths of a dB, because both paths reach those bins by cancelling large numbers against each other and they now do it in a different order. Every test fixture's verdict and cutoff is unchanged, but cached rows re-analyze once as insurance the first time you open a folder.
- Folder tabs and folder listings open far faster, especially over a network share. Both walks were asking Windows about every file twice, once to list the folder and once more for the size and timestamp the listing had already returned. Over a 3200-file tree that alone was the difference between 62 ms and 8 ms locally, and every one of those discarded questions was a round trip on a share, which is what made a large listing look like it had hung.
- Analyzing a folder writes its results roughly 28 times faster, and re-opening a folder whose files have moved no longer stalls. The analysis cache was flushing to disk once per file, and clearing out entries for files that had gone was flushing once per entry: 2500 of them took 3.7 seconds, paid every time the folder was opened or refreshed, and now takes about 12 ms.
- The Folder Manifest names the folder it is listing from the moment the walk starts, rather than leaving the previous folder in the path box until it finishes.
- Moving the pointer over a spectrogram no longer redraws the whole plot when the crosshair is switched off, and the average-spectrum overlay is no longer rebuilt from scratch on every frame while it is on.
- Duplicate Detective reports match progress in batches rather than once per compared pair, so the progress bar no longer costs more than the matching it is reporting on.

## [0.18.1] - 2026-07-28

### Changed
- The installer asks with checkboxes. Adding `spektra` to your PATH and adding Spektra to the Explorer right-click menu were already optional, but they lived in Windows Installer's feature tree, where switching one on means noticing that a small drive icon is a dropdown and choosing "Will be installed on local hard drive" from it. They are now two plain checkboxes on an Options page, so the Explorer integration added in 0.17.0 is actually findable. Explorer integration is still off unless you tick it, PATH is still on by default, and a silent install is unchanged. Choosing Modify in Installed apps opens the same page, which is now the way to add or drop either one later; it opens with your current choices ticked, so an update keeps what you asked for.

## [0.18.0] - 2026-07-28

### Fixed
- "Analyze with Spektra" opens the file you clicked. The verb handed the selection over as `%*`, which in a shell verb command expands to the arguments that follow the file rather than to the file itself, so it arrived empty: the app started with no command line at all and restored the previous session, which looks like an ordinary window that ignored the click. Every audio extension's verb was affected in 0.17.0. Installing this version rewrites the registry rows.

### Changed
- Spektra runs as a single instance. Launching it while it is already open hands the new command line to the running window instead of starting a second one: files arrive as extra tabs, a folder as another browse, `--dupes` and `--manifest` open their windows, and a bare launch brings the window to the front. This is also what puts a multiple selection into one window, because Windows invokes a right-click verb once per selected file and a command-line verb receives one file per invocation, so three files mean three launches.

## [0.17.0] - 2026-07-27

### Added
- Optional Explorer integration, off by default and switched on from the installer's Custom Setup page: an "Analyze with Spektra" verb on audio files (a multi-file selection opens as tabs in one window), a Spektra submenu on folders and folder backgrounds with Open in Spektra · Find duplicates · List folder contents, and Spektra in the Open With list. It never changes which program opens your audio files.
- `--dupes <folder>` and `--manifest <folder>` launch switches, opening Duplicate Detective or Folder Manifest straight onto a folder.
- An "Uninstall Spektra" Start Menu entry.

### Changed
- Uninstalling now removes the downloaded copy of ffmpeg, and offers to remove settings, custom palettes, and the analysis cache. Both were previously left behind.

## [0.16.0] - 2026-07-26

### Added
- Mixed, a bandwidth verdict for a file whose provenance changes partway through. A compilation, DJ mix, or continuous set can carry a transcoded track among genuine ones, and judging the file as a whole missed it: the genuine tracks supplied the high frequencies the transcoded one lacked, so the file read as clean. Spektra now scans in 30-second windows and reports Mixed, naming the suspect stretch's start and end, when a wall that does not belong there covers two consecutive windows. A file that already reads lossy or upsampled is returned as it was, so only an otherwise-clean or ambiguous read can be escalated, and each window is judged by the rule the row flag already used: inside a lossless container any lossy wall counts, while an mp3 or aac is measured against its own declared bitrate. Mixed appears everywhere a verdict does (the bandwidth banner, the audit grid, tree markers, HTML reports, `[MIXED]` in `scan`) and counts as a finding in the `audit`, `report`, and `scan` exit codes. Cached audits re-analyze once, so an existing library gets re-judged.

### Changed
- The command line rejects an unknown option instead of ignoring it, and an option that expects a value no longer takes the following flag as that value: `spektra image --palette --gamma 1.2 file.wav` now answers `--palette needs a value`, while a negative number such as `--floor -100` is still read as a value. A verb exits 2 when its arguments or environment are wrong, keeping exit 1 for what the analysis found.
- Cancelling a folder audit or a duplicate scan takes effect while a file's metadata is being read, instead of waiting for that read to finish.

### Fixed
- A folder audit, duplicate scan, or any other command that walks a folder (`report`, `scan`, `check`, `loudness`) no longer stops when it reaches a folder Windows will not let it read. The unreadable folder is skipped and the walk goes on, so one protected subfolder cannot cut a scan short.
- HTML reports no longer follow the machine's locale: cutoff and sameness numbers keep a dot decimal, so the sortable Cutoff column sorts by the true value rather than a truncated one, and the generated-on timestamp cannot shift its year on a machine with a non-Gregorian calendar. Byte sizes read the same everywhere in the app for the same reason.
- A malformed fingerprint in the cache can no longer pass its length check and ask for an enormous allocation.

## [0.15.1] - 2026-07-21

### Changed
- The Controls window (F1) is wider and lays its groups out in two columns, main-window basics (Files & tabs, View & zoom, Save & export) on the left and the deeper features (Analysis, Compare, Tools & right-click) on the right, so everything fits on screen without scrolling.

## [0.15.0] - 2026-07-21

### Added
- Right-click menus across every listing: audit grid rows (the whole row), browse-tree files and folders, Duplicate Detective copies and groups, and Folder Manifest files and folders. The verbs are Spektra's own where the surface allows it (Open spectrogram, Re-analyze one file fresh without touching the checkbox worklist, Analyze this folder honoring the cache, Compare with winner, Audit this folder, Show in manifest), with Copy path and Reveal in Explorer below a separator everywhere.
- Compare with winner: a Duplicate Detective copy opens side by side with its group's best copy in the main window (the winner as A), connecting the dupes list to the comparison view. Right-clicking a group's box copies the loser paths (every copy except the winner, one per line) or all paths, for feeding another tool while Spektra itself stays read-only.
- A results filter in the Duplicate Detective once a scan has groups: every word must match a group's label or one copy's path, applied live, with the footer counting the groups shown.
- A launch policy in Preferences: Start new (the default) opens the app and its tool windows empty; Keep last reopens the previous session's tabs, Duplicate Detective folders, and manifest folder. Restored file tabs decode lazily on first selection, a launch with a file argument stays targeted either way, and layouts, column widths, placements, and recent files persist regardless of the choice.
- The Folder Manifest's path box became an address bar: it shows the folder being listed, Enter loads a typed one, Esc reverts an edit, and emptying it clears the listing. The Kind and Size columns resize by dragging their header edges (saved across runs), folder headlines carry the recursive size on disk next to the rollup, and huge listings can be cancelled: Browse becomes Cancel while the walk runs.
- Cross-tool hops: a manifest folder's menu offers Audit this folder (opens it as an audit tab in the main window), and an audit-tree folder's menu offers Show in manifest for the trip back.
- Multi-row selection in the audit grid: Copy path and Re-analyze act on the whole selection when the clicked row is part of it; Open spectrogram stays single-row.
- `spektra manifest <folder>` in the CLI: the Folder Manifest as a command, with cache-decorated chips, a rollup plus byte-total summary line, and `--csv`/`--json`/`--html` output; it never decodes, and it is the one command that works without ffmpeg installed.
- Clear all in the Duplicate Detective empties the scan-folder list in one click; like Remove, it leaves the last results on screen until the next scan replaces them.
- Duplicate member rows highlight under the pointer, and the highlight stays pinned while that row's context menu is open, so the file the verbs act on is always visible.
- The Controls window (F1) documents the right-click verbs, the audit grid's multi-select semantics, and the tool windows' path-box keys.

### Changed
- While a scan or listing runs, the inputs that would change it freeze with a footer note instead of silently desyncing: the Duplicate Detective's folder list (buttons, path box, and drops) during a scan, and the manifest's Browse during a load; refused drags show the no-entry cursor. Export in both tool windows dims until there is actually a result to write.
- The Folder Manifest disables Open spectrogram on non-audio files, judged by the same extension set the audit pipeline walks, so a jpg or nfo can no longer open a tab that could only error.
- Both tool windows' button columns are compact (26 px, matching their input boxes), and the manifest's header mirrors the Duplicate Detective's input/actions split with a vertical rule.

### Fixed
- Opening a file that is already open focuses its existing tab instead of adding a duplicate.
- Closing the Duplicate Detective mid-scan cancels the scan. It used to keep running with no cancel path left, holding most cores busy, and reopening the window could start a second scan beside it; completed analysis stays cached, so cancelling loses nothing.

## [0.14.0] - 2026-07-19

### Added
- Duplicate Detective, a new window that finds duplicate recordings across one or more folders by listening to the audio rather than trusting filenames or tags. A clean-room chroma fingerprint matches re-encodes, format conversions, and copies that differ only by padding or a small pitch shift; matches are grouped, and each group is ranked by quality (lossless over lossy, higher bitrate over lower) with a confidence and a plain-language reason, so the copy worth keeping is marked. Groups export to HTML, CSV, or JSON, and the command line gains a `dupes` verb.
- Folder Manifest, a new window that lays out a folder as a tree with a type chip per file (its real codec once analyzed, the extension until then), Name, Kind, and Size columns, and a per-folder rollup. An extension filter narrows the tree, and the export writes exactly the rows the filter is showing, to HTML, CSV, or JSON.
- Every opened file runs its integrity check automatically on load, so a corrupt or truncated file is flagged the moment it opens instead of waiting for Ctrl+I. A Preferences toggle turns this off.
- The spectrogram gained axis titles (Time along the bottom in minutes and seconds, Frequency up the left in kilohertz) and a labelled decibels-below-full-scale legend that sits shorter than the view. Tick density on the time, frequency, and legend scales adapts to the plot's pixel size, staying readable from a small window to full screen.
- Self-contained dark HTML reports for the folder audit, Duplicate Detective, and Folder Manifest, styled to match the app; the command line's `audit` and `dupes` verbs accept `--html`. Artist, title, and album tags are now read from the container where present.

### Changed
- Export is a dropdown that lists HTML, CSV, and JSON directly and opens on hover, on the toolbar buttons and in the File menu alike. The File menu splits Export (the current file) from Audit Folder and greys out the current-file entries when no file tab is open.
- The folder audit's Export writes exactly the rows on screen: it honors the active severity filter and any drilldown scope, and greys out when nothing is shown, so what you export is what you see.
- Double-clicking a file in the folder tree opens it as a spectrogram tab, the same as double-clicking a results row, and works on files that have not been analyzed yet (previously a tree double-click only jumped to the file's row in the grid). Hovering a tree file shows its full path.
- Footers, dividers, palette shades, and spacing are aligned across the Duplicate Detective, Folder Manifest, and main windows: full-width separators, a lighter-grey footer band of matching height, and a separator between a window's top controls and its content.

### Fixed
- The folder audit's Export no longer produces an empty report or an invalid file name when the audited folder is a drive root, whose `:` and `\` are now sanitized for the platform.

## [0.13.6] - 2026-07-15

### Added
- A sharp bandwidth cutoff at or above 20 kHz now reads Suspicious (amber banner, yellow dot) instead of clean, even in a lossless file: MP3-320-class encodes and honestly band-limited masters look identical up there, so it is worth a look rather than a pass or an accusation. A wall in the last few percent below Nyquist still counts as the file's own anti-alias filter and stays green, an honest lossy file's own high wall stays neutral in the folder grid, and a 44.1 kHz recording resampled to 48 kHz is no longer accused as a red transcode.

### Changed
- The Drilldown button above the folder tree is greyed out until a folder is selected.
- The audit cache invalidates itself once (analysis version bump): cached bandwidth verdicts change under the new high-cutoff rule, so the next audit re-analyzes instead of replaying stale ones.

### Fixed
- A file tab could hang on "Analyzing…" forever: when a channel overview failed with something other than a decode error, the failure resurfaced inside the next re-analysis (channel switch, FFT change) and silently killed it.

## [0.13.5] - 2026-07-13

### Added
- Double-clicking a file in the folder tree jumps to its row in the grid, when the row exists and the current filter and scope show it (the reverse of double-clicking a row to open the file as a tab).
- The folder grid's columns can be resized by dragging their header edges, and the layout (column widths plus the tree pane width) is saved when the app closes and restored on the next start.

### Changed
- The integrity summary separates its lead with a middot instead of a second colon ("Integrity: Worth a listen · 2 decode errors.") and counts pluralize properly instead of "error(s)".
- The cutoff marker's tick on the frequency ruler is now thicker and longer than the ruler's own ticks, so the marker reads as an anchor instead of one more tick.
- The wordiest tooltips across the folder view, the FFT selector, the compare strip, and Preferences are trimmed to their point.

### Fixed
- The Bandwidth and Integrity columns no longer clip a long verdict when the first screenful of rows happens to hold only short ones; both columns now have a minimum width that fits their widest value.
- CLI output is written as UTF-8 regardless of the console codepage, so middots and the compare view's delta glyph survive redirects and pipes.

## [0.13.4] - 2026-07-13

### Added
- The folder grid's File column now leads with the same marker dot the tree shows for that file: the row's whole verdict, the worst of bandwidth and integrity, violet for upsampled. The Integrity column's dot keeps coloring integrity alone, so a transcode that decodes cleanly reads as red overall next to green integrity instead of looking like a tree/grid mismatch.

### Fixed
- Audit cache keys no longer depend on how the folder argument was spelled: auditing `C:/Music` (forward slashes, or a relative path) used to write cache entries that a later run on the canonical path silently missed, re-analyzing everything from scratch.

## [0.13.3] - 2026-07-13

### Added
- The single-file tab's header now shows the file's full path on hover, and right-clicking it offers Copy path (with a status-bar confirmation), so the file behind a spectrogram can be found again and pasted elsewhere.
- A folder tab whose analysis is running swaps its folder icon for a spinner in the tab strip, so a run left in the background stays visible from any tab.

### Changed
- Only one folder analysis runs at a time across tabs: starting Analyze elsewhere names the busy tab in the status bar instead of competing with the running analysis for the same CPU cores.

## [0.13.2] - 2026-07-13

### Changed
- Folder audits now report each file's path relative to the audited folder instead of the bare name: in the folder tab's File column (hover for the full path; sorting groups rows by folder), in its Export, in File > Export Folder Report, and in CLI `audit` runs on a folder. Same-named tracks from different albums can finally be told apart, and a row in a report can be located again. CLI audits of explicit file arguments keep the bare name.

### Fixed
- The folder analysis order preference now controls what you actually see. Parallel analysis used to hand each worker its own contiguous chunk of the worklist, so several cursors crawled distant parts of the tree at once and every schedule looked random; files are now dispatched strictly in the scheduled order, and "Folder order (top to bottom)" follows the tree exactly as shown, at the same speed.
- Cached verdicts hydrate into the grid in tree order when a folder opens, and the live progress readout no longer sits flush against the severity filter.

## [0.13.1] - 2026-07-13

### Added
- The order the folder tab analyzes checked files in is now a preference (Ctrl+E, "Folder analysis order"): folder order (top to bottom, the default), smallest files first for quick early results, or largest files first so the time estimate settles sooner. Analysis stays parallel; the choice applies from the next Analyze.
- A live readout beside the folder tab's progress bar shows the percentage done, the file count, and the remaining-time estimate while analysis runs; the status bar keeps just the final summary.

### Fixed
- The integrity check no longer marks healthy files as corrupt when an old or sloppy encoder left harmless quirks in every frame (mp3 padding slop, bogus frame CRCs); whole libraries of older rips were flagged even though they decode and play cleanly. Decode errors are now counted with ffmpeg's default error detection, which still catches real damage (resync failures, invalid data, truncation). Cached audit rows re-analyze once after updating.

## [0.13.0] - 2026-07-13

### Added
- The folder tab is now a browse-first workspace: dropping a folder (or Ctrl+Shift+O, or a folder on the command line) instantly shows a checkbox tree of its files and folders instead of starting a scan, with any verdicts cached from earlier audits painted onto the tree and grid right away. Tick files or whole folders (folder checkboxes cascade, and show a partial state when only part of a subtree is checked) and press Analyze (or F5) to audit exactly the checked set; Shift+F5 or Shift+click Analyze re-analyzes even cached files.
- Tree markers and rollups: every file and folder in the tree carries a severity dot (not analyzed, clean, suspect, problem, or upsampled), and each folder shows a live "5/12 · 2 problems" style summary while analysis runs.
- Drilldown and Up: scope the grid to one folder's subtree (a "Scope:" breadcrumb shows the focus, Show all clears it), then widen back one folder at a time.
- The detected bandwidth cutoff is drawn on the spectrogram as a thin line in the verdict's color, with a matching tick on the frequency ruler, so a lossy wall is visible at a glance; the line tracks zoom, pan, and the log/linear axis.
- Folders now appear in File > Open Recent alongside files, and reopen as folder tabs.
- Folder-audit tabs show a small folder glyph in the tab strip, and the folder view gained tooltips throughout (including the Shift-to-re-analyze hint on Analyze).

### Changed
- Dropping a folder no longer analyzes anything by itself; analysis is explicit via Analyze or F5. The severity filter, export, double-click to open, byte-weighted progress, and remaining-time estimate all work as before over the analyzed set, and cancelling still keeps the rows already finished.
- The integrity verdict moved to the grid's last column and gained a severity dot so problem files read at a glance.

### Fixed
- Pruning stale audit-cache rows now works when the audited folder is a bare drive root (for example Z:\); it silently skipped such folders before.

## [0.12.0] - 2026-07-12

### Added
- A dedicated Controls window, opened from Help > Controls or by pressing F1, listing every keyboard and mouse shortcut grouped by task (files and tabs, view and zoom, analysis, save and export, compare).

### Changed
- The About window is now a diagnostics panel. It shows the .NET runtime and the detected ffmpeg build (with where it was found), adds a Copy info button that copies those details to the clipboard for bug reports, and links to the project and its license. The keyboard and mouse reference it used to list moved to the new Controls window.

## [0.11.3] - 2026-07-12

### Changed
- Analysis runs faster and allocates far less memory. The FFT behind the spectrogram, cutoff detection, and compare-view alignment was rewritten to run without per-transform allocations, so the transform itself allocates nothing, spectrogram generation allocates a fraction of what it used to, and the compare/alignment path no longer churns the large-object heap. The first audit after updating re-analyzes each cached file once.

### Fixed
- A corrupt row in the audit cache is treated as a cache miss and re-analyzed, instead of making the whole lookup fail.
- The built-in ffmpeg download aborts with a clear error if it stalls (no data for 30 seconds) instead of hanging indefinitely.

## [0.11.2] - 2026-07-11

### Fixed
- The built-in ffmpeg download works again: the pinned build URL had gone stale (a 404), so first-run setup and `tools/get-ffmpeg.ps1` both failed. They now install a current ffmpeg build with its SHA-256 verified against the source, and fall back to the latest build automatically if the pinned one is ever removed.
- Reading a file's metadata no longer risks hanging when ffprobe emits many warnings about it: its output and error streams are now drained together instead of one after the other.
- A malformed custom-palette JSON (for example a non-numeric `at` or `db` position) is skipped with a reason instead of crashing the app on startup, when opening Preferences, or in `spektra image`.

### Changed
- The spectrogram surfaces allocate less while drawing (the legend ramps and axis labels are cached), for smoother interaction and lower memory churn.

## [0.11.1] - 2026-07-11

### Changed
- Folder audits are faster: each file is decoded twice instead of three times, with the bandwidth and silent-gap scans sharing one decode.
- When ffmpeg is auto-downloaded and no integrity pin is configured, the downloaded SHA-256 is reported instead of the check being skipped silently.

### Fixed
- Sorting a folder-audit column no longer opens the selected file: opening a row requires a double-click that lands on a row, not two quick clicks on a column header.
- Check for Updates reports connection and parse failures honestly instead of silently reading as up to date.
- Healthy files no longer show a spurious "failed to decode" error from a race that killed ffmpeg at a clean end-of-stream.
- Malformed ffprobe output is read as a per-file decode error instead of derailing a whole folder audit.
- The audit cache is rebuilt only on genuine database corruption, not on any transient SQLite error.
- The integrity and loudness passes cancel promptly instead of running on after you close or switch away from a file.
- The log-frequency axis now applies in the compare view (A / B / Diff), matching the single-file view.
- The average-spectrum overlay refreshes on a channel switch or reload instead of lingering from the previous document.
- Saving or copying the spectrogram, and exporting a report, surface write failures in the status bar instead of crashing.
- Settings saving fails soft on an unwritable location instead of taking the app down.
- The CLI rejects malformed options (missing or non-numeric values) with a clear message and exit code 2.
- Closing a comparison tab releases its bitmaps instead of holding them in memory.
- Two-part version numbers display as 1.2.0 rather than 1.2.-1.

## [0.11.0] - 2026-07-10

### Added
- Folder audit grid: drop a folder on the window (or File > Open Folder..., Ctrl+Shift+O, or `spektra <folder>`) to triage a whole library in a live sortable grid with byte-weighted progress and a remaining-time estimate. A tiered severity filter (All files / Suspect + worse / Problems only) hides rows below the chosen bar, double-click opens a row as a normal tab, and Export saves the grid as CSV/JSON.
- Persistent audit cache: results are cached per file (size + modified time) in `%APPDATA%\Spektra\audit-cache.db`, shared by the app and the CLI, so re-scans only analyze new or changed files. F5 rescans from cache, Shift+F5 or `--fresh` re-analyzes, cancelling keeps completed work.
- Integrity lane: silent gaps (cyan, informational) and a truncated file's missing tail (red) are marked on a thin lane along the time axis that zooms and pans with the spectrogram. Opening a Corrupt/Suspect grid row runs the check automatically so the lane is populated on arrival.
- Custom palettes: drop `{ "name", "anchors" }` JSON files in `%APPDATA%\Spektra\palettes` or a `palettes` folder next to the app. Anchors are hex colors spread evenly, or stops pinned to a position (`at`) or an absolute level (`db`); dB-pinned colors stay glued to their level when the display floor changes.
- New built-in palettes: Plasma, Cividis, Turbo, and MonoGreen/MonoAmber phosphor ramps where saturation tracks intensity.
- Tightness: a level-curve slider in Preferences (and `--gamma` on `spektra image`) controls how fast quiet detail brightens; higher keeps the low end darker so peaks read tighter, lower blooms.
- `spektra image` follows the palette and tightness saved in the app settings; `--palette`/`--gamma` override.
- Ctrl+I and Ctrl+L toggle their results once they exist: press again to hide the banner (and lane), again to bring them back without re-analyzing.
- The audit report row gains a `channels` column.

### Changed
- A lossy verdict is a problem only when it should not be there: lossy content in a lossless container, or an mp3/aac far below its bitrate's expected cutoff. An honest MP3 is just an MP3; it stays neutral in the grid and `spektra audit` exits 0.
- Integrity verdicts got harder to fool: mp3 `bits_left` spec-deviation noise no longer counts as decode errors, one or two stray errors mean Suspect ("worth a listen") instead of Corrupt, files whose header duration is only a bitrate estimate are never judged truncated, and interior silent gaps are reported without raising the verdict.
- Turbo is the default palette, and every built-in now opens at true black so zero signal renders as nothing.
- Avalonia updated to 12.1.0.

### Fixed
- A transitive dependency advisory (SQLitePCLRaw e_sqlite3) is resolved by pinning the patched bundle.

## [0.10.0] - 2026-07-10

### Added
- `spektra diff <fileA> <fileB>`: compares two files from the command line the
  way the app's compare view does. It aligns them automatically (or takes a
  pinned `--offset <ms>`), runs a spectral diff and a time-domain null test
  over the overlapping span, and prints a SAME or DIFFERS verdict; the exit
  code (0 same, 1 differs) makes "is this transcode transparent?" scriptable.
  `--threshold-db <N>` tunes how deep the null must be to count as SAME, and
  `--json` / `--csv` emit the numbers as a machine-readable row.
- `spektra image <file>`: renders a file's whole spectrogram to a PNG with no
  window: one pixel per analysis cell, low frequencies at the bottom, the same
  colormaps as the app. Options: `-o`, `--palette`, `--floor`, `--fft`,
  `--channel`, `--columns`. Long files are merged to fit the width budget, so
  any length comes out whole-file.
- `spektra --version` prints the version.

### Changed
- Subtle separator lines set the menu bar and the status bar off from the
  content, and the FFT size dropdown is more compact.

## [0.9.0] - 2026-07-07

### Added
- Upsampling detection: a hi-res file whose real bandwidth stops at a lower
  standard rate's limit (a 96 kHz container holding only 22.05 kHz of content)
  is flagged Upsampled, naming the likely true source rate. Shows a violet
  banner in the app and an `[UPSAMPLE]` tag, counter, and non-zero exit code in
  the CLI.
- Export the bandwidth and integrity audit for the current file or a whole
  folder as CSV or JSON (File menu). The folder export runs in parallel with a
  progress dialog and Cancel.
- A cursor line in the compare view runs through both panes with a time tick on
  the shared ruler, so a feature in A can be matched to the same instant in B.
- More keyboard shortcuts: Ctrl+0 resets the view, Ctrl+1 to Ctrl+9 jump to a
  tab, Ctrl+Up / Ctrl+Down switch channel, Ctrl+D compares, Ctrl+Shift+S
  exports a report, F5 reloads the file, and A auto-aligns in the compare view.
- View, Crosshair (Ctrl+H) toggles the cursor crosshair and its readout in both
  the single and compare views, and the choice is remembered across runs.
- Command-line and desktop guides under `docs/`, linked from the README.

### Changed
- Switching channels (Mix / Ch 1 / Ch 2) is now instant: each channel's
  overview is computed once and cached, and for stereo files the remaining
  channels are precomputed in the background right after load. The integrity
  result now stays with the file across channel switches, and loudness is
  remembered per channel.
- Error and guard messages in the status bar are now shown in red.
- Relicensed under PolyForm Perimeter 1.0.1 (previously PolyForm Strict 1.0.0),
  which permits commercial use, modification, and redistribution except for
  building a competing product.

## [0.8.2] - 2026-07-05

### Added
- The Windows installer can optionally add Spektra to your PATH (a toggle on the
  Custom Setup page), so you can launch it by typing `spektra` in a terminal.
- Releases now publish a `SHA256SUMS.txt` so downloads can be verified.

## [0.8.1] - 2026-07-05

### Changed
- Upgraded the desktop UI framework to Avalonia 12. The drag-drop, clipboard
  image copy, and high-DPI render-scaling code moved to Avalonia 12's new
  DataTransfer API.

## [0.8.0] - 2026-07-05

### Added
- CLI folder operations (`report`, `scan`, `check`, `audit`, `loudness`) now
  analyze files in parallel through a bounded worker pool, using about 80% of
  the CPU cores by default. Cap the worker count with `--jobs N` (or `-j N`).
  Output stays in input order.

### Fixed
- The bottom-left status text no longer leaves a few stale glyph pixels behind
  after a "Check for Updates" run clears it.

## [0.7.2] - 2026-07-04

### Changed
- Check for Updates (Help menu) now shows a popup with the outcome (up to date,
  update available with a link to the release, or a connection error) instead of
  a quiet status-bar line. The green banner is now reserved for the optional
  once-a-day check on startup.
- Documented the keyboard shortcuts: expanded the in-app About dialog reference
  and added a shortcuts table to the README.

## [0.7.1] - 2026-07-04

### Fixed
- Windows installer: setup now shows a wizard (welcome, license, install
  progress, and a finish page with an option to launch Spektra) instead of
  installing silently with no visible feedback, and it installs to the 64-bit
  Program Files folder instead of the x86 one.

## [0.7.0] - 2026-07-04

### Added
- Loudness & dynamics: integrated LUFS, loudness range, and true peak (EBU R128
  via ffmpeg) plus crest factor and a clipping hint. In the app (Analyze,
  Ctrl+L) and the CLI (`spektra loudness <file|folder>`).
- Check for updates (Help menu): compares the installed version against the
  latest GitHub release and links to it when a newer one exists. Optional
  once-a-day check on startup (off by default, toggle in Preferences).
- CLI `audit` command (bandwidth + integrity in one pass) and `--json` / `--csv`
  output for `report`, `scan`, `check`, and `audit`, so results can be saved as
  a report. `check` now also accepts a folder and recurses it.

## [0.6.0] - 2026-07-04

### Added
- Integrity check: detects corrupt frames (via ffmpeg error detection), missing
  data that decodes to interior digital silence (as in a partial download), and
  truncated files. Available in the app (Analyze, Ctrl+I) and the CLI
  (`spektra check <file>`).

## [0.5.0] - 2026-07-03

### Added
- Automated bandwidth verdict: detects a lossy low-pass cutoff and labels a file
  Lossless, Suspicious, Lossy, or band-limited, with a likely codec/bitrate guess.
- Preferences window (Ctrl+E): FFT size, window function
  (Hann/Hamming/Blackman/Blackman-Harris), color palette
  (Magma/Viridis/Inferno/Grayscale), dynamic-range floor, and a linear or
  logarithmic frequency axis. Settings persist between runs.
- Cursor readout showing time, frequency, and dB at the pointer.
- Toggleable average-spectrum overlay (peak-hold + time-average), Ctrl+R.
- Save the spectrogram to PNG (Ctrl+S) or copy it to the clipboard (Ctrl+Shift+C).
- Compare: a numeric diff score, a time-domain null test (A minus B residual),
  and drift detection that warns when a single offset cannot fully align two files.
- Standalone cross-platform command-line tool (`spektra report` / `spektra scan`)
  for headless bandwidth checks and library transcode scans.
- Windows MSI installer and a GitHub Actions release pipeline that builds the
  GUI and CLI on a version tag.

### Changed
- The headless CLI modes moved out of the GUI into a dedicated `Spektra.Cli`
  console app, so output pipes and redirects cleanly on every platform.

## [0.4.0] - 2026-07-03

### Added
- Help menu with an About dialog showing the app version.
- Application logo and window/executable icon.

### Fixed
- Compare panes and the difference view now share one frequency axis, so a given
  frequency sits at the same height in both panes (no vertical jump on A/B flip).

## [0.3.0] - 2026-07-03

### Added
- Compare tab: two files stacked on a shared time axis with synchronized zoom/pan.
- Manual (coarse/fine sliders, typeable offset) and automatic (FFT
  cross-correlation) time alignment, plus an A/B flip.
- Signed A minus B spectral difference view with a diverging colormap.
- Launch-time compare options: `--compare`, `--auto`, `--mode`.
- Per-pane decode error reporting and a processing overlay during align/diff.

## [0.2.0] - 2026-07-03

### Added
- Zoom and pan, with sharp re-rendering of zoomed spans via ffmpeg segment decode.
- Tabs for opening many files at once.
- Per-channel or mixdown analysis for multichannel files.
- User-selectable FFT size.
- Recent files and window placement remembered across runs.

## [0.1.0] - 2026-07-02

### Added
- Initial spectrogram viewer on .NET 10 / Avalonia: drop or open an audio file
  and see its spectrogram with time/frequency rulers and a dB legend.
- Streaming ffmpeg-backed decoder and ffprobe metadata reader.
- Streaming spectrogram engine (Hann window, FFT power spectrum, peak-hold
  aggregation) with a magma colormap.

[Unreleased]: https://github.com/rarepops/Spektra/compare/v0.27.3...HEAD
[0.27.3]: https://github.com/rarepops/Spektra/releases/tag/v0.27.3
[0.27.2]: https://github.com/rarepops/Spektra/releases/tag/v0.27.2
[0.27.1]: https://github.com/rarepops/Spektra/releases/tag/v0.27.1
[0.27.0]: https://github.com/rarepops/Spektra/releases/tag/v0.27.0
[0.26.0]: https://github.com/rarepops/Spektra/releases/tag/v0.26.0
[0.25.1]: https://github.com/rarepops/Spektra/releases/tag/v0.25.1
[0.25.0]: https://github.com/rarepops/Spektra/releases/tag/v0.25.0
[0.24.4]: https://github.com/rarepops/Spektra/releases/tag/v0.24.4
[0.24.3]: https://github.com/rarepops/Spektra/releases/tag/v0.24.3
[0.24.2]: https://github.com/rarepops/Spektra/releases/tag/v0.24.2
[0.24.1]: https://github.com/rarepops/Spektra/releases/tag/v0.24.1
[0.24.0]: https://github.com/rarepops/Spektra/releases/tag/v0.24.0
[0.23.0]: https://github.com/rarepops/Spektra/releases/tag/v0.23.0
[0.22.1]: https://github.com/rarepops/Spektra/releases/tag/v0.22.1
[0.22.0]: https://github.com/rarepops/Spektra/releases/tag/v0.22.0
[0.21.0]: https://github.com/rarepops/Spektra/releases/tag/v0.21.0
[0.20.0]: https://github.com/rarepops/Spektra/releases/tag/v0.20.0
[0.19.0]: https://github.com/rarepops/Spektra/releases/tag/v0.19.0
[0.18.1]: https://github.com/rarepops/Spektra/releases/tag/v0.18.1
[0.18.0]: https://github.com/rarepops/Spektra/releases/tag/v0.18.0
[0.17.0]: https://github.com/rarepops/Spektra/releases/tag/v0.17.0
[0.16.0]: https://github.com/rarepops/Spektra/releases/tag/v0.16.0
[0.15.1]: https://github.com/rarepops/Spektra/releases/tag/v0.15.1
[0.15.0]: https://github.com/rarepops/Spektra/releases/tag/v0.15.0
[0.14.0]: https://github.com/rarepops/Spektra/releases/tag/v0.14.0
[0.13.6]: https://github.com/rarepops/Spektra/releases/tag/v0.13.6
[0.13.5]: https://github.com/rarepops/Spektra/releases/tag/v0.13.5
[0.13.4]: https://github.com/rarepops/Spektra/releases/tag/v0.13.4
[0.13.3]: https://github.com/rarepops/Spektra/releases/tag/v0.13.3
[0.13.2]: https://github.com/rarepops/Spektra/releases/tag/v0.13.2
[0.13.1]: https://github.com/rarepops/Spektra/releases/tag/v0.13.1
[0.13.0]: https://github.com/rarepops/Spektra/releases/tag/v0.13.0
[0.12.0]: https://github.com/rarepops/Spektra/releases/tag/v0.12.0
[0.11.3]: https://github.com/rarepops/Spektra/releases/tag/v0.11.3
[0.11.2]: https://github.com/rarepops/Spektra/releases/tag/v0.11.2
[0.11.1]: https://github.com/rarepops/Spektra/releases/tag/v0.11.1
[0.8.2]: https://github.com/rarepops/Spektra/releases/tag/v0.8.2
[0.8.1]: https://github.com/rarepops/Spektra/releases/tag/v0.8.1
[0.8.0]: https://github.com/rarepops/Spektra/releases/tag/v0.8.0
[0.7.2]: https://github.com/rarepops/Spektra/releases/tag/v0.7.2
[0.7.1]: https://github.com/rarepops/Spektra/releases/tag/v0.7.1
[0.7.0]: https://github.com/rarepops/Spektra/releases/tag/v0.7.0
[0.6.0]: https://github.com/rarepops/Spektra/releases/tag/v0.6.0
[0.5.0]: https://github.com/rarepops/Spektra/releases/tag/v0.5.0
