<p align="center"><img src="assets/icon.svg" width="96" alt="ChannelSwap 图标"></p>

<h1 align="center">ChannelSwap</h1>

<p align="center"><a href="README.md">English</a> | 简体中文</p>

一款极为简单的小软件，让拥有 360° 翻转屏的笔记本用户在翻转（帐篷 / 平板）模式下也能听到正常的左右声道。

笔记本翻转后屏幕倒转 180°，机身扬声器的左右位置也随之对调，听起来左右声道就是反的。ChannelSwap 在后台检测屏幕方向，屏幕倒转时自动交换左右声道，转回来时再自动恢复。

## 要求

- Windows 10 / 11
- **必须安装 [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)**：实际的声道交换由它在系统音频驱动层完成，ChannelSwap 只负责根据屏幕方向修改它的配置。

## 使用方法

1. 安装 Equalizer APO。安装过程中会弹出 Device Selector，在「播放设备」里**只勾选笔记本自带的扬声器**（一般是 `扬声器 | Realtek(R) Audio`）。
   不要勾选耳机：耳机戴在头上，不会跟着笔记本翻转，勾选后会被一起交换。
2. 按提示重启电脑。
3. 双击运行 `ChannelSwap.exe`，会打开设置窗口：
   - **自动**（推荐）：屏幕倒转 180° 时交换，正常方向时恢复
   - **始终交换** / **不交换**：手动控制
   - **开机自动启动**：开机后在后台运行，不弹窗口
   - **在开始菜单中显示**：之后可以从开始菜单打开设置
4. 关闭窗口后程序会继续在后台运行（没有托盘图标）。需要改设置时，从开始菜单或再次双击 `ChannelSwap.exe` 即可打开设置窗口。
5. 在设置窗口点「退出」会恢复正常声道并结束程序。

## 装完觉得音量变小了？

Equalizer APO 安装后自带的 `config.txt` 里有一行 `Preamp: -6 dB`（配合示例的低音增强 `Include: example.txt`，防止削波），会让所有声音小一半左右。笔记本扬声器用不上这个低音增强，可以用 Equalizer APO 自带的 Editor 打开 `config.txt`，删掉这两行，保留 `Include: channelswap.txt` 即可。

## 原理

ChannelSwap 在 Equalizer APO 的配置目录里写入 `channelswap.txt`，并在 `config.txt` 末尾加一行 `Include: channelswap.txt`：

- 需要交换时，`channelswap.txt` 的内容是 `Copy: L=R R=L`
- 不需要交换时，文件里只有注释

Equalizer APO 检测到配置变化后会立即生效，不需要重启。

屏幕方向通过 `EnumDisplaySettings` 读取，任意一块屏幕处于 180° 倒转状态即视为翻转（接外接显示器时也能正确判断）。

## 从源码编译

只需要 Windows 自带的 .NET Framework 编译器，不需要安装 Visual Studio 或 .NET SDK。在仓库根目录运行：

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize /win32icon:assets\ChannelSwap.ico /resource:assets\ChannelSwap.ico,ChannelSwap.ico /out:ChannelSwap.exe ChannelSwap.cs
```
