# VekzyTweaks

A Windows 10 / 11 tuner with a proper app around it. Every tweak is a switch: flip it on, flip it off, and the old value goes back exactly how it was.

```
build.bat             ->  VekzyTweaks.exe
tests\run-tests.bat   ->  headless checks (read-only, applies nothing)
```

Run the exe as administrator (the manifest asks for it, so Windows shows the UAC prompt).

---

## What happens when you open it

1. **The intro.** The ASCII flower from `bloom3d.py` opens up, breathes, and the wind blows it apart. Then *VekzyTweaks* glitches in where the flower was. Click or press any key to skip, or turn it off in *Backup & revert*. `--no-intro` skips it too.
2. **The app.** It starts by checking which tweaks are already on, so the switches show your real system state and not some guess.

## Pages

| Page | What it's for |
|---|---|
| **Dashboard** | Your hardware, live CPU/RAM graph, boot time, free space. *Full send* turns on every recommended tweak in one go. |
| **Run tweaks** | **Run all** with one click (presets: *Safe only*, *Recommended*, *Gamer max*, *Everything*), or **pick your own**: tick exactly the tweaks you want, run or undo just those, and save/load your list as a `.vekzy` file to reuse on another PC. |
| **All tweaks** | All ~250 tweaks by category, with search and filters (picks / on / off). Click a row to see what it writes, why it helps, what you give up, and what it doesn't mix with. |
| **AI Tune** | Scans your CPU, GPU and RAM, scores the machine and builds a plan to match. Can lock an NVIDIA core clock at max boost. Lists what only your BIOS can do (XMP etc.) instead of pretending. |
| **Memory** | Live RAM numbers, clear the standby cache, trim working sets, plus all the memory tweaks. |
| **Startup apps** | Everything that launches with Windows. Switching one off *parks* it, so nothing gets deleted. |
| **Storage** | What's eating the system drive, plus quick and deep clean-ups. |
| **Processes** | What's running, grouped and sorted by memory. End anything that isn't part of Windows. *Lean mode* lives here. |
| **Boot time** | Windows' own boot timings and the apps it says slowed boot down. |
| **Backup & revert** | Restore points, *Undo everything*, the data folder, restart Explorer, interface size (100-150%). |

## How "off" works

Before a tweak writes anything, the current value is saved to `%ProgramData%\VekzyTweaks\state.db`. Switching the tweak off writes that saved value back, byte for byte. If the value didn't exist before, it gets deleted again.

Tweaks that aren't just registry values (powercfg settings, scheduled tasks, NIC properties, services) record the old setting the same way. For NIC properties the old value is stored per adapter.

A System Restore point is made automatically before the first change in each session.

The only things that can't be switched back are clean-ups that delete files (Windows.old, component store, Recycle Bin...). Those show a **PERMANENT** badge and ask before running. *Full send* never runs them.

## Badges

- **SAFE**: you won't notice anything except the speed.
- **TRADE-OFF**: a feature stops working. The details pane says which one.
- **AGGRESSIVE**: a real trade, so it asks before turning on.
- **PICK**: recommended. *Full send* turns these on.
- **RESTART**: needs a restart to take effect.
- **LOWERS SECURITY**: switches off Defender, the firewall, UAC, SmartScreen or Windows Update. Never a pick, never in a bulk run unless you tick the box for it.
- **NEW**: added in VekzyTweaks (around 100 of them).

---

## What's new in 3.0

- **Fonts.** Pick the app's font on the Appearance page: Segoe UI, Segoe Variable, Bahnschrift, Cascadia Code, Consolas, Calibri, Trebuchet, Verdana, Arial, Georgia (whichever are installed, each shown in its own font), or *More fonts...* for any installed font. Fonts without a semibold or light weight fall back cleanly.
- **The intro as a picture.** The sidebar can show a real frame of the bloom intro, the ASCII flower fully open, recoloured to your accent (Rose keeps the intro's exact pink and gold). Or the painted flower, or nothing.
- **Clean start.** The app fades in as the intro ends, instead of a window popping up a beat later.
- **Taskbar category** with 21 tweaks. New ones: faster taskbar previews, no recent files in jump lists, never-combine buttons, no badges, seconds on the clock, no show-desktop corner, small icons and no People button (Windows 10), show every tray icon, no "Recently added" in Start. The existing widgets, chat, Task View, search box, Meet Now, News & Interests, search highlights, Aero Peek and taskbar-animation tweaks moved in here too.
- **"Restart Explorer" on the notification.** Taskbar, Explorer and visual changes only show once Explorer reloads; click the notification and it's done.
- More tweaks: stop Edge putting shortcuts on the desktop, no automatic app archiving, and (optional) no automatic maintenance.
- Total: **~267 tweaks** on this PC (the count varies with which optional services are installed).

## Appearance page

Everything about how the app looks, with a live preview that updates as you click. *Apply and restart* reopens the app in the new look; your tweaks aren't touched.

- **Accent colour:** 8 presets (Rose, Violet, Ocean, Mint, Amber, Crimson, Sky, Lime) or **any colour** from the colour wheel. Lighter and darker shades are worked out from it, so a custom colour looks as good as a preset.
- **Background:** Midnight, OLED black, Slate, or Tinted (a hint of your accent in the background).
- **Colourful categories:** each category gets its own colour (Gaming pink, Network cyan, Power yellow, Privacy green...).
- **Glow and artwork:** a soft glow behind page titles, and a large faded flower in the sidebar. The logo flower is painted in your accent colour.
- **Corners:** sharp, rounded or extra round.
- **Font:** any installed font, with a live sample line.
- **Sidebar picture:** the intro's bloom, the painted flower, or none.
- **Interface size:** 100 to 150%.
- **Intro:** play it now, or choose whether it plays at start.

## What's new in 2.2

**Look and feel**
- **Tuning score.** The dashboard opens with a ring showing how many recommended tweaks are on, plus one *Optimize now* button for the rest.
- **"Since you started" card.** The first time the app runs it records how many background services, startup apps and processes your PC has. The dashboard shows today's numbers next to those. Real counts, measured the same way both times.
- **Category icons** on every tweak row and in the category list, so long lists are easy to scan. Aggressive tweaks get a gold icon, security-off ones a red icon.
- **Toast notifications.** Small pop-ups in the bottom-right corner confirm switches, clean batches, freed RAM and restore points. Real problems still get a proper dialog.
- **Accent colours:** Rose (matches the intro), Violet, Ocean, Mint and Amber, on the Backup & revert page, with a *Restart app to apply* button. The intro stays exactly as it is.
- **Keyboard shortcuts:** Ctrl+1 to Ctrl+0 switch pages, Ctrl+F jumps to search, F5 re-checks what's on.
- On small windows the dashboard drops its bottom row instead of squashing everything.

**Bugs fixed**
- **Two copies open at once could wipe saved values.** Each copy saved its own version of `state.db`, and the last save won. Now only one copy runs; opening it again brings the existing window to the front.
- **A crash or power cut during a save could empty `state.db`**, losing every saved original value. Saves now go to a temp file that's swapped in atomically, a `.bak` copy is kept, and the app falls back to it if the main file is ever empty.


**Features**
- **Run tweaks page.** Four one-click presets with live "to turn on / already on" counts, and a tick-list to build your own set. *Everything* asks separately before including security-off tweaks, and then asks again.
- **Save and load your list** as a `.vekzy` text file (one tweak id per line), so you can set up a second PC the same way.
- **Progress bar and a results summary** for every batch: what changed, what was already set, what was skipped and why, what failed.
- **Dark dialogs** everywhere instead of white Windows message boxes.
- **Interface size** setting (100 / 115 / 125 / 150%).
- **Conflict checks.** Turning on a tweak that contradicts one that's already on tells you, and offers to switch the other one off first. Batches drop the clashing one and tell you which.
- **35 more tweaks:** variable refresh rate for every game, USB 3 power saving off (fixes mouse/headset dropouts), no wake timers, Wake-on-LAN off, SMBv1 check, TRIM check, Windows Disk Cleanup (safe categories only), no Start ads/account nags/"finish setting up" screen, typing insights off, PowerShell/.NET telemetry off, faster big folders (no folder-type guessing), no network thumbnails or network crawling, plus quality-of-life ones (dark mode, taskbar left, hide Task View, search icon, show hidden files, no Aero Shake, no snap pop-up), device metadata off, no day-one feature drops, and up to 13 more optional services.

**Bugs fixed**
- **Undo everything could change things the app never touched.** If Windows was already on High Performance, undo switched you to Balanced; if hibernation was already off, undo turned it on. Revert now only touches what VekzyTweaks (or DemonTweaks) actually changed. Switching off a tweak that Windows already had that way now explains that there's nothing to undo.
- **Full send contradicted itself.** It turned on both "Disable hibernation" and "Enable Fast Startup", which needs hibernation. Fast Startup is no longer a pick, and the two are flagged as conflicting.
- **Full send included the 8 GB memory profile** (pagefile, prefetch and hibernation all at once). It's no longer a pick.
- **"Disable SysMain" plus the MMAgent tweaks:** with SysMain off, the memory-compression / pre-launch switches silently failed but showed as on. They now report the real reason, aren't picks any more, and are flagged as conflicting with SysMain off.
- **"Turn off all non-Microsoft" startup** also parked audio, GPU, touchpad and keyboard helpers and antivirus tray apps. Those are now marked **KEEP** and skipped.
- **Broken layout on high-DPI screens.** At 125-150% Windows scaling, text overlapped and got clipped. Every measurement now scales with the display.
- **Restart Explorer** could relaunch the shell with admin rights. It now starts it as a normal user.
- **The status check at startup could be lost**, leaving every switch greyed out. It now starts once the window exists.
- The process list offered an **End** button for VekzyTweaks itself.
- A crash while building the tweak list now shows a proper error instead of a cryptic one.
- Off-screen text in the intro could write outside the frame on unusual layouts.

## What's new compared to DemonTweaks

- A real GUI instead of the console menu, with the intro animation.
- **67 new tweaks**, including:
  - **Gaming:** flip-model for windowed games, MPO off (fixes multi-monitor flicker), no Sticky Keys pop-up, Ink Workspace off.
  - **Network:** don't cache failed DNS lookups, no SMB throttling, Energy Efficient Ethernet off, interrupt moderation / flow control / LSO off (per adapter, each value restored individually).
  - **Power:** PCIe ASPM off and disks never sleep, both only when plugged in (battery is left alone), EPP to performance, and optionally CPU idle states off.
  - **Memory:** app pre-launch off, memory compression off (recommended only at 16 GB and up), page combining off, fewer svchost processes.
  - **Privacy:** telemetry scheduled tasks (the CompatTelRunner CPU spikes), CEIP, app-compat inventory, inking/typing collection, feedback prompts, Edge reporting and more.
  - **Explorer (new category):** classic right-click menu on Windows 11, "End task" on the taskbar, instant hover previews, Quick Access without the slow recent-files scan, no News and Interests.
  - **Boot:** shorter shutdown waits, skip the lock screen, verbose boot status.
  - **Clean-up:** thumbnail cache, GPU shader caches (worth doing after a driver update), Delivery Optimization cache, Recycle Bin.
  - **Updates:** *delay* updates (a week for security, a year for feature updates) as a saner option than switching them off.
  - **Services:** up to 20 more. Each one is only offered if it's actually installed on your PC, so the exact total varies by machine.
- **Fixes:**
  - Expand-string registry writes always went to HKCU, whatever hive the tweak said. They now go to the right one.
  - Reverting a 64-bit (QWORD) value crashed halfway through. It now restores correctly.
  - Store apps (anything under `WindowsApps`) were labelled as part of Windows in the process list.
  - Protected processes no longer show an End button that can only fail.
- Your DemonTweaks history carries over. If `%ProgramData%\DemonTweaks` exists, its saved values and parked startup items are copied across on first launch, so anything you applied there can still be switched off here.

## Left out on purpose

These turn up in every "ultimate FPS guide". They're not in here because on Windows 10/11 they do nothing, or make things worse:

| Tweak | Why it's not here |
|---|---|
| `NonBestEffortLimit=0` ("reserved 20% bandwidth") | Windows doesn't reserve 20% of anything. The QoS limit only applies to apps that ask for QoS. |
| `bcdedit /set numproc` / "use all cores" in msconfig | Windows already uses every core. That box only exists to *limit* cores for debugging. |
| `SecondLevelDataCache` | Only read on CPUs from the 90s. Modern CPUs report their own cache size. |
| `IRQ8Priority` and friends | Not a value the kernel reads on any NT version. |
| `MouseDataQueueSize` / `KeyboardDataQueueSize` | A smaller buffer doesn't make input faster, it just drops input under load. |
| Disabling the pagefile | Some games and drivers crash without one. The fixed-size pagefile tweak gets you the benefit without that. |
| "RAM cleaner" loops | Clearing the standby list every few seconds throws away cache Windows will just reload. The Memory page does it when *you* decide to. |

---

## Build

No SDK, no NuGet, no downloads. It uses the C# compiler that ships with .NET Framework 4.8, which every Windows 10/11 PC already has.

```
build.bat
```

That outputs `VekzyTweaks.exe` (x64, single file, icon and manifest embedded). The compiler is C# 5, so no `$"..."` strings, `?.`, or `=>` members in the code.

`VekzyTweaks.exe --no-intro` skips the animation. `VekzyTweaks.exe --snap <folder>` saves a screenshot of every page and quits (only reads, changes nothing).

## Layout

```
vekzy-tweaks/
  app.manifest            requireAdministrator, DPI aware
  build.bat               csc compile
  assets/                 icon + logo (embedded into the exe)
  src/
    Program.cs            entry point, admin check, DemonTweaks migration
    Gui/
      IntroForm.cs        the bloom3d.py port + title
      MainForm.cs         window, sidebar, the single worker queue
      Pages.cs            every page
      RunPage.cs          presets + pick-your-own
      Dialogs.cs          dark dialogs
      Dashboard.cs        score ring, progress card
      Toast.cs            corner notifications
      Look.cs             appearance settings and palettes
      AppearancePage.cs   appearance page + live preview
      Artwork.cs          the intro bloom as a recoloured picture
      Widgets.cs          switch list, cards, buttons, graph
      Theme.cs            colours, fonts, dark title bar
    Catalog.cs            original tweaks
    CatalogExtra.cs       updates, extreme tier, service cuts
    CatalogDebloat.cs     disk reclaim and bloat strip
    CatalogVekzy.cs       VekzyTweaks additions, batch 1
    CatalogVekzy2.cs      batch 2, security flags, conflicts
    CatalogVekzy3.cs      Taskbar category and batch 3
    Engine.cs             snapshot -> write -> revert
    Baseline.cs           "since you started" counts
    Tweak.cs, Reg.cs, State.cs, Shell.cs, Logger.cs
    Memory.cs, Hardware.cs, AiTune.cs, Storage.cs, Startup.cs,
    ProcessCensus.cs, BootTime.cs, LeanMode.cs, RestorePoint.cs
  tests/
    SelfTest.cs           headless checks
    run-tests.bat
```

Logs: `%ProgramData%\VekzyTweaks\vekzy-YYYYMMDD.log`
