<p align="center">
  <img src="assets/spektra-logo.png" alt="Spektra" width="180" />
</p>

<p align="center">
  <a href="https://github.com/rarepops/Spektra/actions/workflows/ci.yml"><img src="https://github.com/rarepops/Spektra/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/rarepops/Spektra/actions/workflows/github-code-scanning/codeql"><img src="https://github.com/rarepops/Spektra/actions/workflows/github-code-scanning/codeql/badge.svg" alt="CodeQL" /></a>
  <!-- event=push keeps manual 0.0.0-dev test builds out of the release badge; only tag pushes count. -->
  <a href="https://github.com/rarepops/Spektra/actions/workflows/release.yml"><img src="https://github.com/rarepops/Spektra/actions/workflows/release.yml/badge.svg?event=push" alt="Release build" /></a>
  <a href="https://github.com/rarepops/Spektra/releases/latest"><img src="https://img.shields.io/github/v/release/rarepops/Spektra?label=release&color=brightgreen" alt="Latest release" /></a>
  <a href="https://github.com/rarepops/Spektra/releases"><img src="https://img.shields.io/github/downloads/rarepops/Spektra/total?label=downloads" alt="Downloads" /></a>
  <a href="LICENSE.md"><img src="https://img.shields.io/badge/license-PolyForm%20Perimeter%201.0.1-blue" alt="License" /></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4" alt=".NET 11" />
  <a href="https://avaloniaui.net"><img src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2Frarepops%2FSpektra%2Fmain%2Fsrc%2FSpektra.App%2FSpektra.App.csproj&query=%2F%2FPackageReference%5B%40Include%3D%27Avalonia%27%5D%2F%40Version&label=Avalonia&color=8B44AC" alt="Avalonia version, read from the project file" /></a>
  <img src="https://img.shields.io/badge/platform-Windows%20%C2%B7%20Linux%20%C2%B7%20macOS-lightgrey" alt="Platforms" />
</p>

<p align="center">
  <a href="https://github.com/rarepops/Spektra/commits/dev"><img src="https://img.shields.io/github/last-commit/rarepops/Spektra/dev?label=last%20commit" alt="Last commit on dev" /></a>
  <a href="https://github.com/rarepops/Spektra/issues"><img src="https://img.shields.io/github/issues/rarepops/Spektra" alt="Open issues" /></a>
</p>

# Spektra

A desktop audio spectrum analyzer: drop in a file to see its spectrogram, drop in a folder to browse a library and audit the files you pick in a live grid, compare encodes side by side, and get an automated "is this really lossless?" verdict.

<p align="center">
  <img src="assets/shot-spectrogram.png" width="900"
       alt="A FLAC file open in Spektra. The banner reads 'Sharp cutoff at 16.6 kHz, consistent with lossy encoding', and the spectrogram below it stops dead at exactly that frequency with nothing above: lossy audio re-wrapped as lossless." />
</p>

## Features

- Progressive spectrogram with time/frequency rulers and dB legend
- Automated bandwidth verdict: detects a lossy low-pass cutoff and reports Lossless / Suspicious / Lossy with a likely codec/bitrate guess
- Upsampling detection: a hi-res file whose real bandwidth stops at a lower standard rate (a 96 kHz container holding 22.05 kHz of content) is flagged Upsampled, naming the likely true source rate
- Transcode-aware problems: an honest lossy file is not a problem; the audit flags lossy content hiding in a lossless container, a lossy file wearing a lossless name (an MP3 renamed `.flac`), or an mp3/aac whose cutoff sits far below what its bitrate should deliver
- Compilation-aware: a transcoded track hidden inside a compilation, DJ mix, or continuous set is reported Mixed with the suspect stretch's timestamps, instead of being masked by the genuine tracks around it
- Export report: save the bandwidth + integrity audit for the current file or a whole folder as CSV/JSON (File → Export Report… / Export Folder Report…)
- Folder browse-and-audit: drop a folder (or pass it on the command line) for an instant browse tree with any cached verdicts already shown, check the files or folders you want and press Analyze to audit just those into a sortable grid with byte-weighted progress, a remaining-time estimate, and a tiered severity filter (all / suspect + worse / problems only), Drilldown to focus the grid on one subtree, Refresh (Ctrl+F5) to re-read the folder from disk without analyzing anything (new files appear unchecked, deleted ones vanish, the boxes you ticked stay ticked), all backed by a persistent cache shared with the CLI; right-click any row, file, or folder for verbs (open, re-analyze fresh, analyze a folder, copy path, reveal), with multi-row selection honored
- Folder-aware Analyze menu: in a folder tab the menu's folder commands name the folder they would act on (the drilldown scope once you have drilled in), Analyze queues that whole scope through the cache with your checkboxes untouched, and the Duplicate Detective and Folder Manifest launchers open already pointed at it; in any other tab they stay the plain global launchers, and the two track-only checks grey out where there is no track
- Duplicate Detective: find duplicate songs across folders by acoustic fingerprint (renames and format changes cannot hide a copy), grouped with confidence levels and the best copy starred; filter big result sets by label or path, jump straight to a side-by-side comparison against the group's winner, and copy the loser paths for use elsewhere; tick Only differences to turn the same scan into a folder diff, one column per folder holding just the tracks that side alone has, plus every pair of same-named files whose audio differs, the ones that do not line up first, with a playlist to hear each pair back to back; view-only, with HTML/CSV/JSON export
- Imposter Buster: check the copies in your folders against a reference folder you trust, such as a rip you made yourself: song by song, which copies are confirmed as the reference recording, how the others compare (same by fingerprint, another length, partly the same, doesn't line up, can't compare), and which copy has the best real quality, starred; each grade describes the evidence, never a verdict, so the window opens on the songs to hear, with a side-by-side compare against the reference file and a listening playlist of the copies to hear; view-only, with CSV/JSON export and a list of the best copies (also scriptable as `spektra-cli imposters`)
- Folder Manifest: instantly list everything inside a folder as a tree with honest type chips (cached audio verdicts included) and per-folder composition rollups with recursive byte totals; an address bar swaps folders in place, Rescan (or F5) lists the current folder again to pick up files added or removed on disk, columns resize and persist, huge listings cancel, and any folder hops into the audit with one click; view-only, filterable by extension, with HTML/CSV/JSON export of exactly what is shown (also scriptable as `spektra-cli manifest`)
- Zoom & pan: wheel = time zoom, Shift+wheel = frequency zoom, drag = pan, double-click = reset (zoomed spans re-render sharply via ffmpeg segment decode)
- Cursor readout (time, frequency, dB) and a toggleable average-spectrum overlay (peak-hold + time-average)
- Preferences: FFT size, window function (Hann/Hamming/Blackman/Blackman-Harris), color palette (Turbo by default, plus Magma/Inferno/Plasma/Viridis/Cividis/Grayscale, mono phosphor ramps, and custom palettes as JSON files with even anchors or stops pinned to a dB level), a tightness curve for how fast quiet detail fades to black, dynamic-range floor, a linear or logarithmic frequency axis, and how much analyzed audio stays in memory so a file you come back to shows at once
- Save the spectrogram to PNG (Ctrl+S) or copy it to the clipboard (Ctrl+Shift+C)
- Tabs: open many files at once (dialog, drag-drop, or CLI args)
- Per-channel or mixdown analysis for multichannel files
- Recent files + window placement remembered across runs, with a Start new / Keep last preference deciding whether tabs, scan folders, and the manifest folder come back on launch
- Compare two files: stacked spectrograms on a shared time and frequency axis (up to the higher sample rate when the two files differ), synced zoom/pan, manual + automatic (cross-correlation) time alignment, A/B flip, and a signed A−B difference view (diverging colormap) with a numeric diff score
- Null test (time-domain A−B residual) and drift detection for misaligned encodes
- Integrity check: flags corrupt frames, missing data (interior digital silence), and truncated (partially downloaded) files; runs automatically on every file opened in the app (on by default, Preferences toggle; Ctrl+I hides/shows the results) and on demand in the CLI; silent gaps and the missing tail are marked on a lane along the time axis
- Loudness & dynamics: integrated LUFS, loudness range, true peak, crest factor, and a clipping hint (EBU R128 via ffmpeg), in the app (Ctrl+L) or the CLI

## How Spektra compares

Spektra is a free alternative to the tools people reach for when they suspect a "lossless" file is not: [Spek](https://www.spek.cc/) for eyeballing one file, [Fakin' The Funk?](https://fakinthefunk.net/en/) and [Spectro](https://www.getspectro.app/) for checking a lot of them. It gives the same batch verdict the paid tools do, adds the library work they leave out (duplicates, A/B comparison, loudness, integrity), and scripts from a command line on all three desktop platforms.

Advertised features only, taken from each vendor's own pages and checked on 4 September 2026. A blank cell means the vendor does not advertise it, which is not the same as the tool being unable to do it. Some rows go the other way, and those are worth reading before you pick.

| | **Spektra** | Spek | Fakin' The Funk? | Spectro |
| --- | --- | --- | --- | --- |
| Price | Free · source available | Free · GPL | €15.99 · free for 100 files | $24.99 · free for 100 files |
| Desktop app | Windows | Windows · macOS · Linux | Windows · macOS | macOS 13+ |
| Command-line tool | Windows · Linux · macOS | | | |
| Formats | anything ffmpeg decodes | all popular lossy and lossless, via ffmpeg | 13 named formats | 6 named formats |
| Spectrogram view | ✓ | ✓ | ✓ | ✓ |
| Save the spectrogram as an image | ✓ | ✓ | | |
| Automated lossless / lossy verdict | ✓ | | ✓ | ✓ |
| Batch folder audit | ✓ | | ✓ | ✓ |
| Upsampled hi-res detection | ✓ | | | |
| Corrupt / truncated file detection | ✓ | | ✓ | |
| Clipping detection | ✓ | | ✓ | |
| Compilation / DJ mix aware verdicts | ✓ | | | |
| Duplicate finder (acoustic fingerprint) | ✓ | | | |
| A/B compare · null test | ✓ | | | |
| Loudness · LUFS · true peak (EBU R128) | ✓ | | | |
| CSV · JSON · HTML export | ✓ | | | CSV |
| Audio playback | | | ✓ | |
| Watch folder · playlist import | | | | ✓ |
| Writes back to your files (rename · tags) | | | ✓ | ✓ |

Two differences are worth spelling out, because they cut against us as often as for us.

Spektra calls ffmpeg as a separate process instead of bundling a decoder, so it reads whatever your ffmpeg reads and stays out of the licensing question. The cost is that ffmpeg has to be there; the app offers a one-click download when it is not, and the CLI expects it on your `PATH`.

Spektra never modifies your audio files. Every view is read-only and every result leaves as a report, which is the right default for an auditing tool but does mean there is no rename, no tag write, and no colour label to sort by afterwards.

## Accuracy, and your files

Spektra only reads. It never renames, moves, deletes or rewrites a file, and every window that lists your library is view-only.

Spektra also collects nothing and sends nothing about you or your files anywhere: the few connections the desktop app can make, each only when you ask for it or switch it on, are listed in [PRIVACY.md](PRIVACY.md).

The verdicts are evidence, not proof. A bandwidth verdict infers an encoder's low-pass from the spectrum, and an honest recording with nothing up high (a dark master, an old tape source, a spoken-word transfer) can look much like a transcode. Duplicate matching is acoustic, so two different masters of one song may not pair, and a tie stars more than one copy rather than guessing a winner. Read the reason a row gives you before acting on it, and keep a backup before deleting anything on the strength of any tool's verdict, this one included.

As the [licence](LICENSE.md) says, the software comes as is, with no warranty of any kind, and the author is not liable for any damages arising from its use, lost or deleted files included.

## Screenshots

Audit a whole library at once. The tree shows what is where, the grid streams a verdict per file as it lands, and the coloured dots separate a bandwidth problem from an integrity one.

<p align="center">
  <img src="assets/shot-folder-audit.png" width="900"
       alt="A folder tab auditing a library: album tree on the left with per-album problem counts, and a grid of thirteen files on the right carrying bandwidth verdict, cutoff, codec, bitrate, length and integrity. One row reads Upsampled, one Lossy, one Corrupt." />
</p>

Duplicate Detective matches by acoustic fingerprint, so the same song is found again across formats and filenames, with the best copy starred.

<p align="center">
  <img src="assets/shot-duplicates.png" width="900"
       alt="The Duplicate Detective window listing groups of duplicate tracks found across FLAC and MP3 copies of the same album, each group starring the better copy and explaining in words which one won and why, with an unticked Only differences checkbox beside the filter box." />
</p>

Ticking Only differences turns the same scan into a folder diff. Every track the scan is confident both folders hold disappears, and each folder gets a column of what only it has, so two copies of a library answer "what is missing from which side" in one pass. A folder with nothing unique still gets a column saying so, because that is an answer too. Above the columns, Same name, different audio lists the files whose names say they are the same track while their audio differs, each pair labelled by how its opening seconds line up and shown with both lengths: the shape a mislabeled download or a cover sold under the original's name takes, so the pair is worth a listen before you trust either copy.

<p align="center">
  <img src="assets/shot-folder-diff.png" width="900"
       alt="The Duplicate Detective window with Only differences and Hide name matches ticked. At the top, the Same name, different audio list holds one pair, 06 - Encore, labelled Doesn't line up: a cover, another song, or a heavy remaster, with same name and the lengths 1:00 vs 1:10 in amber, and each folder's copy named underneath. Below it the group list is replaced by two side-by-side columns, one per scanned folder: the FLAC folder lists the single track only it holds and the MP3 folder a different one, while the four tracks both folders share are hidden. The footer counts four the same, two same name only, two in one folder only, and no weak matches." />
</p>

Imposter Buster checks downloaded copies against a reference folder you trust, such as your own rips. A copy's tags and name only pair it with a reference file; its audio decides the grade, and the confirmed rows are dimmed so the copies to hear stand out. Here those are a copy carrying its reference file's own Spotify ID whose opening does not line up with it, one that is the same by fingerprint but opens differently, and one with the same opening that runs 26 seconds short. The star marks each song's best real copy, and a confirmed full-band FLAC takes it from an AAC reference.

<p align="center">
  <img src="assets/shot-imposters.png" width="900"
       alt="The Imposter Buster window checking the folders Old and New against the reference folder Rips, on the To hear view, with To hear 3, All clear 2, No reference 1 and Not in the checked folders 1 above the grid. Three songs are listed, each as its reference row followed by its copies, and the confirmed rows are dimmed. One copy, paired by Spotify ID, reads Doesn't line up: a cover, another song, or another master. One reads Same by fingerprint, but the openings don't line up: another master, an edit, or a re-recording. One reads Same opening, another length: an edit, another cut, or a cut-off file, its length 1:04 in amber against the reference's 1:30. A full-band FLAC copy paired by ISRC and graded The reference recording carries the star over its AAC reference, and the Match and Quality columns show how each copy was paired and what it is." />
</p>

Compare two encodes on a shared time axis, aligned automatically, with a signed A minus B difference view showing exactly what the smaller file threw away.

<p align="center">
  <img src="assets/shot-compare.png" width="900"
       alt="The same track compared as FLAC and as MP3, in difference view: a solid band above 20 kHz marks everything the MP3 discarded, with alignment controls and a numeric difference score below the plot." />
</p>

## Keyboard shortcuts

These are the defaults; all of them except `F1` can be changed (see [Changing the shortcuts](#changing-the-shortcuts) below). **Help → Controls** (`F1`) always shows the keys actually in force, which is the list to trust if you have remapped anything.

| Shortcut | Action |
| --- | --- |
| `Ctrl+O` · `Ctrl+Shift+O` | Open audio files · open a folder to audit |
| `Ctrl+W` · `Ctrl+Tab` | Close tab · switch tabs (Shift to reverse) |
| `Ctrl+S` · `Ctrl+Shift+C` | Save the spectrogram to PNG · copy it to the clipboard |
| `Ctrl+E` · `Ctrl+R` | Preferences · toggle the average-spectrum overlay |
| `Ctrl+I` · `Ctrl+L` | Check integrity · measure loudness (press again to hide/show) |
| Wheel · `Shift`+Wheel | Zoom time · zoom frequency |
| Drag · Double-click | Pan · reset the view |
| `T` · `D` · `A` · `Esc` | Compare view: flip A/B · difference · auto-align · back to both |
| `Ctrl+D` · `Ctrl+Shift+S` | Compare two files · export the current file's report |
| `Ctrl+0` · `Ctrl+1`..`Ctrl+9` | Reset the view · jump to tab N |
| `Ctrl+Up` / `Ctrl+Down` · `F5` | Previous / next channel · reload the file or analyze the folder's checked files (`Shift+F5` = ignore the cache) |
| `Ctrl+Left` / `Ctrl+Right` | Previous / next file in the folder, in the same tab |
| `Ctrl+F5` | Folder tab: re-read the folder from disk, keeping your ticked checkboxes |
| `Ctrl+H` | Toggle the crosshair (cursor line + readout) |

### Changing the shortcuts

Put a `keybindings.json` beside your settings in `%APPDATA%\Spektra`, listing only the commands you want to move, and restart Spektra:

    {
      // browser-style navigation between files
      "next-file": "Alt+Right",
      "previous-file": "Alt+Left",
      "save-image": ""
    }

An empty string unbinds a command. Comments and a trailing comma are allowed, since this file is meant to be edited by hand. Modifiers are `Ctrl`, `Shift` and `Alt` in any order and any casing, and the key is whatever you would call it: `S`, `F5`, `0`, `Left`, `Esc`, `Tab`, `PageUp`.

Binding a command to a key another command already uses is allowed, and the other command loses that key: that is what remapping means, and leaving both bound would fire two things on one press. Swapping two commands' keys therefore works as written. Spektra never writes this file, and never fails over it: anything it cannot understand is listed in the Controls window and skipped, leaving that command's default alone, so a typo costs one line rather than your keyboard.

The command names are:

    open-files        open-folder       close-tab         next-tab
    previous-tab      preferences       save-image        copy-image
    export-report     reset-view        toggle-spectrum   toggle-crosshair
    next-channel      previous-channel  next-file         previous-file
    check-integrity   measure-loudness  reload            reload-fresh
    refresh-folder    compare           compare-flip      compare-diff
    compare-both      compare-align

`F1` is deliberately not in that list. It opens the window documenting every other key, so it stays put. The `Ctrl+1`..`Ctrl+9` tab jumps are positional rather than a command each, and are also fixed.

Check for a newer release any time from **Help → Check for Updates**. Spektra never updates itself behind your back: it tells you when a newer release exists, links to it, and on request downloads the right file for your machine (the installer for an installed copy, the portable zip otherwise) into your Downloads folder, checking it against the release's `SHA256SUMS.txt` before offering to install it. You can also enable a quiet once-a-day check on startup in Preferences.

## Documentation

- **[GUI guide](docs/gui.md)**: inspecting files, verdict banners, compare workflows, integrity/loudness checks, report export.
- **[CLI guide](docs/cli.md)**: every command with sample output, JSON/CSV reports, exit codes, and scripting examples.

## Download

Grab the latest build from the **[releases page](https://github.com/rarepops/Spektra/releases/latest)**:

- `Spektra-<version>-Setup.msi`: the Windows installer. It installs the desktop app and the command-line tool together, and its Options page has a checkbox for putting both on your PATH (`spektra` opens the app, `spektra-cli` runs the command-line tool) and one for adding Spektra to the Explorer right-click menu.
- `Spektra-<version>-Setup.zip`: the same installer inside a zip, for a browser or mail filter that refuses a bare `.msi` download. Extract and run it; the extracted file matches the `Setup.msi` line in `SHA256SUMS.txt`.
- `Spektra-<version>-win-x64.zip`: the portable desktop app, no install needed.
- `spektra-cli-<version>-<os>.zip`: the command-line tool on its own (Windows, Linux, macOS), for machines that do not want the app. Also on npm as [`spektra-cli`](https://www.npmjs.com/package/spektra-cli), which picks the build for your machine: `npm install -g spektra-cli`.

Spektra isn't code-signed yet, so Windows SmartScreen may show **"Windows protected your PC"** or an **Unknown Publisher** prompt. That's expected for an unsigned independent build, not a sign of a problem: choose **More info → Run anyway** to continue. To verify a download first, check it against the `SHA256SUMS.txt` published with each release:

    # Windows (PowerShell)
    (Get-FileHash .\Spektra-<version>-Setup.msi -Algorithm SHA256).Hash

    # Linux
    sha256sum --ignore-missing -c SHA256SUMS.txt

    # macOS
    shasum -a 256 --ignore-missing -c SHA256SUMS.txt

The MSI build's uninstaller removes Spektra and its downloaded copy of ffmpeg. Your settings, custom palettes, and the analysis cache in `%APPDATA%\Spektra` are kept unless you tick "Also remove settings, palettes, and the analysis cache" while uninstalling.

## Requirements

- Windows for the desktop app (Avalonia keeps Linux and macOS possible). The command-line tool runs on Windows, Linux (x64 with glibc) and macOS (Intel and Apple silicon).
- [ffmpeg + ffprobe](https://ffmpeg.org/), found via the app folder, `%LOCALAPPDATA%\Spektra\ffmpeg`, or `PATH`. If they are missing, the desktop app offers a one-click download; the command-line tool expects them to be there already. ffmpeg is invoked as a separate process and is not linked or bundled.

## Build & run

    dotnet run --project src/Spektra.App -- <optional-audio-file>

Compare two files directly (also available in-app via File → Compare…):

    dotnet run --project src/Spektra.App -- --compare <fileA> <fileB> [--auto] [--mode diff]

## Command line

Spektra ships a small cross-platform companion CLI (command-line interface, `spektra-cli`) that reuses the analysis engine. It comes with the installer, as a standalone zip, and from npm:

    npm install -g spektra-cli      # or run it once: npx spektra-cli audit ~/Music

The npm package carries the same self-contained binaries the releases page does, one per platform, and npm installs only the one your machine can run: Windows x64 (ARM64 under emulation), Linux x64 with glibc, and macOS on Intel or Apple silicon. It still needs ffmpeg on your `PATH`, which it does not bundle.

It writes to stdout and exits 1 on findings (for `audit`: a transcode, a lossy file under a lossless name, an upsample, corruption, or an unreadable file; an honest lossy file is fine):

    spektra-cli report <file|folder> ...   Bandwidth verdict per file.
    spektra-cli scan <folder>              Compact bandwidth scan of a library.
    spektra-cli check <file|folder> ...    Integrity check (corruption / missing data).
    spektra-cli audit <file|folder> ...    Bandwidth + integrity together (cached).
    spektra-cli dupes <folder> ...         Find duplicate songs across folders and formats; mark the best copy.
    spektra-cli imposters --reference <folder> <folder> ...  Check copies against a trusted reference folder; mark the best real copy.
    spektra-cli manifest <folder>          List everything in a folder with type chips (no decoding, works without ffmpeg).
    spektra-cli inventory <folder>         Tags and embedded cover art per file, machine-readable (no decoding).
    spektra-cli loudness <file|folder> ... Loudness (LUFS), true peak, and dynamics.
    spektra-cli diff <fileA> <fileB>       Compare two files: align, spectral diff, null test.
    spektra-cli image <file>               Render the spectrogram to a PNG (no window).

Add `--json` or `--csv` to any command except `image` for a machine-readable report:

    spektra-cli scan Music --csv > library.csv

`spektra-cli diff` exits 0 when two files are effectively identical (verify a rip or transcode is transparent) and 1 when they differ; `spektra-cli --version` prints the version.

Full command reference with sample output and scripting recipes: **[docs/cli.md](docs/cli.md)**.

(`--report` / `--scan` are accepted too.) Build it with `dotnet publish src/Spektra.Cli -c Release`.

Using Claude Code? The `spektra-cli` plugin teaches it these commands and how to read their verdicts: see [Use with Claude Code](docs/cli.md#use-with-claude-code).

## Test

    dotnet test --project tests/Spektra.Tests -c Release

`ffmpeg` and `ffprobe` must be on `PATH`, because the tests decode audio.

## License

[PolyForm Perimeter 1.0.1](LICENSE.md). © Rares (rarepops).
