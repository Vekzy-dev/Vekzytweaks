<img src="assets/vekzy-256.png" alt="" width="72" align="right">

# VekzyTweaks

[![release](https://img.shields.io/github/v/release/Vekzy-dev/Vekzytweaks?style=flat-square&color=c0392b)](https://github.com/Vekzy-dev/Vekzytweaks/releases/latest)
[![build](https://img.shields.io/github/actions/workflow/status/Vekzy-dev/Vekzytweaks/build.yml?style=flat-square)](https://github.com/Vekzy-dev/Vekzytweaks/actions)
![windows](https://img.shields.io/badge/windows-10%20%2F%2011-c0392b?style=flat-square)
![license](https://img.shields.io/github/license/Vekzy-dev/Vekzytweaks?style=flat-square)

Windows optimizer that runs in a terminal. You answer a few questions, it does the rest: turns off telemetry and the background stuff Windows ships with, tunes power, network and input settings for games, clears out temp files and cleans your RAM.

Every setting it changes gets backed up first, so `VekzyTweaks.exe --undo` puts your PC back the way it was.

```
  ? What do you want to do?
      1  Run everything   - no questions, only asks before restarting
      2  Optimize         - pick what runs
      3  Clean RAM only
      4  Undo everything VekzyTweaks changed
      5  Quit
    choose 1-5 [2]:
```

## Download

Get `VekzyTweaks.exe` from [Releases](https://github.com/Vekzy-dev/Vekzytweaks/releases/latest), right-click it and pick **Run as administrator**.

It's one exe of about 400 KB. Nothing to install. Works on Windows 10 and 11 and runs on the .NET Framework that both already have. Old Windows 10 consoles that still use the pixel "Terminal" font get switched to Consolas so the logo draws properly.

> [!WARNING]
> This changes real system settings. Make the restore point when it asks (it's on by default). If something you use stops working, run `--undo` or use the restore point.

## Run everything

Option 1 (or `VekzyTweaks.exe --all`) runs the whole lot without asking anything: a restore point, every tweak except the ones that turn off security, Lean mode, third-party startup apps off, temp clean-up, a RAM clean and background RAM cleaning. The only question is whether to restart at the end.

That includes the aggressive tweaks, so it's the one to use when you want the most out of the PC and don't mind giving up a few features. `--undo` still puts everything back.

## What Optimize asks

1. **Which tweak set**
   - `Safe only`: no downsides, nothing stops working
   - `Recommended` (default): the best mix. Xbox, Game Pass, the Store, Office, printers and notifications keep working
   - `Gamer max`: Recommended plus every non-aggressive gaming, latency, network and power tweak
   - `Everything`: all of it, except tweaks that switch off security
2. **Make a restore point?** yes by default
3. **Cut background processes harder?** Lean mode: every non-aggressive service cut, prefetch and SysMain off, no OneDrive autostart, no Edge preloading
4. **Clean temp files?** temp folders, prefetch, thumbnail cache, crash dumps, error reports, old update logs
5. **Turn off startup apps?** only third-party ones. GPU, audio and touchpad helpers and your antivirus stay on
6. **Clean RAM at the end?**
7. **Clean RAM in the background?** sets up a small scheduled task (see below)

Then it shows how many tweaks will change and asks once more before starting. Press Enter for the default at every question.

At the end it shows how many processes were running before and after. Services it turns off are fully gone after the restart, so the number drops further then.

## What it changes

Close to 300 tweaks in total. The exact count depends on which services your PC has. Some examples:

- **Gaming:** Game DVR and the Game Bar capture off, hardware GPU scheduling, flip model for windowed games, fullscreen optimizations, every monitor set to its highest refresh rate (a lot of 144 Hz screens quietly run at 60)
- **Latency:** mouse acceleration off, faster keyboard repeat, MMCSS and the scheduler tuned for the foreground app
- **Network:** Nagle off, no network throttling, adapter power saving and interrupt moderation off
- **Power:** high performance plan, no core parking, no USB selective suspend. On laptops the battery side is left alone
- **Privacy:** telemetry, CEIP, advertising ID, activity history, the telemetry scheduled tasks that spike your CPU mid-game
- **Services:** a long list of services most people never use, but only the ones actually installed on your PC, so Windows 10 and 11 each get the ones that apply
- **Fewer processes:** Google Update only on demand, the Adobe updater, Office telemetry and surveys, cross-device resume, the AI Fabric service on Copilot+ PCs, printer pop-ups, Now Playing
- **Explorer and taskbar:** classic right-click menu on Windows 11, no ads or suggestions in Start, no widgets or Copilot button

To see every tweak your PC gets, what each one changes, what it costs and which preset runs it:

```
VekzyTweaks.exe --list > tweaks.txt
```

**What it never does on its own:** turn off Defender, the firewall, UAC, SmartScreen or Windows Update, delete Windows.old or the component store, or remove apps. Those tweaks exist in the code but no preset includes them.

## RAM cleaner

Works like [Windows Memory Cleaner](https://github.com/IgorMundstein/WinMemoryCleaner). It clears, in this order:

| Area | What gets freed |
|---|---|
| Working sets | memory apps hold but aren't using right now |
| System file cache | the kernel's file cache |
| Modified file cache | dirty file data, flushed to each drive |
| Modified page list | pages waiting to be written out |
| Standby list | cached pages, low priority first, then the rest |
| Combined page list | duplicate pages Windows merged |
| Registry cache | unflushed registry data |

Run it from the menu (`2`) or straight from a shortcut with `VekzyTweaks.exe --clean-ram`.

The background option adds a scheduled task that checks every 5 minutes and cleans working sets and the standby list when free memory drops under 1 GB or usage goes past 90%. It doesn't touch the file cache, because throwing that away every few minutes just makes everything load from disk again. `--undo` removes the task.

Cleaning RAM won't magically add FPS. It helps when a game stutters because Windows is slow to hand cached memory back, which is the same thing ISLC fixes.

## Command line

```
VekzyTweaks.exe              menu and questions
VekzyTweaks.exe --all        run everything, only asks before restarting
VekzyTweaks.exe --yes        Recommended set with every default, no questions
VekzyTweaks.exe --clean-ram  clean RAM and exit
VekzyTweaks.exe --undo       put back everything it changed
VekzyTweaks.exe --list       print every tweak and what it does
```

## Undo

Before a tweak writes a value, the old one is saved to `%ProgramData%\VekzyTweaks\state.db`. Undo writes those saved values back exactly, and deletes values that didn't exist before.

If a setting was already like that before you ran VekzyTweaks, undo leaves it alone. So if your PC was already on High Performance, undo won't switch it to Balanced.

Logs are in the same folder (`vekzy-YYYYMMDD.log`).

## FAQ

**Will it double my FPS?**
No. The usual wins are a monitor that was stuck at 60 Hz, fewer background services, fewer hitches from telemetry tasks and a sorted power plan. Anyone promising +100 FPS from registry tweaks is lying.

**Windows SmartScreen / Defender warns about it**
The exe isn't code-signed yet, because certificates cost money. Click **More info**, then **Run anyway**. Every release has a `.sha256` file and a build attestation, so you can check it's the exact build from this repo: `gh attestation verify VekzyTweaks.exe --repo Vekzy-dev/Vekzytweaks`. More in [SIGNING.md](SIGNING.md).

**Does it activate Windows?**
No.

**Why admin?**
Almost all of these settings live where only an admin can write.

## Building

Windows 10 or 11, nothing else. It uses the C# compiler that comes with .NET Framework.

```
git clone https://github.com/Vekzy-dev/Vekzytweaks
cd Vekzytweaks
build.bat
```

`tests\run-tests.bat` runs the self-test (it only reads, it doesn't change anything).

## Adding tweaks

Tweaks are in `src/Catalog*.cs`. Each one needs a name, what it changes, why it helps, what it breaks and a way to undo it. If you suggest one, link a source that shows it actually does something. A lot of "FPS tweaks" floating around do nothing on Windows 10/11, and the ones left out on purpose are listed in DOCS.md.

## Credits

Some tweak ideas come from [WinUtil](https://github.com/ChrisTitusTech/winutil), AtlasOS and ReviOS. The RAM cleaner follows how [Windows Memory Cleaner](https://github.com/IgorMundstein/WinMemoryCleaner) does it.

MIT license.
