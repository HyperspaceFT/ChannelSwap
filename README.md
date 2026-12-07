<p align="center"><img src="assets/icon.svg" width="96" alt="ChannelSwap icon"></p>

<h1 align="center">ChannelSwap</h1>

<p align="center">English | <a href="README.zh-CN.md">简体中文</a></p>

A dead-simple utility that lets owners of 360° convertible laptops hear correct left/right stereo when the laptop is folded into tent or tablet mode.

When the laptop is flipped, the screen turns 180° and so do the built-in speakers, so left and right come out reversed. ChannelSwap watches the screen orientation in the background, swaps the left and right channels while the screen is upside down, and swaps them back when it isn't.

## Download

Get `ChannelSwap.exe` from the [Releases](https://github.com/HyperspaceFT/ChannelSwap/releases/latest) page and put it in a permanent folder. No installation needed.

## Requirements

- Windows 10 / 11
- **Equalizer APO must be installed** (free and open source). It performs the actual channel swap inside the Windows audio pipeline; ChannelSwap only rewrites its configuration based on the screen orientation.
  - Download: <https://sourceforge.net/projects/equalizerapo/>

## Step 1: Install Equalizer APO

1. Open <https://sourceforge.net/projects/equalizerapo/> and click the green **Download** button to get the 64-bit installer (named like `EqualizerAPO-x64-1.x.x.exe`).
   Download it only from SourceForge, not from third-party download sites.
2. Run the installer and keep the defaults.
3. At the end, the **Device Selector** opens:
   - Under playback devices, tick **only the laptop's built-in speakers**, usually `Speakers | Realtek(R) Audio`, whose status says "default device".
   - **Don't tick** headphones, Bluetooth headsets, or virtual audio devices (such as SteelSeries Sonar or NVIDIA Broadcast). Headphones sit on your head and don't flip with the laptop, but they would be swapped too.
   - Leave all capture devices (microphones) unticked.
   - Leave "Troubleshooting options" at the bottom unticked.
   - Click OK.
4. **Restart** when prompted.
5. (Recommended) **Restore the volume.** The default `config.txt` that Equalizer APO installs contains `Preamp: -6 dB` (paired with the sample bass boost `Include: example.txt` to avoid clipping), which roughly halves the volume of everything, and laptop speakers don't benefit from that bass boost.
   Open `config.txt` from Start menu → Equalizer APO → Editor, delete those two lines and save (if you have already run ChannelSwap, keep the `Include: channelswap.txt` line).

To change which devices Equalizer APO is installed on later, open Start menu → Equalizer APO → Configurator.

> ChannelSwap's settings window also has a "Download Equalizer APO" link and an install guide, and it tells you when Equalizer APO is missing.

## Step 2: Use ChannelSwap

1. Run `ChannelSwap.exe`. The settings window opens:
   - **Auto** (recommended): swap while the screen is rotated 180°, restore otherwise
   - **Always swap** / **Don't swap**: manual control
   - **Start at login**: runs in the background at login without showing a window
   - **Show in Start menu**: lets you reopen the settings from the Start menu
   - **Show icon in the notification area (tray)**: off by default. When on, click the tray icon to open the settings, or right-click it to switch modes or exit
   - **语言 / Language**: the window follows your system language (Chinese or English); pick one here to override it
2. Closing the window keeps ChannelSwap running in the background (with no tray icon unless you turn it on). To change settings, open it from the Start menu, run `ChannelSwap.exe` again, or click the tray icon.
3. **Exit…** in the settings window (or the tray menu) offers two ways to quit:
   - **Exit (restore normal channels)**: sets left/right back to normal, then quits
   - **Exit (keep current channels)**: quits and leaves the channels as they are now (for example, still swapped); they no longer follow the screen orientation until ChannelSwap runs again

## How it works

ChannelSwap writes `channelswap.txt` into Equalizer APO's config folder and appends `Include: channelswap.txt` to `config.txt`:

- While swapping, `channelswap.txt` contains `Copy: L=R R=L`
- Otherwise it contains only comments

Equalizer APO picks up config changes immediately; no restart needed.

The screen orientation is read with `EnumDisplaySettings`. If any display is rotated 180°, the laptop is treated as flipped, so it also works with an external monitor attached.

## Building from source

Only the .NET Framework compiler that ships with Windows is needed—no Visual Studio or .NET SDK. From the repository root:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize /win32icon:assets\ChannelSwap.ico /resource:assets\ChannelSwap.ico,ChannelSwap.ico /out:ChannelSwap.exe ChannelSwap.cs
```
