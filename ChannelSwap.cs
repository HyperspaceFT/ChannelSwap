// ChannelSwap: 后台小工具，通过 Equalizer APO 交换左右声道。
// 可在屏幕倒转 180°（帐篷/翻转模式）时自动交换。
// 默认没有托盘图标（可在设置里开启）：从开始菜单或双击 exe 再次启动即可打开设置窗口。
// 界面中英双语：默认跟随系统语言，也可以在设置窗口里切换。
// 编译: csc /target:winexe /codepage:65001 /optimize /win32icon:assets\ChannelSwap.ico
//           /resource:assets\ChannelSwap.ico,ChannelSwap.ico /out:ChannelSwap.exe ChannelSwap.cs
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    const string ShowEventName = @"Local\ChannelSwap_ShowSettings";

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        string configDirOverride = null;
        bool background = false;
        foreach (var a in args)
        {
            if (a.StartsWith("/configdir:", StringComparison.OrdinalIgnoreCase))
                configDirOverride = a.Substring("/configdir:".Length).Trim('"');
            else if (a.Equals("/background", StringComparison.OrdinalIgnoreCase))
                background = true;
        }

        bool created;
        using (var mutex = new Mutex(true, "ChannelSwap_SingleInstance", out created))
        {
            if (!created)
            {
                // 已经在后台运行：让那个实例打开设置窗口，自己退出
                EventWaitHandle ev;
                if (!background && EventWaitHandle.TryOpenExisting(ShowEventName, out ev))
                    using (ev) ev.Set();
                return;
            }
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
            {
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // 开机自启时带 /background，只在后台运行，不弹窗口
                Application.Run(new SwapContext(configDirOverride, showEvent, !background));
            }
        }
    }
}

// 界面语言："auto" 跟随系统（中文系统显示中文，其他显示英文），"zh" / "en" 为手动指定
static class Lang
{
    public static string Setting = "auto";

    public static bool Zh
    {
        get { return Setting == "zh" || (Setting == "auto" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh"); }
    }

    public static string T(string zh, string en) { return Zh ? zh : en; }
}

// 切换失败的原因；文字在显示时按当前语言生成，切换语言后也能跟着变
class SwapError : Exception
{
    public readonly bool NotInstalled;
    public readonly string Dir;

    public SwapError(bool notInstalled, string dir) : base(notInstalled ? "Equalizer APO not found" : "No write permission")
    {
        NotInstalled = notInstalled;
        Dir = dir;
    }

    public string Text
    {
        get
        {
            return NotInstalled
                ? Lang.T("没有找到 Equalizer APO（" + Dir + "）。请先安装 Equalizer APO，并在 Device Selector 里勾选笔记本扬声器。",
                         "Equalizer APO was not found (" + Dir + "). Please install Equalizer APO and tick the laptop speakers in its Device Selector.")
                : Lang.T("没有写入权限：" + Dir + "。请给当前用户该文件夹的修改权限，或以管理员身份运行一次。",
                         "No write permission for " + Dir + ". Give your user account modify permission on that folder, or run ChannelSwap once as administrator.");
        }
    }

    public static string TextOf(Exception ex)
    {
        var se = ex as SwapError;
        return se != null ? se.Text : ex.Message;
    }
}

class SwapContext : ApplicationContext
{
    const string AppRegKey = @"Software\ChannelSwap";
    const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string SwapFileName = "channelswap.txt";
    const string IncludeLine = "Include: " + SwapFileName;
    const string ApoDownloadUrl = "https://sourceforge.net/projects/equalizerapo/";

    static string ApoGuideText
    {
        get
        {
            return Lang.T(
                "安装 Equalizer APO：\n\n" +
                "1. 点「下载 Equalizer APO」，在打开的 SourceForge 页面点绿色的 Download 按钮，下载 64 位安装包（EqualizerAPO-x64-….exe）。请只从 SourceForge 下载，不要用第三方下载站。\n\n" +
                "2. 运行安装包，一路默认下一步。\n\n" +
                "3. 安装结束时会弹出 Device Selector：在「播放设备」里只勾选笔记本自带的扬声器（一般是「扬声器 | Realtek(R) Audio」，状态里写着“默认设备”）。不要勾选耳机、蓝牙耳机和各种虚拟声卡；底部的「故障排除选项」保持不勾选。点确定。\n\n" +
                "4. 按提示重启电脑，然后再打开 ChannelSwap。\n\n" +
                "5.（推荐）如果觉得音量变小：开始菜单 → Equalizer APO → Editor 打开 config.txt，删掉 “Preamp: -6 dB” 和 “Include: example.txt” 两行后保存。\n\n" +
                "以后想更换设备：开始菜单 → Equalizer APO → Configurator。",

                "Installing Equalizer APO:\n\n" +
                "1. Click “Download Equalizer APO”. On the SourceForge page, click the green Download button to get the 64-bit installer (EqualizerAPO-x64-….exe). Download it only from SourceForge, not from third-party download sites.\n\n" +
                "2. Run the installer and keep the defaults.\n\n" +
                "3. At the end, the Device Selector opens. Under playback devices, tick only the laptop's built-in speakers (usually “Speakers | Realtek(R) Audio”, marked as the default device). Don't tick headphones, Bluetooth headsets or virtual audio devices, and leave “Troubleshooting options” at the bottom unticked. Click OK.\n\n" +
                "4. Restart when prompted, then open ChannelSwap again.\n\n" +
                "5. (Recommended) If everything sounds quieter: open config.txt from Start menu → Equalizer APO → Editor, delete the lines “Preamp: -6 dB” and “Include: example.txt”, and save.\n\n" +
                "To change devices later: Start menu → Equalizer APO → Configurator.");
        }
    }

    readonly string configDirOverride;
    readonly Control invoker;
    readonly System.Windows.Forms.Timer timer;
    SettingsForm form;
    NotifyIcon tray;      // 只在设置里开启了托盘图标时存在
    ToolStripMenuItem trayStatus, trayAuto, trayOn, trayOff;
    string mode;          // "auto" | "on" | "off"
    bool? applied;        // state last written to Equalizer APO
    bool flipped;
    Exception lastError;
    string lastSignature;

    public event EventHandler StateChanged;

    public SwapContext(string configDirOverride, EventWaitHandle showEvent, bool showNow)
    {
        this.configDirOverride = configDirOverride;
        mode = LoadSetting("Mode", "auto", "on", "off");
        Lang.Setting = LoadSetting("Language", "auto", "zh", "en");

        // 隐藏控件，用来把其他线程的请求切回 UI 线程
        invoker = new Control();
        IntPtr unused = invoker.Handle;

        // exe 挪了位置后，开机启动项和开始菜单快捷方式都跟着更新
        if (StartupEnabled) WriteStartupEntry();
        try { SyncStartMenuShortcut(); } catch { }

        var waiter = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    showEvent.WaitOne();
                    invoker.BeginInvoke(new Action(ShowSettings));
                }
            }
            catch { }  // 程序退出时句柄被释放
        });
        waiter.IsBackground = true;
        waiter.Start();

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        // 兜底轮询：部分机型旋转屏幕时不一定触发 DisplaySettingsChanged
        timer = new System.Windows.Forms.Timer { Interval = 2000 };
        timer.Tick += (s, e) => Refresh();
        timer.Start();

        Refresh();
        SyncTray();
        if (showNow) ShowSettings();
    }

    // ---------- 状态（给设置窗口用） ----------

    public string Mode { get { return mode; } }
    public bool Flipped { get { return flipped; } }
    public bool HasError { get { return lastError != null; } }

    static Icon appIcon;

    // 编译时以资源形式嵌入的多尺寸图标，窗口标题栏和任务栏会各自挑合适的尺寸
    public static Icon AppIcon
    {
        get
        {
            if (appIcon == null)
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ChannelSwap.ico"))
                    appIcon = s != null ? new Icon(s) : SystemIcons.Application;
            return appIcon;
        }
    }

    public string StatusText
    {
        get
        {
            return lastError != null ? Lang.T("出错了", "Something went wrong")
                : applied == true ? Lang.T("左右声道：已交换", "Left/right: swapped")
                : Lang.T("左右声道：正常", "Left/right: normal");
        }
    }

    public string DetailText
    {
        get
        {
            string screen = flipped ? Lang.T("屏幕当前已倒转 180°", "screen is rotated 180°")
                                    : Lang.T("屏幕当前为正常方向", "screen is upright");
            string m = mode == "auto" ? Lang.T("自动模式", "Auto mode")
                     : mode == "on" ? Lang.T("手动：始终交换", "Manual: always swap")
                     : Lang.T("手动：不交换", "Manual: don't swap");
            return m + " · " + screen + (lastError != null ? "\n" + SwapError.TextOf(lastError) : "");
        }
    }

    void OnDisplayChanged(object sender, EventArgs e) { Refresh(); }

    public void SetMode(string newMode)
    {
        mode = newMode;
        using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) k.SetValue("Mode", mode);
        Refresh();
    }

    // 读取注册表里的字符串设置，不在允许值里时用第一个（默认值）
    static string LoadSetting(string name, params string[] allowed)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey))
        {
            var v = k == null ? null : k.GetValue(name) as string;
            return Array.IndexOf(allowed, v) >= 0 ? v : allowed[0];
        }
    }

    public void SetLanguage(string language)
    {
        Lang.Setting = language;
        using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) k.SetValue("Language", language);
        try { SyncStartMenuShortcut(); } catch { }
        SyncTray();
        // 窗口上的文字是创建时写进去的，换语言后重新打开一次
        if (form != null)
        {
            form.Close();
            ShowSettings();
        }
    }

    void Refresh()
    {
        flipped = ScreenOrientation.IsAnyScreenFlipped();
        bool want = mode == "on" || (mode == "auto" && flipped);
        if (applied != want)
        {
            try
            {
                Apply(want);
                applied = want;
                lastError = null;
            }
            catch (Exception ex)
            {
                applied = null;
                if (lastError == null || SwapError.TextOf(lastError) != SwapError.TextOf(ex))
                {
                    lastError = ex;
                    // 没开设置窗口时没有别的地方能提示，弹一次对话框（同样的错误不重复弹）
                    // 启动时会先 Refresh 再开窗口，所以到执行时再判断窗口是否已打开
                    if (form == null)
                        invoker.BeginInvoke(new Action(() => { if (form == null) ShowErrorDialog(SwapError.TextOf(ex)); }));
                }
            }
        }

        string sig = mode + "|" + applied + "|" + flipped + "|" + (lastError == null ? "" : SwapError.TextOf(lastError));
        if (sig != lastSignature)
        {
            lastSignature = sig;
            UpdateTray();
            var h = StateChanged;
            if (h != null) h(this, EventArgs.Empty);
        }
    }

    public void ShowSettings()
    {
        if (form == null || form.IsDisposed)
        {
            form = new SettingsForm(this);
            var opened = form;
            form.FormClosed += (s, e) => { if (form == opened) form = null; };
            form.Show();
        }
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    // ---------- Equalizer APO ----------

    string ConfigDir()
    {
        if (!string.IsNullOrEmpty(configDirOverride)) return configDirOverride;
        try
        {
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = hklm.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
            {
                if (k != null)
                {
                    var cfg = k.GetValue("ConfigPath") as string;
                    if (!string.IsNullOrEmpty(cfg)) return cfg;
                    var inst = k.GetValue("InstallPath") as string;
                    if (!string.IsNullOrEmpty(inst)) return Path.Combine(inst, "config");
                }
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"EqualizerAPO\config");
    }

    void Apply(bool swap)
    {
        string dir = ConfigDir();
        if (!Directory.Exists(dir))
            throw new SwapError(true, dir);

        string swapPath = Path.Combine(dir, SwapFileName);
        string content = "# Generated by ChannelSwap, do not edit / 由 ChannelSwap 自动生成，请勿手动编辑\r\n" +
                         (swap ? "Copy: L=R R=L\r\n" : "# Not swapped / 当前未交换声道\r\n");
        try
        {
            File.WriteAllText(swapPath, content, new UTF8Encoding(false));
            EnsureIncluded(Path.Combine(dir, "config.txt"));
        }
        catch (UnauthorizedAccessException)
        {
            throw new SwapError(false, dir);
        }
    }

    static void EnsureIncluded(string configPath)
    {
        if (!File.Exists(configPath))
        {
            File.WriteAllText(configPath, IncludeLine + "\r\n", new UTF8Encoding(false));
            return;
        }
        string text;
        Encoding enc;
        using (var r = new StreamReader(configPath, new UTF8Encoding(false), true))
        {
            text = r.ReadToEnd();
            enc = r.CurrentEncoding;
        }
        foreach (var line in text.Split('\n'))
            if (line.Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase)) return;
        if (text.Length > 0 && !text.EndsWith("\n")) text += "\r\n";
        // 放在最后，保证在其他 EQ 设置之后执行交换
        File.WriteAllText(configPath, text + IncludeLine + "\r\n", enc);
    }

    public bool ApoInstalled { get { return Directory.Exists(ConfigDir()); } }

    void ShowErrorDialog(string message)
    {
        string title = Lang.T("ChannelSwap 无法切换声道", "ChannelSwap can't switch channels");
        if (ApoInstalled)
        {
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (MessageBox.Show(message + Lang.T("\n\n现在打开 Equalizer APO 的下载页面吗？", "\n\nOpen the Equalizer APO download page now?"), title,
                MessageBoxButtons.YesNo, MessageBoxIcon.Error) == DialogResult.Yes)
            OpenApoDownload();
    }

    public void OpenApoDownload()
    {
        try { Process.Start(ApoDownloadUrl); }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("无法打开浏览器：", "Couldn't open the browser: ") + ex.Message +
                            Lang.T("\n\n请手动访问：", "\n\nPlease visit: ") + ApoDownloadUrl, "ChannelSwap");
        }
    }

    public void ShowApoGuide(IWin32Window owner)
    {
        if (MessageBox.Show(owner, ApoGuideText + Lang.T("\n\n现在打开下载页面吗？", "\n\nOpen the download page now?"),
                Lang.T("Equalizer APO 安装教程", "Equalizer APO install guide"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            OpenApoDownload();
    }

    public void OpenConfigDir()
    {
        string dir = ConfigDir();
        if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
        else MessageBox.Show(Lang.T("没有找到 Equalizer APO 配置文件夹：\n", "Equalizer APO config folder not found:\n") + dir, "ChannelSwap");
    }

    // ---------- 开机启动 ----------

    public bool StartupEnabled
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunRegKey))
                return k != null && k.GetValue("ChannelSwap") != null;
        }
    }

    void WriteStartupEntry()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunRegKey))
            k.SetValue("ChannelSwap", "\"" + Application.ExecutablePath + "\" /background");
    }

    public void SetStartup(bool on)
    {
        if (on) WriteStartupEntry();
        else using (var k = Registry.CurrentUser.CreateSubKey(RunRegKey)) k.DeleteValue("ChannelSwap", false);
    }

    // ---------- 开始菜单 ----------

    static string StartMenuLinkPath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ChannelSwap.lnk"); }
    }

    public bool StartMenuEnabled
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey))
            {
                var v = k == null ? null : k.GetValue("StartMenu");
                return !(v is int) || (int)v != 0;  // 默认开启
            }
        }
    }

    public void SetStartMenu(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) k.SetValue("StartMenu", on ? 1 : 0, RegistryValueKind.DWord);
        try { SyncStartMenuShortcut(); }
        catch (Exception ex) { MessageBox.Show(Lang.T("无法更新开始菜单快捷方式：", "Couldn't update the Start menu shortcut: ") + ex.Message, "ChannelSwap"); }
    }

    void SyncStartMenuShortcut()
    {
        string lnk = StartMenuLinkPath;
        if (!StartMenuEnabled)
        {
            if (File.Exists(lnk)) File.Delete(lnk);
            return;
        }
        // 每次都重写，exe 换了位置也能指向新路径
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object sc = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
        Type t = sc.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
        t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
        t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { Lang.T("ChannelSwap 设置", "ChannelSwap settings") });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        Marshal.FinalReleaseComObject(sc);
        Marshal.FinalReleaseComObject(shell);
    }

    // ---------- 托盘图标 ----------

    public bool TrayEnabled
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey))
            {
                var v = k == null ? null : k.GetValue("Tray");
                return v is int && (int)v != 0;  // 默认关闭
            }
        }
    }

    public void SetTray(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) k.SetValue("Tray", on ? 1 : 0, RegistryValueKind.DWord);
        SyncTray();
    }

    // 按设置创建或移除托盘图标；菜单文字在创建时写入，换语言后也要重新调用
    void SyncTray()
    {
        if (!TrayEnabled)
        {
            if (tray != null)
            {
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
                tray = null;
            }
            return;
        }
        if (tray == null)
        {
            tray = new NotifyIcon { Icon = new Icon(AppIcon, SystemInformation.SmallIconSize) };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };
        }
        var old = tray.ContextMenuStrip;
        var menu = new ContextMenuStrip();
        trayStatus = new ToolStripMenuItem { Enabled = false };
        trayAuto = TrayModeItem(Lang.T("自动（屏幕倒转时交换）", "Auto (swap while rotated)"), "auto");
        trayOn = TrayModeItem(Lang.T("始终交换", "Always swap"), "on");
        trayOff = TrayModeItem(Lang.T("不交换", "Don't swap"), "off");
        var open = new ToolStripMenuItem(Lang.T("打开设置", "Open settings"), null, (s, e) => ShowSettings());
        open.Font = new Font(open.Font, FontStyle.Bold);
        menu.Items.AddRange(new ToolStripItem[]
        {
            trayStatus, new ToolStripSeparator(),
            trayAuto, trayOn, trayOff, new ToolStripSeparator(),
            open,
            new ToolStripMenuItem(Lang.T("退出（恢复正常声道）", "Exit (restore normal channels)"), null, (s, e) => ConfirmExit(null, true)),
            new ToolStripMenuItem(Lang.T("退出（保留当前声道）", "Exit (keep current channels)"), null, (s, e) => ConfirmExit(null, false)),
        });
        tray.ContextMenuStrip = menu;
        if (old != null) old.Dispose();
        UpdateTray();
        tray.Visible = true;
    }

    ToolStripMenuItem TrayModeItem(string text, string itemMode)
    {
        return new ToolStripMenuItem(text, null, (s, e) => SetMode(itemMode));
    }

    void UpdateTray()
    {
        if (tray == null) return;
        // NotifyIcon.Text 最多 63 个字符
        string tip = "ChannelSwap - " + StatusText;
        tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        trayStatus.Text = StatusText;
        trayAuto.Checked = mode == "auto";
        trayOn.Checked = mode == "on";
        trayOff.Checked = mode == "off";
    }

    // ---------- 退出 ----------

    // restore 为 true 时先把声道恢复正常再退出；为 false 时保留 Equalizer APO 里当前的交换状态
    public void ConfirmExit(IWin32Window owner, bool restore)
    {
        string current = applied == true ? Lang.T("已交换", "swapped") : Lang.T("正常", "normal");
        string text = restore
            ? Lang.T("退出后左右声道会恢复正常，也不会再随屏幕方向自动切换。\n确定退出 ChannelSwap 吗？",
                     "After exiting, left and right return to normal and no longer switch with the screen orientation.\nExit ChannelSwap?")
            : Lang.T("退出后左右声道保持当前状态（" + current + "），但不会再随屏幕方向自动切换；下次启动 ChannelSwap 时会重新按设置切换。\n确定退出 ChannelSwap 吗？",
                     "After exiting, left and right stay as they are now (" + current + ") but no longer switch with the screen orientation. ChannelSwap applies your settings again the next time it starts.\nExit ChannelSwap?");
        if (MessageBox.Show(owner, text, "ChannelSwap", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            ExitApp(restore);
    }

    public void ExitApp(bool restore)
    {
        timer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        if (restore) try { Apply(false); } catch { }
        if (form != null) form.Close();
        if (tray != null)
        {
            tray.Visible = false;
            tray.Dispose();
        }
        invoker.Dispose();
        ExitThread();
    }
}

class SettingsForm : Form
{
    static readonly string[] LanguageCodes = { "auto", "zh", "en" };

    readonly SwapContext ctx;
    readonly Label lblStatus, lblDetail, lblApo;
    readonly RadioButton rbAuto, rbOn, rbOff;
    readonly CheckBox cbStartup, cbStartMenu, cbTray;
    readonly float scale;
    bool updating;

    public SettingsForm(SwapContext ctx)
    {
        this.ctx = ctx;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;

        Text = "ChannelSwap";
        Icon = SwapContext.AppIcon;
        Font = new Font(Lang.Zh ? "Microsoft YaHei UI" : "Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(S(16), S(12), S(16), S(12)),
        };
        int textWidth = S(420);

        lblStatus = new Label { AutoSize = true, Font = new Font(Font.FontFamily, 13f, FontStyle.Bold) };
        lblDetail = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(textWidth, 0), Margin = new Padding(S(3), 0, S(3), S(12)) };
        root.Controls.Add(lblStatus);
        root.Controls.Add(lblDetail);

        root.Controls.Add(Header(Lang.T("模式", "Mode"), 0));
        rbAuto = AddRadio(root, Lang.T("自动：屏幕倒转 180° 时交换（推荐）", "Auto: swap while the screen is rotated 180° (recommended)"), "auto");
        rbOn = AddRadio(root, Lang.T("始终交换左右声道", "Always swap left and right"), "on");
        rbOff = AddRadio(root, Lang.T("不交换", "Don't swap"), "off");

        root.Controls.Add(Header(Lang.T("选项", "Options"), S(12)));
        cbStartup = new CheckBox { Text = Lang.T("开机自动启动（在后台运行，不显示窗口）", "Start at login (runs in the background, no window)"), AutoSize = true, Margin = Indented() };
        cbStartup.CheckedChanged += (s, e) => { if (!updating) ctx.SetStartup(cbStartup.Checked); };
        cbStartMenu = new CheckBox { Text = Lang.T("在开始菜单中显示", "Show in Start menu"), AutoSize = true, Margin = Indented() };
        cbStartMenu.CheckedChanged += (s, e) => { if (!updating) ctx.SetStartMenu(cbStartMenu.Checked); };
        cbTray = new CheckBox { Text = Lang.T("在通知区域（托盘）显示图标", "Show icon in the notification area (tray)"), AutoSize = true, Margin = Indented() };
        cbTray.CheckedChanged += (s, e) => { if (!updating) ctx.SetTray(cbTray.Checked); };
        root.Controls.Add(cbStartup);
        root.Controls.Add(cbStartMenu);
        root.Controls.Add(cbTray);

        // 标签写成双语，选错语言的人也能找到这里改回来
        var langRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(S(16), S(4), S(3), S(2)) };
        var lblLang = new Label { Text = "语言 / Language:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, S(4), S(6), 0) };
        var cbLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(170) };
        cbLang.Items.AddRange(new object[] { "跟随系统 / System", "中文", "English" });
        cbLang.SelectedIndex = Math.Max(0, Array.IndexOf(LanguageCodes, Lang.Setting));
        cbLang.SelectedIndexChanged += (s, e) =>
        {
            string code = LanguageCodes[cbLang.SelectedIndex];
            // 等下拉框的事件处理完再关窗口重开
            if (code != Lang.Setting) BeginInvoke(new Action(() => ctx.SetLanguage(code)));
        };
        langRow.Controls.Add(lblLang);
        langRow.Controls.Add(cbLang);
        root.Controls.Add(langRow);

        root.Controls.Add(Header(Lang.T("Equalizer APO（必需）", "Equalizer APO (required)"), S(12)));
        lblApo = new Label { AutoSize = true, MaximumSize = new Size(textWidth, 0), Margin = Indented() };
        root.Controls.Add(lblApo);
        var links = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(S(13), 0, 0, 0) };
        var lnkDownload = new LinkLabel { Text = Lang.T("下载 Equalizer APO", "Download Equalizer APO"), AutoSize = true };
        lnkDownload.LinkClicked += (s, e) => ctx.OpenApoDownload();
        var lnkGuide = new LinkLabel { Text = Lang.T("安装教程", "Install guide"), AutoSize = true };
        lnkGuide.LinkClicked += (s, e) => ctx.ShowApoGuide(this);
        links.Controls.Add(lnkDownload);
        links.Controls.Add(lnkGuide);
        root.Controls.Add(links);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, S(16), 0, 0) };
        var btnApo = MakeButton(Lang.T("打开 APO 配置文件夹", "Open APO config folder"), (s, e) => ctx.OpenConfigDir());
        // 两种退出方式放进按钮下方的菜单里，按钮行不至于太宽
        var exitMenu = new ContextMenuStrip();
        exitMenu.Items.Add(Lang.T("退出（恢复正常声道）", "Exit (restore normal channels)"), null, (s, e) => ctx.ConfirmExit(this, true));
        exitMenu.Items.Add(Lang.T("退出（保留当前声道）", "Exit (keep current channels)"), null, (s, e) => ctx.ConfirmExit(this, false));
        FormClosed += (s, e) => exitMenu.Dispose();
        Button btnExit = null;
        btnExit = MakeButton(Lang.T("退出…", "Exit…"), (s, e) => exitMenu.Show(btnExit, new Point(0, btnExit.Height)));
        var btnClose = MakeButton(Lang.T("关闭窗口", "Close window"), (s, e) => Close());
        buttons.Controls.Add(btnApo);
        buttons.Controls.Add(btnExit);
        buttons.Controls.Add(btnClose);
        root.Controls.Add(buttons);
        CancelButton = btnClose;

        root.Controls.Add(new Label
        {
            Text = Lang.T("关闭窗口后 ChannelSwap 会继续在后台运行。想再打开这个窗口，从开始菜单、双击 ChannelSwap.exe 或点击托盘图标（如已开启）即可。",
                          "ChannelSwap keeps running in the background after you close this window. To reopen it, use the Start menu, run ChannelSwap.exe again, or click the tray icon (if enabled)."),
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            MaximumSize = new Size(textWidth, 0),
            Margin = new Padding(S(3), S(12), S(3), 0),
        });

        Controls.Add(root);

        UpdateFromContext();
        EventHandler onState = (s, e) => UpdateFromContext();
        ctx.StateChanged += onState;
        FormClosed += (s, e) => ctx.StateChanged -= onState;
    }

    int S(int px) { return (int)Math.Round(px * scale); }

    Padding Indented() { return new Padding(S(16), S(2), S(3), S(2)); }

    Label Header(string text, int topMargin)
    {
        return new Label { Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(S(3), topMargin, S(3), S(3)) };
    }

    RadioButton AddRadio(Control parent, string text, string mode)
    {
        var rb = new RadioButton { Text = text, AutoSize = true, Margin = Indented() };
        rb.CheckedChanged += (s, e) => { if (!updating && rb.Checked) ctx.SetMode(mode); };
        parent.Controls.Add(rb);
        return rb;
    }

    Button MakeButton(string text, EventHandler onClick)
    {
        var b = new Button { Text = text, AutoSize = true, Padding = new Padding(S(6), S(2), S(6), S(2)) };
        b.Click += onClick;
        return b;
    }

    void UpdateFromContext()
    {
        updating = true;
        lblStatus.Text = ctx.StatusText;
        lblStatus.ForeColor = ctx.HasError ? Color.FromArgb(200, 50, 50) : SystemColors.ControlText;
        lblDetail.Text = ctx.DetailText;
        rbAuto.Checked = ctx.Mode == "auto";
        rbOn.Checked = ctx.Mode == "on";
        rbOff.Checked = ctx.Mode == "off";
        cbStartup.Checked = ctx.StartupEnabled;
        cbStartMenu.Checked = ctx.StartMenuEnabled;
        cbTray.Checked = ctx.TrayEnabled;
        bool apo = ctx.ApoInstalled;
        lblApo.Text = apo ? Lang.T("已安装", "Installed")
                          : Lang.T("未安装：ChannelSwap 需要它才能切换声道，请先下载安装。",
                                   "Not installed: ChannelSwap needs it to swap channels. Please download and install it first.");
        lblApo.ForeColor = apo ? Color.FromArgb(16, 124, 16) : Color.FromArgb(200, 50, 50);
        updating = false;
    }
}

static class ScreenOrientation
{
    const int ENUM_CURRENT_SETTINGS = -1;
    const int DMDO_180 = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY;
        public int dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

    static int Orientation(string device)
    {
        var dm = new DEVMODE();
        dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        return EnumDisplaySettings(device, ENUM_CURRENT_SETTINGS, ref dm) ? dm.dmDisplayOrientation : 0;
    }

    // 接了外接显示器时，主屏不一定是笔记本内屏；外接屏几乎不会倒转 180°，
    // 所以只要有任意一块屏幕倒转就视为笔记本已翻转。
    public static bool IsAnyScreenFlipped()
    {
        foreach (var s in Screen.AllScreens)
            if (Orientation(s.DeviceName) == DMDO_180) return true;
        return false;
    }
}
