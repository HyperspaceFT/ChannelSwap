<p align="center"><img src="assets/icon.svg" width="96" alt="ChannelSwap 图标"></p>

<h1 align="center">ChannelSwap</h1>

<p align="center"><a href="README.md">English</a> | 简体中文</p>

一款极为简单的小软件，让拥有 360° 翻转屏的笔记本用户在翻转（帐篷 / 平板）模式下也能听到正常的左右声道。

笔记本翻转后屏幕倒转 180°，机身扬声器的左右位置也随之对调，听起来左右声道就是反的。ChannelSwap 在后台检测屏幕方向，屏幕倒转时自动交换左右声道，转回来时再自动恢复。

## 下载

在 [Releases](https://github.com/HyperspaceFT/ChannelSwap/releases/latest) 页面下载 `ChannelSwap.exe`，放到一个固定的文件夹里即可，不需要安装。

## 要求

- Windows 10 / 11
- **必须安装 Equalizer APO**（免费、开源）：实际的声道交换由它在系统音频驱动层完成，ChannelSwap 只负责根据屏幕方向修改它的配置。
  - 下载地址：<https://sourceforge.net/projects/equalizerapo/>

## 第一步：安装 Equalizer APO

1. 打开 <https://sourceforge.net/projects/equalizerapo/>，点绿色的 **Download** 按钮，下载 64 位安装包（文件名类似 `EqualizerAPO-x64-1.x.x.exe`）。
   请只从 SourceForge 下载，不要用第三方下载站。
2. 运行安装包，一路默认「下一步」。
3. 安装结束时会弹出 **Device Selector**（设备选择器）：
   - 在「播放设备」里**只勾选笔记本自带的扬声器**，一般是 `扬声器 | Realtek(R) Audio`，状态一栏写着「默认设备」。
   - **不要勾选**耳机、蓝牙耳机和各种虚拟声卡（如 SteelSeries Sonar、NVIDIA Broadcast）。耳机戴在头上，不会跟着笔记本翻转，勾选后会被一起交换。
   - 「捕获设备」（麦克风）都不用勾。
   - 底部的「故障排除选项」保持不勾选。
   - 点「确定」。
4. 按提示**重启电脑**。
5. （推荐）**恢复音量**：Equalizer APO 默认的 `config.txt` 里有一行 `Preamp: -6 dB`（配合示例的低音增强 `Include: example.txt`，防止削波），会让所有声音小一半左右，而笔记本扬声器用不上这个低音增强。
   从「开始菜单 → Equalizer APO → Editor」打开 `config.txt`，删掉这两行后保存（如果已经运行过 ChannelSwap，保留 `Include: channelswap.txt` 那一行）。

以后想更换安装 Equalizer APO 的设备，从「开始菜单 → Equalizer APO → Configurator」打开设备选择器即可。

> ChannelSwap 的设置窗口里也有「下载 Equalizer APO」链接和「安装教程」，没装 Equalizer APO 时会提示并引导你去下载。

## 第二步：使用 ChannelSwap

1. 双击运行 `ChannelSwap.exe`，会打开设置窗口：
   - **自动**（推荐）：屏幕倒转 180° 时交换，正常方向时恢复
   - **始终交换** / **不交换**：手动控制
   - **开机自动启动**：开机后在后台运行，不弹窗口
   - **在开始菜单中显示**：之后可以从开始菜单打开设置
   - **在通知区域（托盘）显示图标**：默认关闭。开启后单击托盘图标打开设置，右键可以切换模式或退出
   - **语言 / Language**：界面默认跟随系统语言（中文或英文），也可以在这里手动切换
2. 关闭窗口后程序会继续在后台运行（默认没有托盘图标）。需要改设置时，从开始菜单、再次双击 `ChannelSwap.exe` 或单击托盘图标即可打开设置窗口。
3. 设置窗口（或托盘菜单）里的「退出…」有两种退出方式：
   - **退出（恢复正常声道）**：先把左右声道恢复正常再结束程序
   - **退出（保留当前声道）**：结束程序，但左右声道保持当前状态（例如仍然是交换的）；在下次运行 ChannelSwap 之前，不会再随屏幕方向切换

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
