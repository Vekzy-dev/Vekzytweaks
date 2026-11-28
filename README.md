<div align="center">

<img src="assets/vekzy-256.png" alt="VekzyTweaks logo" width="110">

### VekzyTweaks

A Windows app that makes your PC faster, and lets you undo every single thing it does.

<img src="https://img.shields.io/badge/C%23-.NET%204.8-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt="C#">
<img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&logo=windows&logoColor=white" alt="Windows 10 | 11">
<img src="https://img.shields.io/badge/tweaks-~295-ff2e6c?style=flat-square" alt="~295 tweaks">
<img src="https://img.shields.io/badge/size-%3C1%20MB-2ea44f?style=flat-square" alt="under 1 MB">
<img src="https://img.shields.io/github/stars/Vekzy-dev/Vekzytweaks?style=flat-square" alt="stars">
<img src="https://img.shields.io/github/v/release/Vekzy-dev/Vekzytweaks?style=flat-square" alt="release">

</div>

## Quick Start

1. Grab `VekzyTweaks.exe` from [**Releases**](https://github.com/Vekzy-dev/Vekzytweaks/releases/latest)
2. Right-click it, **Run as administrator**
3. Hit **Optimize now**. That's it.

No installer, no runtime to download. It's one small exe and it runs on any Windows 10 or 11 PC.

<div align="center">
<img src="assets/screenshot-dashboard.png" alt="VekzyTweaks dashboard" width="850">
</div>

> [!WARNING]
> VekzyTweaks changes real system settings. Every tweak can be switched back off and a restore point is made before your first change, but read what a tweak does before you turn on the aggressive ones.

### Features

| Feature | Description |
|---|---|
| Optimize now | A tuning score shows how many recommended tweaks are on. One button turns on the rest. |
| Run tweaks | Presets (Safe only, Recommended, Gamer max, Everything), or tick exactly the tweaks you want. Save your list as a `.vekzy` file, or copy a **share code** (`VKZ2:...`) and paste it in Discord; your friend pastes it back in to tick the same tweaks. Codes never run anything on their own. |
| All tweaks | ~295 tweaks across 16 categories: Gaming, Latency, Network, Power, Memory, Services, Privacy, Visual, Explorer, Taskbar, Boot, Storage, Updates, Extreme, Debloat. Every one says what it changes, why it helps and what you give up. |
| Undo anything | Every tweak saves the original value before writing, so switching it off puts it back exactly. Plus *Undo everything* and automatic restore points. |
| Max refresh rate | Puts every monitor on its highest Hz. A lot of 144 Hz screens are quietly running at 60. |
| AI Tune | Reads your CPU, GPU and RAM, scores the PC, and picks tweaks that fit it. Can lock an NVIDIA core clock. Lists BIOS-only stuff (XMP etc.) instead of faking it. |
| Startup apps | See and switch off everything that starts with Windows. Driver helpers and antivirus are protected. |
| Storage | See what's eating your drive, quick and deep clean-ups, GPU shader cache, Disk Cleanup. |
| Drivers | Finds every driver your hardware is missing or has out of date and installs them in one click, from Windows Update's signed driver catalogue. Spots a GPU stuck on the basic display driver. Makes a restore point first. |
| Processes & Memory | What's running and how much RAM it holds, live RAM graph, clear standby cache, Lean mode. |
| Boot time | Windows' own boot timings and the apps that slowed it down. |
| Since you started | Real before/after counts of background services, startup apps and processes. No fake "boost %". |
| Appearance | Accent colours (or any colour), backgrounds, fonts, corner styles, interface size, live preview. |
| Update check | Tells you when a new version is out, with a link to the download. One anonymous request to GitHub at startup, nothing about your PC. |

<div align="center">
<img src="assets/screenshot-tweaks.png" alt="All tweaks page" width="420">
<img src="assets/screenshot-appearance.png" alt="Appearance page" width="420">
</div>

### What is VekzyTweaks?

A free, open-source Windows optimizer with a proper GUI. It turns off the background junk Windows ships with (telemetry, ads, useless services), tunes the settings that actually matter for gaming and responsiveness, and cleans up disk space. It opens with an ASCII flower that blooms and blows away, because why not.

### Why should I optimize Windows?

Out of the box Windows runs a lot of stuff you never asked for: telemetry uploads, scheduled tasks that pin a core mid-game, background apps, ads in Start, a monitor stuck at 60 Hz. Turning that off gives you fewer hitches, more free RAM, faster boot and a cleaner PC. It won't double your FPS, and anyone who promises that is lying.

FAQ
===

### Is VekzyTweaks safe to use?

Yes. The recommended tweaks are picked so nothing you use every day breaks: Xbox and Game Pass, notifications, Microsoft Store, Office, Edge, Phone Link and printers all keep working. Tweaks that switch off security (Defender, firewall, UAC, Windows Update) are never recommended and never part of a bulk run unless you opt in. Clean-ups that delete files are marked **PERMANENT** and always ask first.

### Does it actually improve performance?

Depends on your PC. Biggest wins are usually: refresh rate fixed, background services and telemetry gone, power plan and core parking sorted, startup apps trimmed. The dashboard shows real before/after numbers so you can see for yourself.

### Can I undo changes?

Yes, every single one. Switch any tweak off and it goes back to exactly what it was, or use *Undo everything*. Settings that were already that way before you used the app are left alone.

### Why does it need admin?

Most of these settings live in parts of Windows that only an administrator can change.

### Why does Windows SmartScreen / Defender warn me?

The exe isn't code-signed yet (signing certificates cost money). Click **More info**, then **Run anyway**.

Every release has a `VekzyTweaks.exe.sha256` file, so you can check your download with `Get-FileHash VekzyTweaks.exe`. See [SIGNING.md](SIGNING.md) for how signing and automatic build attestations get switched on.

### Will it activate Windows?

No. That's piracy and it has nothing to do with performance. The dashboard just shows whether Windows is activated and opens the activation page.

### What if I'm allergic to Electron?

Good news, it isn't Electron. It's native C# WinForms, under 1 MB, and uses next to no RAM while it's open.

📃 Docs
--

Everything else (how undo works, every badge, the placebo tweaks we left out on purpose and why) is in [`DOCS.md`](DOCS.md).

### 💖 Credits

- The intro is a C# port of `bloom3d.py` by edjonesv
- Some tweak ideas come from the community projects that paved the way: [CTT's WinUtil](https://github.com/ChrisTitusTech/winutil), AtlasOS, ReviOS
- README layout inspired by [Sparkle](https://github.com/Parcoil/Sparkle)

### 👥 Contributing

#### Adding new tweaks

Tweaks live in `src/CatalogVekzy*.cs`. Each one needs a name, what it changes, why it helps, what it breaks, and a way to undo it. Run `tests\run-tests.bat` before opening a PR.

#### Other ways to help

- 🐛 Report bugs
- 💡 Suggest tweaks (with a source for why they work, no placebo)
- 📝 Improve the wording
- 🎨 Design ideas
- 🧪 Test on different hardware

Building VekzyTweaks
--

**Requirements:** Windows 10 or 11. That's it. It uses the C# compiler that ships with Windows (.NET Framework 4.8), so there's no SDK or package manager.

```
git clone https://github.com/Vekzy-dev/Vekzytweaks
cd Vekzytweaks
build.bat
```

The exe ends up next to `build.bat`. `tests\run-tests.bat` runs the self-test.

<div align="center">

Made with ❤ by Vekzy

</div>
