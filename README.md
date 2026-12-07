<p align="center"><img src="assets/icon.svg" width="96" alt="ChannelSwap icon"></p>

<h1 align="center">ChannelSwap</h1>

<p align="center">English | <a href="README.zh-CN.md">简体中文</a></p>

A dead-simple utility that lets owners of 360° convertible laptops hear correct left/right stereo when the laptop is folded into tent or tablet mode.

When the laptop is flipped, the screen turns 180° and so do the built-in speakers, so left and right come out reversed. ChannelSwap watches the screen orientation in the background, swaps the left and right channels while the screen is upside down, and swaps them back when it isn't.

## Requirements

- Windows 10 / 11
- **[Equalizer APO](https://sourceforge.net/projects/equalizerapo/) must be installed.** It performs the actual channel swap inside the Windows audio pipeline; ChannelSwap only rewrites its configuration based on the screen orientation.

## Usage

1. Install Equalizer APO. When its Device Selector opens, tick **only the laptop's built-in speakers** under playback devices (usually `Speakers | Realtek(R) Audio`).
   Don't tick headphones: they sit on your head and don't flip with the laptop, but they would be swapped too.
2. Restart when prompted.
3. Run `ChannelSwap.exe`. The settings window opens (its labels are currently in Simplified Chinese):
   - **Auto** (recommended): swap while the screen is rotated 180°, restore otherwise
   - **Always swap** / **Don't swap**: manual control
   - **Start at login**: runs in the background at login without showing a window
   - **Show in Start menu**: lets you reopen the settings from the Start menu
4. Closing the window keeps ChannelSwap running in the background (there is no tray icon). To change settings, open it from the Start menu or run `ChannelSwap.exe` again.
5. **Exit** in the settings window restores normal channels and quits.

## Sound got quieter after installing Equalizer APO?

The default `config.txt` that Equalizer APO installs contains `Preamp: -6 dB` (paired with the sample bass boost `Include: example.txt` to avoid clipping), which roughly halves the volume of everything. Laptop speakers don't benefit from that bass boost, so open `config.txt` in Equalizer APO's Editor, delete those two lines, and keep `Include: channelswap.txt`.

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
