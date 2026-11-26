<#
.SYNOPSIS
Captures the README screenshots from a running Spektra.

.DESCRIPTION
Drives the app into each state and photographs its window. Every state is
reachable straight from the command line, because LaunchArgs already understands
--dupes, --diff, --manifest and --compare; no input is synthesised at all. The folder
audit needs only a warm cache, since a folder tab renders the verdicts it
already knows the moment it opens.

Capture is PrintWindow with PW_RENDERFULLCONTENT. The plain flag returns a black
rectangle for an Avalonia window (verified), so the flag is not optional.

Nothing here touches anyone's own Spektra. Every launch runs with USERPROFILE,
APPDATA and LOCALAPPDATA pointed into one throwaway profile (-Profile), so the
real settings, Recent list and audit cache are never read or written. The run
refuses to start while any Spektra is running, because a running instance takes
over a new launch's command line, isolated or not, and would open the demo in
its own window. It closes only the processes it started.

Run tools/make-demo-library.ps1 first, and check the shots afterwards: nothing
here can tell a half-rendered window from a finished one.

.PARAMETER Library
The demo library root, matching make-demo-library.ps1's -OutRoot plus \Music.

.PARAMETER Exe
The spektra.exe to photograph. Defaults to the installed one.

.PARAMETER OutDir
Where the PNGs go. Defaults to the repo's assets folder.

.PARAMETER DiffPair
The two folders for the folder-diff shot. Defaults to the "Diff Demo" pair
make-demo-library.ps1 writes beside the library.

.PARAMETER Profile
The throwaway profile every shot of this run shares: created when missing, and
refused when it already holds files or sits inside the repository. Defaults to
a new folder in the temp directory. One profile for the whole run, because the
folder-audit shot reads the audit cache the warm-up fills. It is left behind
for inspection.

.PARAMETER Shots
Which shots to take, named by their file name without the "shot-" prefix and
the extension. Defaults to all of them. Regenerating one stale shot is the
usual reason to run this, and taking them all rewrites about 3 MB of PNG that
nobody asked to change: a re-encode differs in bytes even where it matches in
pixels, so the repo carries the churn either way.
#>
[CmdletBinding()]
param(
  [string]$Library = "D:\SpektraDemo\Spektra Demo Library",
  [string]$Exe     = "C:\Program Files\Spektra\spektra.exe",
  [string]$OutDir,
  [string[]]$DiffPair,
  [string]$Profile,
  [ValidateSet("spectrogram", "folder-audit", "duplicates", "compare", "folder-diff", "imposters")]
  [string[]]$Shots = @("spectrogram", "folder-audit", "duplicates", "compare", "folder-diff", "imposters")
)

$ErrorActionPreference = "Stop"

# The assets default cannot live in the param block. Under [CmdletBinding()]
# the binder evaluates parameter defaults before $PSScriptRoot is populated, so
# invoking this with `powershell -File` died on an empty path, while the same
# script run from a PowerShell prompt worked. Both were verified, as was
# $PSScriptRoot being fine here in the body. It only bites a non-interactive
# caller, which is exactly the one that cannot see the error and retry by hand.
if (-not $OutDir) { $OutDir = (Join-Path $PSScriptRoot "..\assets") }
# Derived from the library so a different -Library keeps its own pair, and in
# the body for the same reason $OutDir is: see the note above.
if (-not $DiffPair) {
  $diffRoot = Join-Path (Split-Path $Library -Parent) "Diff Demo"
  $DiffPair = @((Join-Path $diffRoot "Album [FLAC]"), (Join-Path $diffRoot "Album [MP3]"))
}

if (-not $Profile) { $Profile = Join-Path ([System.IO.Path]::GetTempPath()) "spektra-capture-$(Get-Date -Format yyyyMMdd-HHmmss)" }
$Profile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Profile).TrimEnd('\')

if (-not (Test-Path $Exe))     { throw "spektra.exe not found at $Exe" }
if (-not (Test-Path $Library)) { throw "demo library not found at $Library (run make-demo-library.ps1)" }
# A reused profile restores the last run's windows, tabs and cache, so the shots
# would no longer show what these command lines open. Inside the checkout it
# would fill the working tree with settings and a GPU shader cache.
if ((Test-Path -LiteralPath $Profile) -and (Get-ChildItem -LiteralPath $Profile -Recurse -Force -File | Select-Object -First 1)) {
  throw "-Profile already holds files; give each run a fresh folder: $Profile"
}
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")).Path.TrimEnd('\')
if (($Profile + '\').StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase)) {
  throw "-Profile must be outside the repository: $Profile"
}
# The throwaway profile cannot see an ffmpeg downloaded into the real one.
$exeDir = Split-Path -Parent $Exe
$besideExe = (Test-Path (Join-Path $exeDir "ffmpeg.exe")) -and (Test-Path (Join-Path $exeDir "ffprobe.exe"))
$onPath = (Get-Command ffmpeg -CommandType Application -ErrorAction SilentlyContinue) -and (Get-Command ffprobe -CommandType Application -ErrorAction SilentlyContinue)
if (-not ($besideExe -or $onPath)) {
  throw "ffmpeg and ffprobe must be next to the exe or on PATH: the throwaway profile has no downloaded copy."
}
New-Item -ItemType Directory -Force $OutDir | Out-Null
# The known folders come back empty unless they exist, so they are made first.
$settingsDir = Join-Path $Profile "AppData\Roaming\Spektra"
New-Item -ItemType Directory -Force $settingsDir, (Join-Path $Profile "AppData\Local") | Out-Null

# Stage a layout sized for the capture window as the profile's settings.
#
# Spektra persists folder-tab column widths and the tree split, and its
# defaults are sized for no window in particular: the first attempt here, run in
# someone's own profile, restored a File column 1389 px wide needing 2556 px of
# layout, and the screenshot showed that column and nothing else, every verdict
# off to the right.
#
# Every shot of the run reads this one file. The app harvests its layout only
# when a window closes, and every shot ends in Kill(), so no shot writes its
# window state back for the next one to restore.

# These are LOGICAL units, not pixels, and the difference matters: this script
# is DPI-aware so it sizes the window in physical pixels, while the app lays out
# in logical units. On a 150% display a 1440-pixel window is only 960 units
# wide, so an earlier 340-unit tree came back 510 pixels and every column
# overflowed. Budget is therefore ~950, not ~1424.
#
# At 1920x1000 physical on a 150% display that is 1280x667 logical, so the
# budget is ~1265. 250 + 998 = 1248. The extra width over the old 1600 is what
# lets the tree show whole album names and Integrity spell "Corrupt" rather than
# "Corrup", on the one row that column exists to show. Each narrow column is
# sized by its HEADER, not its values: "Dropouts" needs far more room than the 0
# underneath it, and a header abbreviated to "D" is worse than a wider column.
# File is 310 against a longest relative path of 41 characters.
#
# The Imposter Buster window is captured 2120 wide, about 1373 units of grid.
# Grade is sized for the longest grade, "Same by fingerprint, but the openings
# don't line up: ...", which draws about 619 units, and Quality for "full-band
# lossless (flac)", about 149; each cell adds 24 of margin. Song fits "Bit Depth -
# Meridian", the longest demo song, and Folder and Length their headers, which
# keep about 35 units clear on the right. Note gets what is left, enough for its
# header but not the roughly 300 its text needs: the grades come first. Verdict,
# File and Size keep their defaults, past the right edge. The star column has no
# entry: it sizes itself.
$captureLayout = @{
  folderTreeWidth = 250
  folderColumnWidths = @{
    "File" = 310; "Bandwidth" = 96; "Cutoff kHz" = 98; "Codec" = 76
    "kbps" = 62; "Hz" = 56; "Length" = 72; "Errors" = 64
    "Dropouts" = 76; "Integrity" = 88
  }
  imposterColumnWidths = @{
    "Song" = 160; "Folder" = 80; "Grade" = 646; "Match" = 90
    "Note" = 78; "Length" = 82; "Quality" = 180
  }
}

# WriteAllText, not Set-Content -Encoding utf8: PowerShell 5.1 writes a BOM,
# System.Text.Json rejects it, and SettingsStore.Load swallows the exception and
# returns defaults. The staged layout then silently does nothing.
[System.IO.File]::WriteAllText((Join-Path $settingsDir "settings.json"), ($captureLayout | ConvertTo-Json -Depth 4))
Write-Host "Capturing in the throwaway profile $Profile" -ForegroundColor DarkGray

# Every Spektra this run started, so the cleanup closes those and nothing else.
$started = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
$exeName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)

try {

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public class SpektraCap {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

  private delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr p);
  [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

  /// Visible top-level windows of one process, as "handle|title". A Spektra
  /// process owns several (main plus Duplicate Detective plus Folder Manifest),
  /// and Process.MainWindowHandle only ever reports the first.
  public static string[] WindowsOf(int pid) {
    var found = new List<string>();
    EnumWindows((h, p) => {
      int owner; GetWindowThreadProcessId(h, out owner);
      if (owner != pid || !IsWindowVisible(h)) return true;
      var sb = new StringBuilder(512);
      GetWindowText(h, sb, sb.Capacity);
      if (sb.Length > 0) found.Add(h.ToInt64() + "|" + sb.ToString());
      return true;
    }, IntPtr.Zero);
    return found.ToArray();
  }
}
"@

# Without this the window is measured in virtual pixels on a scaled display and
# the capture comes out cropped.
[SpektraCap]::SetProcessDPIAware() | Out-Null

# Wide, the shape a desktop app is actually used at. Widened rather than
# shortened: at 900 tall two of the thirteen audit rows fall out of frame,
# while 1080 leaves a band of empty grid under the last one.
$WIDTH = 1920; $HEIGHT = 1000

function Test-Wanted { param([string]$Name) $Shots -contains $Name }

# Kill, not a close message: a window that closes normally saves its layout into
# the profile, and the next shot would restore it. Only this run's processes.
function Stop-Started {
  foreach ($p in $script:started) {
    if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit(5000) | Out-Null }
  }
  $script:started.Clear()
  Start-Sleep -Milliseconds 400
}

function Start-Shot {
  param([string[]]$SpektraArgs, [int]$SettleSeconds = 6)
  Stop-Started
  # A running instance takes over a new launch's command line whatever its
  # environment (the handoff is keyed by the Windows user), so the demo would
  # open in that window and its profile. With this run's own processes gone,
  # anything still running belongs to someone else, and is left alone.
  $running = @(Get-Process -Name "spektra", $exeName -ErrorAction SilentlyContinue)
  if ($running.Count -gt 0) { throw "Spektra is running (PID $($running[0].Id)). Close it first; this script never closes a Spektra it did not start." }
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = $Exe
  $psi.Arguments = $SpektraArgs -join " "
  $psi.UseShellExecute = $false
  $psi.WorkingDirectory = $Profile
  # All three: any one of them alone can still resolve to the real profile.
  $psi.EnvironmentVariables["USERPROFILE"] = $Profile
  $psi.EnvironmentVariables["APPDATA"] = "$Profile\AppData\Roaming"
  $psi.EnvironmentVariables["LOCALAPPDATA"] = "$Profile\AppData\Local"
  $p = [System.Diagnostics.Process]::Start($psi)
  $script:started.Add($p)
  $h = [IntPtr]::Zero
  for ($i = 0; $i -lt 80; $i++) {
    Start-Sleep -Milliseconds 500
    $p.Refresh()
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $h = $p.MainWindowHandle; break }
  }
  if ($h -eq [IntPtr]::Zero) { $p.Kill(); throw "no window after 40s: $($SpektraArgs -join ' ')" }
  # No focus step: PrintWindow draws a window whether or not it is in front, and
  # shots taken with the window forced to the foreground matched shots taken
  # without it pixel for pixel, so nothing pulls Spektra over whatever else is open.
  # Only the title bar can differ between runs: Windows draws it active or
  # inactive by whether it let the new window take the foreground, which depends
  # on what else is in use at the time. Check it with the rest of the shot.
  [SpektraCap]::SetWindowPos($h, [IntPtr]::Zero, 60, 40, $WIDTH, $HEIGHT, 0x0040) | Out-Null
  Start-Sleep -Seconds $SettleSeconds
  @{ Proc = $p; Handle = $h }
}

# Duplicate Detective and Imposter Buster are each a SECOND top-level window of
# the same process, and Process.MainWindowHandle only ever reports the first.
# Sizing happens here too, so every shot of a tool window agrees on the framing.
function Get-ToolWindow {
  param($Proc, [string]$Title, [int]$Width = $WIDTH)
  foreach ($w in [SpektraCap]::WindowsOf($Proc.Id)) {
    $parts = $w.Split("|", 2)
    Write-Host "    window: $($parts[1])"
    if ($parts[1] -like "*$Title*") {
      $h = [IntPtr][int64]$parts[0]
      [SpektraCap]::SetWindowPos($h, [IntPtr]::Zero, 60, 40, $Width, $HEIGHT, 0x0040) | Out-Null
      Start-Sleep -Seconds 3
      return $h
    }
  }
  throw "$Title window not found"
}

function Save-Shot {
  param([IntPtr]$Handle, [string]$Name)
  $r = New-Object SpektraCap+RECT
  [SpektraCap]::GetWindowRect($Handle, [ref]$r) | Out-Null
  $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
  $bmp = New-Object System.Drawing.Bitmap($w, $h)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  # 2 = PW_RENDERFULLCONTENT. Flag 0 yields solid black here.
  $ok = [SpektraCap]::PrintWindow($Handle, $hdc, 2)
  $g.ReleaseHdc($hdc); $g.Dispose()
  if (-not $ok) { $bmp.Dispose(); throw "PrintWindow failed for $Name" }

  # Cheap sanity check: a failed composited capture is uniformly black, which is
  # otherwise indistinguishable from a legitimately dark spectrogram until
  # someone opens the file.
  $lit = 0; $step = 9
  for ($y = 0; $y -lt $h; $y += $step) {
    for ($x = 0; $x -lt $w; $x += $step) {
      $c = $bmp.GetPixel($x, $y)
      if ($c.R -gt 24 -or $c.G -gt 24 -or $c.B -gt 24) { $lit++ }
    }
  }
  $pct = [math]::Round(100 * $lit / ([math]::Ceiling($h / $step) * [math]::Ceiling($w / $step)), 1)

  $path = Join-Path $OutDir $Name
  $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  if ($pct -lt 2) { Write-Warning "$Name is $pct% non-black; PrintWindow probably failed" }
  Write-Host ("  {0,-30} {1}x{2}  {3}% lit" -f $Name, $w, $h, $pct)
}

$flac    = Join-Path $Library "Spectral Suite [FLAC]"
$mp3     = Join-Path $Library "Spectral Suite [MP3]"
$hero    = Join-Path $flac "03 - Nightfall.flac"
$cmpA    = Join-Path $flac "01 - Ascent.flac"
$cmpB    = Join-Path $mp3  "01 - Ascent.mp3"

# Warm the audit cache before anything is photographed. Only the folder audit
# reads it; every other shot renders what it works out for itself, so a subset
# that leaves that shot out skips this minute entirely. The folder tab shows
# verdicts it already knows and analyses nothing by itself, so with a cold cache
# its grid comes out empty. A Duplicate Detective scan writes bandwidth and
# integrity results into the same store, so this one throwaway pass is enough.
# The store is the throwaway profile's, which is why every shot of a run shares
# one profile. Since 0.20.0 the MSI installs spektra-cli beside the app, and it
# opens the same cache (AuditCache.TryOpen with no path, in both), so a headless
# warm-up in the same profile is possible; this stays on the GUI so a capture
# needs one binary, not two that have to agree.
if (Test-Wanted "folder-audit") {
  Write-Host "Warming the audit cache..." -ForegroundColor Cyan
  $warm = Start-Shot -SpektraArgs @("--dupes", "`"$Library`"") -SettleSeconds 50
  Stop-Started
}

Write-Host "Capturing..." -ForegroundColor Cyan

# 1. Hero. The transcode rather than a clean file: a "Lossless" banner
#    demonstrates nothing, while this one names the problem and the spectrogram
#    behind it shows the very wall the banner is describing.
if (Test-Wanted "spectrogram") {
  $s = Start-Shot -SpektraArgs @("`"$hero`"") -SettleSeconds 12
  Save-Shot -Handle $s.Handle -Name "shot-spectrogram.png"
}

# 2. Folder audit. No input needed: a folder tab fills its grid from the audit
#    cache on open, which the warm-up above populated. This replaced an attempt
#    to drive the Analyze menu with synthesised keystrokes, which never worked;
#    Alt+A did not reach the menu at all (it landed in the FFT box, which
#    quietly changed the FFT size), and the shots that looked correct were
#    reading a cache warmed earlier by hand. Renaming the library invalidated
#    those cache entries and exposed it as an empty grid.
if (Test-Wanted "folder-audit") {
  $s = Start-Shot -SpektraArgs @("`"$Library`"") -SettleSeconds 14
  Save-Shot -Handle $s.Handle -Name "shot-folder-audit.png"
}

# 3. Duplicate Detective. EnsureDupesWindow(root) scans immediately, so the only
#    wait is the scan itself.
if (Test-Wanted "duplicates") {
  $s = Start-Shot -SpektraArgs @("--dupes", "`"$Library`"") -SettleSeconds 45
  Save-Shot -Handle (Get-ToolWindow $s.Proc "Duplicate Detective") -Name "shot-duplicates.png"
}

# 4. Folder diff. Both scan roots AND the Only differences toggle ride in on
#    --diff. Until that switch existed this was the one state the "nothing is
#    synthesised" rule could not reach, because --dupes carries exactly one
#    root and a diff draws a column per root, which is why the README had no
#    picture of a feature it describes in full.
if (Test-Wanted "folder-diff") {
  $s = Start-Shot -SpektraArgs @("--diff", "`"$($DiffPair[0])`"", "`"$($DiffPair[1])`"") -SettleSeconds 40
  Save-Shot -Handle (Get-ToolWindow $s.Proc "Duplicate Detective") -Name "shot-folder-diff.png"
}

# 5. Compare. Fully described by the command line: align and mode both ride in.
if (Test-Wanted "compare") {
  $s = Start-Shot -SpektraArgs @("--compare", "`"$cmpA`"", "`"$cmpB`"", "--auto", "--mode", "diff") -SettleSeconds 20
  Save-Shot -Handle $s.Handle -Name "shot-compare.png"
}

# 6. Imposter Buster. --imposters makes its first folder the reference and the
#    rest the folders to check, and starts the scan, so the wait is the scan
#    and the alignments it runs. Wider than the rest, because the grades are
#    what this shot shows and the longest is 95 characters: at 1920 the grid
#    could not hold every grade, the match and the quality whole. 2120 can, and
#    keeps the README's scale near the other shots'. The note gets what is left.
if (Test-Wanted "imposters") {
  $impRoot = Join-Path (Split-Path $Library -Parent) "Imposter Demo"
  $impArgs = @("--imposters") + (@("Rips", "Old", "New") | ForEach-Object { "`"$(Join-Path $impRoot $_)`"" })
  $s = Start-Shot -SpektraArgs $impArgs -SettleSeconds 40
  Save-Shot -Handle (Get-ToolWindow $s.Proc "Imposter Buster" -Width 2120) -Name "shot-imposters.png"
}

Stop-Started
Write-Host ""
Write-Host "Wrote $($Shots.Count) PNG(s) to $OutDir" -ForegroundColor Green
Write-Host "Now open them: check each is fully drawn and shows no username in any path." -ForegroundColor Yellow

}
finally {
  Stop-Started
}
