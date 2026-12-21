# Privacy policy

Spektra collects nothing and sends nothing about you or your files: no telemetry, no analytics, no crash reporting, no accounts and no tracking.

Last updated: 2026-12-22

This covers the desktop app, the command-line tool (`spektra-cli`), its npm package and the optional Claude Code plugin. The desktop app connects to the internet in exactly three cases, each only when you ask for it or switch it on, and the command-line tool never connects at all.

## What leaves your computer

- **Update check.** When: you choose **Help → Check for Updates**, or, only if you turned on **Check for updates on startup** in Preferences (off by default, and only your own choice turns it on), at most once a day when Spektra starts. Goes to: GitHub's API, for this repository's latest release (`https://api.github.com/repos/rarepops/Spektra/releases/latest`). Sends: one HTTPS request whose User-Agent (the name a program gives the server) is the fixed text `Spektra-update-check`, with no version number, no identifier and nothing about your files. Updates are notify-only: Spektra tells you when a newer release exists and never installs one by itself.
- **Update download.** When: you click **Download** on an update. Goes to: this repository's GitHub release, for the release file that fits your machine and the release's checksum list (`SHA256SUMS.txt`); Spektra refuses any link that is not one of this repository's release files on github.com. GitHub may hand the download to its own file servers to deliver it. Sends: only the download requests, with the User-Agent `Spektra-update-download`. The file is saved to your Downloads folder and checked against the checksum list.
- **ffmpeg download.** When: you click **Download ffmpeg**, a button Spektra offers only when it cannot find ffmpeg. Goes to: gyan.dev, a third-party site that publishes ffmpeg builds (`https://www.gyan.dev/ffmpeg/builds/`). Sends: only the request, with no identifying header of its own.

Like any internet request, these show your IP address to the server they reach (GitHub, or gyan.dev), which handles it under its own terms. Spektra makes no other connection.

## What stays on your computer

On Windows, Spektra keeps its settings, palettes, cache, downloaded ffmpeg and crash log in two folders, and none of it is sent anywhere.

`%APPDATA%\Spektra` holds:

- Your settings: preferences, window layout, recent files, the folders and tabs Spektra can reopen, and when it last checked for updates.
- Your custom palettes, and a `keybindings.json` if you wrote one (Spektra only reads it).
- The analysis cache, `audit-cache.db`. For the files you have analyzed or scanned it holds the path, size and modification time, the analysis results, an acoustic fingerprint with the artist and title from the file's tags, and, since 0.27.0, the Spotify track ID and ISRC read from its tags (Imposter Buster uses them). It only speeds things up, and the command-line tool shares it.

`%LOCALAPPDATA%\Spektra` holds:

- `ffmpeg`: the ffmpeg you downloaded, if you did.
- `crash.log`: if the app crashes, an entry with the time, the Spektra and Windows versions and the error details, which can include a file name. Nothing uploads it.

Installing ffmpeg through Spektra also leaves its download (`spektra-ffmpeg.zip`) and an unpacked copy (`spektra-ffmpeg-extract`) in your temp folder (`%TEMP%`); both hold only ffmpeg.

Exports (CSV, JSON, HTML reports, playlists, images) go only where you save them. Opening a file, playing it, revealing it in Explorer and the links in the About window are handed to Windows or your browser, and Spektra sends nothing itself. Spektra only reads your audio files: it never renames, moves, deletes or rewrites them (see [Accuracy, and your files](README.md#accuracy-and-your-files)).

## The command-line tool and npm

`spektra-cli` makes no network connection at all: it has no update check and no downloader. It never downloads ffmpeg and uses one already on your computer: one beside it, the one the desktop app downloaded, or one on your `PATH`. Its reports go to your terminal, or wherever you send them. It shares the analysis cache with the app, kept in `%APPDATA%\Spektra` on Windows, `~/.config/Spektra` on Linux and `~/Library/Application Support/Spektra` on macOS.

The npm package (`spektra-cli`) runs no install script, and its launcher makes no network request: it only starts the binary for your platform. npm itself downloads the package from the npm registry when you install it, which is npm's business.

## The Claude Code plugin

The optional `spektra-cli` plugin for Claude Code only teaches Claude Code how to run `spektra-cli` and read its results: it is written instructions, not code. When you use it, what `spektra-cli` prints (file names, paths, verdicts) becomes part of your Claude Code conversation, which Claude Code handles under its own terms. Spektra itself sends nothing.

## Removing your data

- The Windows uninstaller always removes the downloaded ffmpeg.
- It removes your settings, palettes and analysis cache (the whole `%APPDATA%\Spektra` folder) only if you tick **Also remove settings, palettes, and the analysis cache** while uninstalling. Both removals are for the Windows account that runs the uninstall.
- Anything it leaves, such as the crash log, you can remove by hand: close Spektra and delete `%APPDATA%\Spektra` and `%LOCALAPPDATA%\Spektra` (on Linux `~/.config/Spektra`, on macOS `~/Library/Application Support/Spektra`). The portable zip and the npm package leave these folders in place when you remove them, so that is how to clear their data too.
- The uninstaller does not remove the leftovers of installing ffmpeg in your temp folder (`spektra-ffmpeg.zip` and `spektra-ffmpeg-extract` in `%TEMP%`): you can delete them by hand.
- Before 0.27.3 the command-line tool on Linux, when `~/.config` did not exist, put its cache in a `Spektra` folder inside whatever folder it was run from. Such a folder holds only that cache, and you can delete it.
- The analysis cache is safe to delete at any time: Spektra just analyzes your files again.

## GDPR

In plain terms, for anyone who asks about the General Data Protection Regulation (GDPR):

- **Nothing is sent to the developer.** Neither the app nor the command-line tool sends anything to the developer, so the developer receives no personal data through Spektra and is not holding anything about you: there is nothing to request access to, correct, export or erase from the developer.
- **What the developer can see.** About how Spektra is used, only aggregate counts (for example, how many times a release on GitHub or the npm package was downloaded), which identify no one.
- **What Spektra keeps stays with you.** It stays on your device and under your control: you can read it, copy it and delete it yourself (see [Removing your data](#removing-your-data)).
- **Where personal data can reach.** The only places personal data such as your IP address can reach are the services you choose to use with Spektra: GitHub (the update check and update downloads), gyan.dev (the ffmpeg download), npm's registry (when you install the npm package) and, if you use the plugin, Claude Code. The desktop app connects only when you ask for it with a click or switch on the startup check, and the command-line tool never connects.
- **Their terms.** Each acts under its own privacy terms, and a request about data they hold goes to them: see [GitHub's privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement) and, for Claude Code, [Anthropic's privacy policy](https://www.anthropic.com/legal/privacy).
- **Your authority.** You can always contact your data protection authority.
- **Questions.** Privacy questions go to the public issue tracker, as under [Contact](#contact).

## Changes to this policy

This policy lives in the repository next to the code it describes and changes with it. The date at the top says when it last changed, and the git history of `PRIVACY.md` shows every earlier version.

## Contact

Questions about this policy go to the [issue tracker](https://github.com/rarepops/Spektra/issues). Issues are public, so leave out file names and anything private.
