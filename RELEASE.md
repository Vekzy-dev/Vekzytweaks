## VekzyTweaks 4.0.0

Download **VekzyTweaks.exe** below, right-click it and choose **Run as administrator**.

### It's a console app now
No more window. Pick **Run everything** and it does the whole lot without a single question until the restart prompt, or pick **Optimize** and answer a few questions first.

### Fewer processes
New Lean mode option, extra process cuts (Google Update, Adobe updater, Office telemetry, cross-device resume and more) and a before/after process count at the end.

### New: RAM cleaner
Clears working sets, the system file cache, modified pages, the standby list, combined pages and the registry cache, then shows how much came back. Run it from the menu or with `VekzyTweaks.exe --clean-ram`. There's also an optional background task that cleans every 5 minutes when memory gets low.

### Also
- `--all` runs everything, `--undo` puts back everything it changed
- Works on Windows 10 and 11, and fixes old Windows 10 consoles stuck on the raster font
- `--list` prints every tweak, what it does and which preset runs it
- About 400 KB, still no installer

### Check your download
Compare `VekzyTweaks.exe.sha256` with `Get-FileHash VekzyTweaks.exe` in PowerShell.

Windows SmartScreen may warn because the exe isn't code-signed yet. Click **More info**, then **Run anyway**.
