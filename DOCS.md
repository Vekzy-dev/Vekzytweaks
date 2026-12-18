# VekzyTweaks docs

The README covers using it. This is how it works inside.

```
build.bat             ->  VekzyTweaks.exe
tests\run-tests.bat   ->  self-test (only reads, applies nothing)
```

## Flow

1. The manifest asks for admin, so Windows shows the UAC prompt.
2. Only one copy runs at a time (a global mutex). Two copies would each keep their own `state.db` and the last one to save would win.
3. The menu, then the questions. `--yes` skips all of them and takes the defaults. *Run everything* / `--all` uses the Everything preset plus Lean mode, startup apps off and background RAM cleaning, and asks nothing until the restart question.
4. The catalog is built. Tweaks that depend on hardware or installed services are only added when they apply (a service that isn't installed isn't offered, battery-side power settings are skipped on laptops).
5. The chosen preset is filtered: anything that clashes with a tweak earlier in the list, or with one that's already on, is dropped and listed at the end.
6. Restore point, tweaks, startup apps, background RAM task, clean-up, RAM clean, in that order.

## Presets

| Preset | Takes |
|---|---|
| Safe only | risk = safe |
| Recommended | tweaks marked recommended |
| Gamer max | recommended, plus every safe or moderate tweak in Gaming, Latency, Network and Power |
| Everything | everything that's left |

No preset ever includes: tweaks that lower security, one-shot jobs, clean-ups that delete things permanently, or the Debloat category. Those stay in the catalog for the self-test and `--list`.

## Lean mode

Adds the ids in `LeanMode.Always` and `LeanMode.Deep` plus every non-aggressive tweak in the Services category to the run, before the conflict filter. Process counts before and after come from `Process.GetProcesses()`.

## Console

Red throughout (`ConsoleColor.Red` / `DarkRed`, white for prompts). The logo is the figlet font *Bloody*. Section titles use a small 5 px blocky pixel font drawn with half blocks (`Pixel` in `Ui.cs`), and fall back to plain text if the window is too narrow. On a console still using a raster font (old Windows 10 setups), `ConsoleFont` switches it to Consolas so the block characters show.

## Risk levels

- **safe**: you won't notice anything except the speed.
- **moderate**: one feature stops working. `--list` says which.
- **aggressive**: a real trade. Only *Everything* runs these.
- **lowers security**: turns off Defender, the firewall, UAC, SmartScreen or Windows Update. Never run by a preset.
- **permanent**: deletes something that can't be put back. Never run by a preset.

## How undo works

Before a tweak writes anything, the current value is saved to `%ProgramData%\VekzyTweaks\state.db`. Undo writes that saved value back, byte for byte. If the value didn't exist before, it gets deleted again.

Tweaks that aren't registry values (powercfg, scheduled tasks, NIC properties, services) save the old setting the same way. NIC properties are saved per adapter.

Undo only touches what VekzyTweaks itself changed. A setting that was already like that before it ran is left alone, so undo can't switch you to Balanced or turn hibernation back on when you had already set those yourself.

`state.db` is written to a temp file and swapped in, with a `.bak` copy kept, so a crash or power cut during a save can't empty it.

Startup apps that get turned off are *parked*, not deleted: Run values move to `HKCU\Software\VekzyTweaks\DisabledStartup` and shortcuts to `%ProgramData%\VekzyTweaks\startup-disabled`. Undo offers to bring them back.

If you used DemonTweaks before, its saved values and parked startup items are copied over the first time VekzyTweaks runs.

## RAM cleaner

`src/Cleaner.cs`. Each area is a separate call, so one failing doesn't stop the rest.

| Area | Call |
|---|---|
| Working sets | `NtSetSystemInformation(SystemMemoryListInformation, MemoryEmptyWorkingSets)` |
| System file cache | `SetSystemFileCacheSize(-1, -1, 0)` |
| Modified file cache | `FlushFileBuffers` on every fixed and removable volume |
| Modified page list | `MemoryFlushModifiedList` |
| Standby list, low priority | `MemoryPurgeLowPriorityStandbyList` |
| Standby list | `MemoryPurgeStandbyList` |
| Combined page list | `SystemCombinePhysicalMemoryInformation` (fails quietly if page combining is off) |
| Registry cache | `SystemRegistryReconciliationInformation` |

It enables `SeProfileSingleProcessPrivilege` and `SeIncreaseQuotaPrivilege` first. The freed number is the change in available physical memory, before vs after.

The background task (`ram-standby-autoclear`) copies the exe to `%ProgramData%\VekzyTweaks\VekzyTweaks-standby.exe` and creates the scheduled task `VekzyTweaks\StandbyClear`, run as SYSTEM every 5 minutes with `--purge-standby`. It only cleans working sets and the standby lists, and only when free + zeroed memory is under 1 GB (10% of RAM on small PCs) or usage is over 90%.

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
| "RAM cleaner" loops every few seconds | That throws away cache Windows just reloads. The built-in cleaner runs when you ask, and the optional background task only every 5 minutes, only when memory is actually low, and never clears the file cache. |

## Build

No SDK or NuGet. `build.bat` uses the `csc.exe` that ships with .NET Framework 4.8, so the code is C# 5: no `$"..."` strings, `?.` or `=>` members.

Output is `VekzyTweaks.exe`, an x64 console app with the icon and manifest embedded.

## Layout

```
app.manifest            requireAdministrator
build.bat
assets/                 icon
src/
  Program.cs            menu, questions, the run, undo, --list
  Ui.cs                 console output, prompts, pixel font, Windows 10 font fix
  Presets.cs            the four tweak sets, conflict filter
  Cleaner.cs            RAM cleaner
  Engine.cs             save old value -> write -> revert
  Tweak.cs              tweak and registry op model
  Catalog.cs            original tweaks and the helpers they use
  CatalogExtra.cs       updates, extreme tier, services
  CatalogDebloat.cs     disk reclaim and bloat removal (no preset runs these)
  CatalogVekzy*.cs      the newer batches, taskbar, security flags, conflicts
  CatalogLean.cs        extra process cuts (updaters, Office telemetry, optional services)
  Reg.cs, State.cs, Shell.cs, Logger.cs, RestorePoint.cs
  Memory.cs, Hardware.cs, Storage.cs, Startup.cs, Display.cs, Drivers.cs,
  AiTune.cs, LeanMode.cs, ProcessCensus.cs, BootTime.cs, Baseline.cs,
  ShareCode.cs, UpdateCheck.cs
tests/
  SelfTest.cs
  run-tests.bat
```

Logs: `%ProgramData%\VekzyTweaks\vekzy-YYYYMMDD.log`
