## VekzyTweaks 4.0.0

Download **VekzyTweaks.exe** below, right-click it and choose **Run as administrator**.

### It's a console app now
No more window. You answer a few questions (which tweak set, restore point, temp clean-up, startup apps, RAM) and it runs everything by itself. `--yes` skips the questions and uses the defaults.

### New: RAM cleaner
Clears working sets, the system file cache, modified pages, the standby list, combined pages and the registry cache, then shows how much came back. Run it from the menu or with `VekzyTweaks.exe --clean-ram`. There's also an optional background task that cleans every 5 minutes when memory gets low.

### Also
- `--undo` puts back everything it changed
- `--list` prints every tweak, what it does and which preset runs it
- About 400 KB, still no installer

### Check your download
Compare `VekzyTweaks.exe.sha256` with `Get-FileHash VekzyTweaks.exe` in PowerShell.

Windows SmartScreen may warn because the exe isn't code-signed yet. Click **More info**, then **Run anyway**.
