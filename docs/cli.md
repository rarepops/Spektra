# Spektra CLI guide

The `spektra-cli` command-line tool reuses the desktop app's analysis engine. It writes plain text to stdout (pipe/redirect friendly) and uses the exit code to signal problems, so it drops straight into scripts and CI. `spektra-cli --version` prints the version.

    spektra-cli <command> <file|folder> ... [--json|--csv] [--jobs N]

Install it with the Windows installer, from a `spektra-cli-<version>-<os>.zip` on the [releases page](https://github.com/rarepops/Spektra/releases/latest), or from npm:

    npm install -g spektra-cli      # or run it once: npx spektra-cli audit ~/Music

The npm package holds the same self-contained binaries as the zips, one per platform, and npm installs only the one the machine can run (Windows x64, ARM64 under emulation; Linux x64 with glibc, so not Alpine; macOS Intel and Apple silicon). It bundles no ffmpeg, exactly like the zips.

- `report`, `check`, `audit` and `loudness` take either one **folder**, which recurses into every audio file beneath it (flac/mp3/wav/ogg/opus/m4a/aac/wma/ape/wv/aiff/aif/alac), or one or more individual files. A path that does not exist, or a folder given together with other paths, exits `2` before anything is analyzed, so a mistyped path cannot pass for a clean run.
- Folders are analyzed in parallel using about 80% of the CPU cores; cap the workers with `--jobs N` (or `-j N`). Output order always matches input order.
- **Exit codes:** `0` clean, `1` findings, `2` setup errors (e.g. ffmpeg missing, a path that does not exist, a folder given together with other paths). Findings per command: `report`/`scan` anything lossy, upsampled, or mixed, or a file that could not be read, `check` corruption, `audit` real problems only (a transcode, a lossy file under a lossless name, an upsample, corruption, or an unreadable file; an honest lossy file is not a problem), `dupes` one or more duplicate groups found, `imposters` a checked copy not confirmed as the reference recording, `loudness` a file that could not be measured, `diff` the files differ. `manifest` and `inventory` make no judgement and so never report findings: they exit `0` whatever they list. Requires ffmpeg + ffprobe on `PATH` (except `manifest`, which never decodes and needs neither).

## report: bandwidth verdict per file

    $ spektra-cli report rip.flac
    rip.flac
      rip.flac - FLAC · 44.1 kHz · 16-bit · 2 ch · 3:41 · 1040 kbps
      Sharp cutoff at 16.0 kHz. Consistent with lossy encoding (MP3 128 / AAC ~128).

A hi-res file whose content stops at a lower standard rate is called out as upsampled instead of lossy:

    $ spektra-cli report "vinyl-96k.flac"
    vinyl-96k.flac
      vinyl-96k.flac - FLAC · 96 kHz · 24-bit · 2 ch · 4:02 · 2116 kbps
      Bandwidth ends near 22.0 kHz; matches a 44.1 kHz source upsampled to 96 kHz.

Possible verdicts: **Lossless** (full-band), **Suspicious** (a rolloff that could be natural, or a sharp wall at 20 kHz or above, which high-bitrate lossy and band-limited masters share), **Lossy** (sharp codec cutoff, with a codec/bitrate guess), **Upsampled** (bandwidth matches a lower standard rate's Nyquist), **Mixed** (a transcode-suspect segment hides inside an otherwise-clean file, as in a compilation or continuous mix), **Unknown** (too quiet / too band-limited to judge).

## scan: compact library sweep

    $ spektra-cli scan Music
    Scanning 1247 audio file(s) under Music ...
      [LOSSLESS]        Album/01 Intro.flac
      [LOSSY   ] 16.0k  Album/02 Transcode.flac
      [UPSAMPLE] 22.0k  HiRes/03 Fake96k.flac
      [SUSPECT ] 19.2k  Album/04 OldMaster.flac
    ...
    1247 files: 1180 lossless, 12 suspect, 31 likely lossy, 4 upsampled, 0 mixed, 18 unknown, 2 errors.

`scan` takes exactly one folder: no argument, two or more, a path that does not exist, or a file all exit `2`. A file that could not be read prints as `[ERROR   ]`, counts under `errors`, and makes the run exit `1`.

## check: integrity (corruption / missing data)

    $ spektra-cli check download.flac
      [CORRUPT] download.flac - Likely corrupt or incomplete · 3 decode errors, truncated (1:02 of 3:45).

    1 files: 0 ok, 0 suspect, 1 corrupt.

Suspect means worth a listen: one or two stray decode errors (an isolated damaged frame, or junk bytes appended by a bad tagger). Corrupt means provable damage: decode failure, three or more errors, or a file shorter than the length its own header declares. Interior silent gaps are reported in the summary but never raise the verdict (silence is legal audio). Files whose header duration is only a bitrate estimate (an mp3 without a Xing header) are never judged truncated, since the estimate proves nothing.

## audit: bandwidth + integrity together

    $ spektra-cli audit Music
      bandwidth=Lossless           integrity=Ok       01 Intro.flac
      bandwidth=Lossy 16.0k        integrity=Ok       02 Transcode.flac
      bandwidth=Upsampled 22.0k    integrity=Ok       03 Fake96k.flac
      bandwidth=Lossy 16.0k        integrity=Ok       04 Renamed.flac · holds mp3

    4 files, 3 with problems.

A `Lossy` verdict counts as a problem only when it should not be there: lossy content inside a lossless format (`Transcode.flac` above), or an mp3/aac whose cutoff sits far below what its bitrate should deliver (a 320 kbps MP3 walling at 16 kHz was re-encoded from a ~128 kbps source). An MP3 with the cutoff its bitrate predicts is just an MP3 and exits `0`.

A lossy file under a lossless name is a problem whatever its bandwidth verdict. `04 Renamed.flac` above is an MP3 that was renamed: it still decodes as one, so its line ends `· holds mp3` (the real codec) while its name promises lossless. The same goes for a lossy codec under `.wav`, `.aiff`, `.aif`, `.ape`, `.wv` or `.alac`; `.m4a`, `.ogg` and `.wma` can hold either kind, so they claim nothing.

When the argument is a folder, the `File` column holds each file's path relative to it (nested rows read `Album/CD2/03.flac`), in text, CSV, and JSON output alike; explicit file arguments keep the bare name.

Audit results are cached per file in `%APPDATA%\Spektra\audit-cache.db` on Windows, in `~/.config/Spektra` on Linux (`$XDG_CONFIG_HOME/Spektra` if you set it) and in `~/Library/Application Support/Spektra` on macOS, keyed by size and modified time, so repeat runs of the same library only analyze new or changed files. Pass `--fresh` to ignore the cache and re-analyze everything; results are written back either way. The cache is disposable: deleting the file just means the next audit starts cold. The `audit` command analyzes immediately and in full, while the desktop app's folder tab is the fine-grained counterpart (browse, pick which files to check, then analyze); both share this same on-disk cache, so a file analyzed in one is already cached for the other.

Add --html report.html to also write the audit as a self-contained dark HTML page (sortable table; a lossy codec under a lossless name shows red in the Codec column).

## dupes: find duplicate songs, keep the best

    $ spektra-cli dupes /music
    Group 1 · Song Title · 2 files · sameness High · reclaim 3.2 MB
      * /music/Album/01 Song Title.flac  [flac · Lossless · Ok] sameness 1.00
        /music/Downloads/song title (v2).mp3  [mp3 · Lossy 16.0k · Ok] sameness 0.97  found by audio
        quality High: winner is full-band lossless (flac), runner-up is mp3 cut at 16.0 kHz
    1 group(s) · 2 files · reclaimable 3.2 MB · 214 scanned

Matches audio fingerprints across every folder given on the command line, so duplicates are found by what they sound like rather than by filename, tags, or folder layout; a renamed, retagged, or relocated copy still matches (`found by audio` marks a member whose name doesn't share any word with the group's label). Give two or more folders to also catch duplicates that live in separate libraries, e.g. `spektra-cli dupes Music Downloads`.

Inside a group the winner (marked with `*`; a tie can mark more than one) is the copy worth keeping, ranked by the same bandwidth and integrity facts `audit` reports: full-band lossless beats a lossless file with a suspicious wall at or above 20 kHz, which beats honest lossy ranked by cutoff, which beats a proven transcode or upsampled container; a file whose bandwidth is fine overall but has a lossy wall in part of it (the Mixed verdict) ranks with the transcodes, below an honest lossy file; corrupt members drop to the bottom outright and suspect integrity costs one class. The `quality` line names the winner and runner-up and says how sure the ranking is (`High`, `Medium`, or `Low`); treat `Low` as "look before you delete."

Files too short to fingerprint reliably, or that cannot be read, are listed as not analyzed (the reason is in brackets) instead of silently dropped:

      ! not analyzed: /music/Jingles/station-id.wav (shorter than 20 s)

With `--json` or `--csv` the rows are the grouped files only, so those files cannot appear in them. One line on stderr counts them instead (stdout and the exit code carry no sign of it), and a run without `--json` or `--csv` lists which:

    spektra-cli dupes: 1 file(s) were not analyzed and could not be matched (shorter than 20 s, or unreadable); run without --json or --csv to list them.

**Stated limits, by design:** candidates must land within 15 seconds of each other's decoded duration, so a radio edit will not pair with the extended mix; files under 20 seconds are excluded outright, since that is too little audio to fingerprint with confidence; the aligned match must cover most of the shorter file, so two tracks that merely share a section (a sample, a common intro or beat) do not pair; and matching is on audio content, not intent, so a remix, live version, or edit of a song is a different recording and will not group with the original even though a person would call them "the same song." Two copies sourced from noticeably different masters (say, a streaming rip and a differently mastered release of the same track) may also fail to pair: the fingerprint judges them different audio, which errs on the safe side.

`dupes` rides the same cache as `audit`, so a file already audited or duped once is not re-decoded for the other command. Fingerprints re-extract automatically whenever `FingerprintVersion` bumps, independent of the bandwidth/integrity cache, so an algorithm change never mixes old and new fingerprints. Pass `--fresh` to ignore the cache and re-analyze everything. `dupes` is view-only: it never renames, moves, or deletes a file, no matter which copy wins.

Add --html report.html to also write the groups as a self-contained dark HTML page (collapsible groups, winners starred).

**Exit codes:** `0` no duplicate groups found, `1` one or more duplicate groups found, `2` usage or environment error (no folder given, an argument that is not an existing directory, or an ffmpeg that cannot start).

### dupes --diff: what differs between two folders

    $ spektra-cli dupes --diff /music/Old /music/New
    Same name, different audio · 1 to listen to first · 1 similar
      1. Doesn't line up: a cover, another song, or a heavy remaster · same name · 3:41 vs 3:12
         Old: /music/Old/Artist Name - Song Title.flac
         New: /music/New/Artist Name - Song Title.flac
         the copy in New is the same audio as Artist Name; Guest Two - Song Title.flac in Old
      2. Partly the same: another mix or edit · near name · 3:20 vs 3:35
         Old: /music/Old/Song Title - Radio Edit.flac
         New: /music/New/Song Title.flac
    Only in Old · nothing
    Only in New · 1 file(s) · 28.4 MB
         /music/New/Bonus Track.flac

`dupes --diff` asks what differs between folders holding nearly the same music, the question the desktop app's **Only differences** view answers. It prints, in this order, the files with the same name and different audio, the weak matches (groups too weak to take on trust, with their members), what each folder alone holds (every folder gets its line, `nothing` included), and the files that could not be analyzed; groups the scan is confident are the same recording are left out, whatever their format or quality.

A file is a suspect when it has a name twin in another of the folders and none of its twins there shares its audio group; any shared group clears it, a weak one included. That is the shape a cover sold under the original's name takes, but a mislabeled remix or another master of the same song takes it too, so nothing here calls a copy fake: the label describes the evidence and you decide by ear. Twins are looked for in order: identical names first, then the same title with one copy crediting artists the other leaves out (both read `same name`), then names that agree only once version words such as Remastered or Radio Edit are set aside, or where one name otherwise sits inside the other (`near name`).

Each pair is labelled by how the opening seconds of its two copies line up. `Doesn't line up` (a cover, another song, or a heavy remaster) and `Can't compare` (one copy is broken or too short) are the pairs to listen to first and come first; `Partly the same` (another mix or edit) and `Same performance` (another master, or identical) follow, counted as similar. Within a label, same-name pairs come before near-name ones. When a copy's audio matches another file in the scan, a line under the pair names that file and its folder, as in the example above.

Alignment can clear a pair but never convict one: only the first 10 seconds of each copy are compared, within 2 seconds either way, so a different intro, a larger offset, or a copy that opens with silence there reads as `Doesn't line up` too. Files under 20 seconds, which the duplicate hunt never groups, are aligned like any other, so two identical short tracks appear here as `Same performance`.

With `--json` or `--csv` the report is one row per pair or file, in the same order, its `Kind` one of `suspect`, `weak`, `only-in` and `not-analyzed`. The columns are `Kind, Root, Path, OtherRoot, OtherPath, NameStrength, Label, AlignConfidence, Seconds, OtherSeconds, SameAudioAs, OtherSameAudioAs, Group, Reason` (camelCase keys in JSON). A suspect row holds the first folder's copy in `Root` and `Path` and the other copy in the `Other` columns; `NameStrength` and `Label` hold enum names (`SameName`, `NearName`; `DoesntLineUp`, `CantCompare`, `PartlySame`, `SamePerformance`) and `AlignConfidence` is rounded to 3 places. A weak row carries its `Group`, and a not-analyzed row its `Reason`. A file in a suspect pair is never also listed as `only-in` or `not-analyzed`, since the pair already shows it; a member of a weak group that is also in a suspect pair is listed under both, because both facts hold.

Add `--playlist out.m3u8` to also write the pairs to listen to first as an `.m3u8` playlist (UTF-8 without a byte-order mark) for your own player, in the order shown: each pair's copy from the first folder, then its copy from the second, so the two play back to back. `--html` is refused with `--diff` (use `--json`, `--csv` or `--playlist`), and `--diff` needs two or more folders. A note on the name: the top-level `spektra-cli --diff` is the two-file `diff` command; here `--diff` is an option after `dupes`.

**Exit codes:** `0` nothing differs (files that could not be analyzed do not count on their own), `1` at least one suspect pair, weak match, or file only one folder holds, `2` usage or environment error (fewer than two folders, a folder that does not exist, `--html` with `--diff`, a playlist that cannot be written, labels that could not be checked, or an ffmpeg that cannot start).

## imposters: check copies against a trusted folder

    $ spektra-cli imposters --reference /music/Rips /music/Old /music/New
    Imposter Buster · reference Rips · 5 song(s) · 1 with no copy confirmed · 1 with a copy that differs · 3 all clear · 1 file(s) with no reference · 1 reference file(s) not in the checked folders · 14 scanned
    No copy is confirmed as the reference recording · 1
      1. Artist Name - Song Three
         reference: /music/Rips/Artist Name - Song Three.m4a · 3:41 · aac cut at 19.5 kHz
         Old: /music/Old/Artist Name - Song Three.flac · 3:12 · Doesn't line up: a cover, another song, or another master · matched by Spotify ID
              the same audio as Artist Name - Other Song.m4a in Rips
         best copy: the reference file
    A copy is not confirmed as the reference recording · 1
      2. Artist Name - Song One
         reference: /music/Rips/Artist Name - Song One.m4a · 3:41 · aac cut at 19.5 kHz
         Old: /music/Old/Artist Name - Song One.flac · 3:41 · The reference recording
         New: /music/New/Artist Name - Song One.flac · 3:39 · Partly the same: another mix or edit
         best copy: Old: Artist Name - Song One.flac · winner is full-band lossless (flac), runner-up is aac cut at 19.5 kHz
    No reference by name or ID · 1 file(s)
         /music/Old/Bonus Track.flac
    Not in the checked folders · 1 reference file(s)
         /music/Rips/Rips Only.m4a

`imposters` checks the folders you list against a **reference folder** you trust to hold the recordings you mean, such as a rip you made yourself: for every song the reference folder names, it says which copies in the other folders are confirmed as the reference recording, how the others compare, and which copy has the best real quality. It answers what `dupes --diff` cannot: comparing two download folders shows only where they disagree, so it cannot tell which copy is the right one, and a wrong recording that both folders hold passes unseen. The reference folder is taken on trust: if one of its files holds a different recording from the one you meant, the copies that hold the one you meant read as different.

Songs come from track IDs and names. Every audio file in the reference folder is a reference file, and every audio file in the other folders a checked file. A checked file's candidates are the reference files whose tags carry the same Spotify track ID or ISRC as its own (a `spotid` or `isrc` tag, or a Spotify track link in any tag, such as the comment), and the reference files its name pairs it with. By name, those are the reference files with the same name, whatever the format, or with the same title where one name credits artists the other leaves out, however short the names: `Artist - Title` finds `Artist, Guest - Title`. A name with no artist in it (no ` - `) pairs with an identical name, or, when its title has three or more words, with `Artist - <that title>`; a shorter one never does, so `Intro` is not a copy of every `Artist - Intro`. A solo and a collaboration can share a title, so the audio decides between them, not the closer name. A name a version word apart (Radio Edit against Extended Mix) names another recording and is never a candidate by name. Each checked file is graded against every candidate and keeps the best grade, which makes it a copy in that reference file's song. Between candidates with the same grade, one that shares the copy's Spotify ID comes first, then one that shares its ISRC, then one the name found. An ID never confirms a copy: the audio decides the grade. So a copy whose tags carry a reference file's own ID while its audio does not line up claims to be that track and holds something else, or another master of it, and only a listen tells which. A checked file with no candidate is listed under `No reference by name or ID`, and a reference file that no copy chose under `Not in the checked folders`; neither counts as a finding.

Each copy gets one of six grades. A grade describes the evidence, never a verdict on the file, so listen before you act on one:

- `The reference recording`: the copy's fingerprint is all but identical to the reference file's, or their first 10 seconds line up as the same performance and their lengths are less than 10 seconds apart. This is the only grade that confirms a copy.
- `Same by fingerprint, but the openings don't line up: another master, an edit, or a re-recording`: the fingerprints match across the whole length (as `dupes` would group the two) but the openings do not line up, which another master, another edit and a careful re-recording all give; it does not confirm the copy, so it is listed to hear.
- `Same opening, another length: an edit, another cut, or a cut-off file`: the first 10 seconds line up as the same performance, but the lengths are 10 seconds or more apart. Alignment reads only the opening, so without this rule a radio edit that opens like its extended mix would pass as the same recording.
- `Partly the same: another mix or edit`: the openings line up only in part.
- `Doesn't line up: a cover, another song, or another master`: the openings do not line up. Only the first 10 seconds are compared, within 2 seconds either way, so another master of the right recording, another intro, a larger offset, or a copy that opens with silence reads this way too.
- `Can't compare: a copy is broken or too short`: the copy or the reference file could not be decoded, or one of them holds less than 10 seconds of audio.

A song's copies add up to its verdict: every copy is confirmed as the reference recording (all clear), at least one is and another is not, or none is. The text lists the songs with no copy confirmed first, then the songs where a copy is not confirmed beside one that is, numbered on across both, and counts the all-clear songs in its first line only. Each song shows its reference file with its length and quality, then each copy with its folder, length and grade, and a copy paired by an ID says so at the end of its line (`matched by Spotify ID` or `matched by ISRC`). When the scan found a copy's audio in another file than its own reference file, a line under the copy names that file and its folder: above, Song Three's copy carries Song Three's own Spotify ID while holding the same audio as another song of the reference folder.

The best copy is ranked among the reference file and the copies graded `The reference recording`, on the same quality ladder `dupes` uses: an honest lossy file outranks a lossless transcode, and identical top copies tie (both are named, joined by `=`). A copy that is not confirmed is never the best copy, whatever its quality and even when it is the same by fingerprint: it may sound better, but it is not a confirmed copy of this recording. With no copy confirmed, the best copy is the reference file itself. A file the scan could not analyze is not ranked, and a song with nothing to rank says `no copy could be ranked`.

With `--json` or `--csv` the report is one row per file, its `Kind` one of `reference` (a song's reference file), `copy` (a checked file graded against it), `no-reference` and `reference-only`. Every song is listed, the all-clear ones included, in the text's order with the all-clear songs last, each reference row followed by its copies; then the checked files with no reference, then the reference files not in the checked folders. The columns are `Kind, Song, Verdict, Root, Path, Grade, AlignConfidence, Seconds, ReferencePath, ReferenceSeconds, Best, Quality, SameAudioAs, Similarity, MatchedBy` (camelCase keys in JSON). `Song` (the reference file's name without its extension) and `Verdict` (`NoneConfirmed`, `SomeConfirmed` or `AllConfirmed`) are set on reference and copy rows; `Grade` (`Confirmed`, `SameByFingerprint`, `OtherLength`, `PartlySame`, `DoesntLineUp` or `CantCompare`), `AlignConfidence`, `ReferencePath`, `ReferenceSeconds`, `SameAudioAs`, `Similarity` and `MatchedBy` on copy rows only. `AlignConfidence` is the alignment score behind the grade, rounded to 3 places, and null when an all but identical fingerprint confirmed the copy or nothing could be compared. `Similarity` is the fingerprint similarity between the copy and its reference file, from 0 to 1 and rounded to 3 places: from 0.93, when the two share an audio group, it confirms the copy on its own, and it is null where the scan did not match the two. `MatchedBy` is how the copy was paired with its reference file, the strongest that holds: `SpotifyId` (both files' tags carry the same Spotify track ID), `Isrc` (the same ISRC) or `Name` (neither, and the names pair them). `Best` is true on the best copy of each song (a tie marks more than one), and `Quality` describes the file as `dupes` does (`aac cut at 19.5 kHz`), null for a file the scan could not analyze. `Root` and the paths are absolute.

Add `--playlist out.m3u8` to also write the copies to listen to as an `.m3u8` playlist (UTF-8 without a byte-order mark) for your own player, in the order shown: for each song with a copy that is not confirmed, its copies that are not confirmed, then its reference file, so your player walks a song's copies and then the recording they should be. A copy holding the same audio as one already listed for its song is left out, and the paths are absolute.

`imposters` rides the same cache as `audit` and `dupes`, so a file already analyzed is not decoded again, and each file's track IDs are read from its tags once and kept in the same cache; `--fresh` re-analyzes everything and reads every file's tags again, and the grades themselves are worked out on every run. It is view-only: it never changes, renames, moves or deletes a file, whichever copy wins.

**Exit codes:** `0` every checked copy is confirmed as the reference recording (files with no reference, and reference files with no copy, do not count), `1` at least one checked copy is not confirmed, `2` usage or environment error (no `--reference`, no folder to check, a folder that does not exist, the reference folder also given as a folder to check, a playlist that cannot be written, copies that could not be checked, or an ffmpeg that cannot start).

## manifest: list everything, decode nothing

    $ spektra-cli manifest /music/Album
    flac      28.4 MB  /music/Album/01 Song.flac · Clean
    mp3        7.3 MB  /music/Album/02 Other Song.flac · Problem
    jpg      812.0 KB  /music/Album/cover.jpg
    nfo        2.0 KB  /music/Album/notes.nfo
    4 file(s) · 1 flac · 1 jpg · 1 mp3 · 1 nfo · 36.5 MB

The GUI's Folder Manifest as a command: one folder, every file (audio or not) with a type chip, size, and, for audio the audit cache has seen before, the honest codec and a verdict (`Clean`, `Suspect`, `Problem`), so a FLAC that is really a transcode is called out here too, and so is an MP3 renamed `.flac` (the chip shows its real codec, `mp3`, and the verdict reads `Problem`, as on the second line above). The summary line is the folder's composition rollup plus its recursive size on disk. Nothing is ever decoded and no file is ever touched, which also makes this the one command that works without ffmpeg installed.

Add `--html manifest.html` for the self-contained collapsible tree page, or `--csv` / `--json` for flat rows (`Path, Name, Kind, Severity, SizeBytes`; camelCase keys in JSON), depth-first in display order.

**Exit codes:** `0` listed, `2` usage error or unreadable folder.

## inventory: hand a whole library to another tool

    $ spektra-cli inventory Music/Album
      Album/01 Intro.flac  [flac] Aurora - Intro · art 600x600
      Album/02 Drift.flac  [flac] Aurora - Drift · no art
      Album/cover.jpg  [jpg]
      [unreadable] Album/03 Cut.flac - ffprobe could not read this file.
    4 files: 2 audio, 1 other, 1 unreadable.
    Audio: 2 tagged, 1 with embedded art.

Everything one folder holds, in a form another program can work from: one row per file with its tags, its stream facts, and whether it carries embedded cover art. It exists so a script or an agent can rename by tag, find albums missing artwork, or audit a collection's metadata without running its own probe over thousands of files.

Tags are normalized rather than passed through, because taggers disagree. `5/12` becomes a track and a total, `TOTALTRACKS` (the separate Vorbis convention, which ffprobe does not fold in) fills the total when the slash form is absent, and any date shape (`2019`, `2019-04-12`, `2019-04-12T00:00:00Z`) becomes a plain year. A tag that is present but blank reads as absent, so "no artist" and "an artist named nothing" stay the same fact. An all-zero date means unknown, not the year 0.

Files that are not audio get rows too, listed with their extension and size. That is how a folder's `cover.jpg` shows up, so one export answers both "does this track have a thumbnail" and "does this album have artwork on disk".

Nothing is decoded, so it runs in seconds on any size of library. That is also why there are no bandwidth or integrity columns: those need a full decode and belong to `audit`, which exports the **same folder-relative path**. Run both and join them on that one column:

    $ spektra-cli inventory Music --csv > library.csv
    $ spektra-cli audit Music --csv > verdicts.csv

Give exactly one folder. The path in each row is relative to it, so two folders in one run would let two different files share a path string and collide in that join.

A file that cannot be read is a row carrying the reason rather than a missing row, since a damaged file reading as absent is the one failure worth never having. That covers two different breakages: a truncated file, which ffprobe refuses outright, and a zero-byte one, which it does **not** (it exits cleanly and reports a stream of 0 Hz and 0 channels, which would otherwise pass as a real track). An unreadable folder is a row too, so a permissions problem cannot read as an empty directory.

Add `--csv` or `--json` for the machine-readable form; the CSV columns are `Path, Name, Ext, SizeBytes, IsAudio, Codec, SampleRateHz, Channels, BitsPerSample, BitrateBps, DurationSeconds, Artist, AlbumArtist, Album, Title, Track, TrackTotal, Disc, DiscTotal, Year, Genre, HasEmbeddedArt, ArtFormat, ArtWidth, ArtHeight, Error` (camelCase keys in JSON), depth-first in display order.

**Exit codes:** `0` listed, `2` usage error (no folder, more than one, or not an existing directory). Unlike `audit`, findings never change the exit code: an inventory makes no judgement, so broken files are reported in their rows rather than in the exit status.

## loudness: LUFS, true peak, dynamics

    $ spektra-cli loudness master.flac
    master.flac
      -9.8 LUFS integrated, LRA 4.2 LU, true peak -0.1 dBTP, crest 9.6 dB.

## diff: are two files the same recording?

Aligns the files automatically (cross-correlation, like the desktop app's Auto button), runs a spectral diff and a time-domain null test over their overlapping span, and turns the result into a SAME / DIFFERS verdict:

    $ spektra-cli diff track.wav track-copy.wav
    A: track.wav - PCM_S16LE · 44.1 kHz · 16-bit · 2 ch · 0:03 · 1411 kbps
    B: track-copy.wav - PCM_S16LE · 44.1 kHz · 16-bit · 2 ch · 0:03 · 1411 kbps
    Aligned +0 ms (confidence 1.00) · overlap 0:03
    Spectral: mean |Δ| 0.0 dB · RMS 0.0 dB · max 0.0 dB · 100% within tolerance
    Null:     Perfect null: identical samples over this span.
    SAME      perfect null (identical samples)

    $ spektra-cli diff track.wav track-128k.mp3
    A: track.wav - PCM_S16LE · 44.1 kHz · 16-bit · 2 ch · 0:03 · 1411 kbps
    B: track-128k.mp3 - MP3 · 44.1 kHz · 2 ch · 0:03 · 128 kbps
    Aligned +0 ms (confidence 1.00) · overlap 0:03
    Spectral: mean |Δ| 1.6 dB · RMS 8.3 dB · max 113.6 dB · 91% within tolerance
    Null:     Residual -9.4 dB RMS (6.0 dB below signal), peak 0.0 dB.
    DIFFERS   null depth 6.0 dB < threshold 40.0 dB

- **SAME** means the null depth (how far the A minus B residual sits below the signal) reaches the threshold, 40 dB by default; tune it with `--threshold-db <N>`. Exit code `0` for SAME, `1` for DIFFERS.
- Alignment is automatic; pin an exact offset instead with `--offset <ms>` (positive = B's content is later than A's, the same convention as the desktop app's Align box). A warning is printed when the alignment confidence is low, and a note when the files drift apart over time.
- When the two files have different sample rates, the Spectral numbers cover the higher-rate file's whole range, so content only that file can hold counts as a difference. The null test, which decides SAME or DIFFERS, compares the range both files have.
- `--json` / `--csv` emit one row: `FileA, FileB, OffsetMs, AlignConfidence, DriftMs, OverlapSeconds, MeanAbsDb, RmsDb, MaxAbsDb, WithinTolerancePct, ResidualRmsDb, ResidualPeakDb, NullDepthDb, ThresholdDb, Same` (camelCase keys in JSON).

```
# gate a release: the remaster must be transparent against the approved master
spektra-cli diff approved.flac remaster.flac --threshold-db 60 || exit 1
```

## image: spectrogram PNG without a window

    $ spektra-cli image rip.flac
    Wrote rip.png (2048x1025)

Renders the whole file's spectrogram headlessly: one pixel per analysis cell, low frequencies at the bottom, colormapped exactly like the desktop app. The image is the raw spectrogram (no axes or labels), sized width x (fft/2 + 1).

- `-o <out.png>` sets the output. Without it the PNG goes beside the input, named like it with `.png`, and `image` never replaces a file it was not given: if `rip.png` is already there it writes nothing and exits `2` with `spektra-cli: 'rip.png' already exists; pass -o <out.png> to write somewhere else, or -o with that same path to replace it.` With `-o` a file of that name is replaced on purpose, except the input itself (compared by path); `-o` naming the input, or a blank `-o`, exits `2` too.
- `--palette magma|viridis|inferno|grayscale|plasma|cividis|turbo|monogreen|monoamber` or the name of a custom palette (below); defaults to the palette saved in the app's settings (Turbo out of the box).
- `--gamma <g>` - the level curve the app calls Tightness (default: your app setting): above 1 keeps quiet detail darker so peaks read tighter, below 1 blooms.
- `--floor <dB>` (default -120), `--fft <size>` (default 2048), `--channel <n>` (1-based; default mixdown), `--columns <n>` (width budget, default 2048; long files are peak-hold merged to fit, so any length stays whole-file).

### Custom palettes

Drop JSON files in `%APPDATA%\Spektra\palettes` (per-user, always writable; on Linux and macOS, a `palettes` folder beside the audit cache) or in a `palettes` folder next to the executable (portable installs, shipped presets) and both the desktop app (Preferences) and `--palette <name>` pick them up; on a name collision the user folder wins. Anchors are either hex colors spread evenly across the display range:

    { "name": "Nightfall", "anchors": ["#000000", "#3D2E6B", "#F5B7A5"] }

or stops that pin a color to a position (`at`, 0..1 of the display range) or to an absolute level (`db`), one form per file:

    { "name": "Pinned", "anchors": [
        { "color": "#000000", "db": -120 },
        { "color": "#00AAFF", "db": -40 },
        { "color": "#FFFFFF", "db": 0 } ] }

`db` stops stay glued to their level when the display floor changes. Invalid files are skipped (the app lists them in the status bar when Preferences opens); a name that collides with a built-in is ignored.

## Machine-readable reports

Add `--json` or `--csv` to any command except `image`:

    spektra-cli scan Music --csv > library.csv
    spektra-cli audit Music --json | jq '.[] | select(.bandwidth != "Lossless")'

The columns are stable, ordered rows; the same schema the desktop app writes from **File → Export Report…**. CSV headers are PascalCase (`File, Codec, SampleRateHz, …`) and JSON keys are the same names in camelCase (`file, codec, sampleRateHz, …`, as in the `jq` filter above); the column lists in this guide use the CSV spelling.

## Scripting examples

    # fail a CI step if a release folder contains transcodes or upsamples
    spektra-cli scan release-audio || exit 1

    # find every problem file in a library, 4 workers
    spektra-cli audit Music -j 4 --csv > audit.csv

    # verify a purchase really is lossless before archiving it
    spektra-cli report "purchase.flac" && cp "purchase.flac" archive/

    # is the "remaster" the same recording as my old rip? (exit 0 = effectively identical)
    spektra-cli diff my-rip.flac remaster.flac

    # spectrogram PNG next to every file in an album folder (a re-run skips the PNGs already there: image exits 2 for each and the loop carries on)
    for f in Album/*.flac; do spektra-cli image "$f"; done

## Use with Claude Code

The `spektra-cli` plugin teaches Claude Code to use this tool for you: which command answers which question, how to read the verdicts and exit codes, and never to move, rename or delete a file on Spektra's say-so without asking you first. Add this repository as a plugin marketplace and install the plugin from inside Claude Code:

    /plugin marketplace add rarepops/Spektra
    /plugin install spektra-cli@spektra

The plugin does not install the CLI or ffmpeg; install those as described above. Auto-update is off by default for third-party marketplaces, so a new plugin version reaches you only when you update. Inside Claude Code, run `/plugin marketplace update spektra`, then open `spektra-cli` on the Installed tab of `/plugin` and choose Update now. In a terminal, run `claude plugin marketplace update spektra`, then `claude plugin update spektra-cli@spektra`. Either way, restart Claude Code (or run `/reload-plugins`) to load the new version. To skip all this, turn on auto-update for the `spektra` marketplace in `/plugin` (Marketplaces tab: select it, then Enable auto-update).
