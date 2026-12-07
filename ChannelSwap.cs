// ChannelSwap: 后台小工具，通过 Equalizer APO 交换左右声道。
// 可在屏幕倒转 180°（帐篷/翻转模式）时自动交换。
// 没有托盘图标：从开始菜单或双击 exe 再次启动即可打开设置窗口。
// 编译: csc /target:winexe /codepage:65001 /optimize /win32icon:assets\ChannelSwap.ico
//           /resource:assets\ChannelSwap.ico,ChannelSwap.ico /out:ChannelSwap.exe ChannelSwap.cs
using System;
using System.Diagnostics;
using System.Drawing;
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

class SwapContext : ApplicationContext
{
    const string AppRegKey = @"Software\ChannelSwap";
    const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string SwapFileName = "channelswap.txt";
    const string IncludeLine = "Include: " + SwapFileName;
    const string ApoDownloadUrl = "https://sourceforge.net/projects/equalizerapo/";

    const string ApoGuideText =
        "安装 Equalizer APO：\n\n" +
        "1. 点「下载 Equalizer APO」，在打开的 SourceForge 页面点绿色的 Download 按钮，下载 64 位安装包（EqualizerAPO-x64-….exe）。请只从 SourceForge 下载，不要用第三方下载站。\n\n" +
        "2. 运行安装包，一路默认下一步。\n\n" +
        "3. 安装结束时会弹出 Device Selector：在「播放设备」里只勾选笔记本自带的扬声器（一般是「扬声器 | Realtek(R) Audio」，状态里写着“默认设备”）。不要勾选耳机、蓝牙耳机和各种虚拟声卡；底部的「故障排除选项」保持不勾选。点确定。\n\n" +
        "4. 按提示重启电脑，然后再打开 ChannelSwap。\n\n" +
        "5.（推荐）如果觉得音量变小：开始菜单 → Equalizer APO → Editor 打开 config.txt，删掉 “Preamp: -6 dB” 和 “Include: example.txt” 两行后保存。\n\n" +
        "以后想更换设备：开始菜单 → Equalizer APO → Configurator。";

    readonly string configDirOverride;
    readonly Control invoker;
    readonly System.Windows.Forms.Timer timer;
    SettingsForm form;
    string mode;          // "auto" | "on" | "off"
    bool? applied;        // state last written to Equalizer APO
    bool flipped;
    string lastError;
    string lastSignature;

    public event EventHandler StateChanged;

    public SwapContext(string configDirOverride, EventWaitHandle showEvent, bool showNow)
    {
        this.configDirOverride = configDirOverride;
        mode = LoadMode();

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
        if (showNow) ShowSettings();
    }

    // ---------- 状态（给设置窗口用） ----------

    public string Mode { get { return mode; } }
    public bool Flipped { get { return flipped; } }
    public string LastError { get { return lastError; } }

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
        get { return lastError != null ? "出错了" : applied == true ? "左右声道：已交换" : "左右声道：正常"; }
    }

    public string DetailText
    {
        get
        {
            string screen = flipped ? "屏幕当前已倒转 180°" : "屏幕当前为正常方向";
            string m = mode == "auto" ? "自动模式" : mode == "on" ? "手动：始终交换" : "手动：不交换";
            return m + " · " + screen + (lastError != null ? "\n" + lastError : "");
        }
    }

    void OnDisplayChanged(object sender, EventArgs e) { Refresh(); }

    public void SetMode(string newMode)
    {
        mode = newMode;
        using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) k.SetValue("Mode", mode);
        Refresh();
    }

    static string LoadMode()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey))
        {
            var v = k == null ? null : k.GetValue("Mode") as string;
            return v == "on" || v == "off" ? v : "auto";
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
                if (lastError != ex.Message)
                {
                    lastError = ex.Message;
                    // 没开设置窗口时没有别的地方能提示，弹一次对话框（同样的错误不重复弹）
                    // 启动时会先 Refresh 再开窗口，所以到执行时再判断窗口是否已打开
                    if (form == null)
                        invoker.BeginInvoke(new Action(() => { if (form == null) ShowErrorDialog(ex.Message); }));
                }
            }
        }

        string sig = mode + "|" + applied + "|" + flipped + "|" + lastError;
        if (sig != lastSignature)
        {
            lastSignature = sig;
            var h = StateChanged;
            if (h != null) h(this, EventArgs.Empty);
        }
    }

    public void ShowSettings()
    {
        if (form == null || form.IsDisposed)
        {
            form = new SettingsForm(this);
            form.FormClosed += (s, e) => form = null;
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
            throw new InvalidOperationException("没有找到 Equalizer APO（" + dir + "）。请先安装 Equalizer APO，并在 Device Selector 里勾选笔记本扬声器。");

        string swapPath = Path.Combine(dir, SwapFileName);
        string content = "# 由 ChannelSwap 自动生成，请勿手动编辑\r\n" + (swap ? "Copy: L=R R=L\r\n" : "# 当前未交换声道\r\n");
        try
        {
            File.WriteAllText(swapPath, content, new UTF8Encoding(false));
            EnsureIncluded(Path.Combine(dir, "config.txt"));
        }
        catch (UnauthorizedAccessException)
        {
            throw new InvalidOperationException("没有写入权限：" + dir + "。请给当前用户该文件夹的修改权限，或以管理员身份运行一次。");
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
        if (ApoInstalled)
        {
            MessageBox.Show(message, "ChannelSwap 无法切换声道", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (MessageBox.Show(message + "\n\n现在打开 Equalizer APO 的下载页面吗？", "ChannelSwap 无法切换声道",
                MessageBoxButtons.YesNo, MessageBoxIcon.Error) == DialogResult.Yes)
            OpenApoDownload();
    }

    public void OpenApoDownload()
    {
        try { Process.Start(ApoDownloadUrl); }
        catch (Exception ex) { MessageBox.Show("无法打开浏览器：" + ex.Message + "\n\n请手动访问：" + ApoDownloadUrl, "ChannelSwap"); }
    }

    public void ShowApoGuide(IWin32Window owner)
    {
        if (MessageBox.Show(owner, ApoGuideText + "\n\n现在打开下载页面吗？", "Equalizer APO 安装教程",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            OpenApoDownload();
    }

    public void OpenConfigDir()
    {
        string dir = ConfigDir();
        if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
        else MessageBox.Show("没有找到 Equalizer APO 配置文件夹：\n" + dir, "ChannelSwap");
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
        catch (Exception ex) { MessageBox.Show("无法更新开始菜单快捷方式：" + ex.Message, "ChannelSwap"); }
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
        t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "ChannelSwap 设置" });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        Marshal.FinalReleaseComObject(sc);
        Marshal.FinalReleaseComObject(shell);
    }

    public void ExitApp()
    {
        timer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        try { Apply(false); } catch { }
        if (form != null) form.Close();
        invoker.Dispose();
        ExitThread();
    }
}

class SettingsForm : Form
{
    readonly SwapContext ctx;
    readonly Label lblStatus, lblDetail, lblApo;
    readonly RadioButton rbAuto, rbOn, rbOff;
    readonly CheckBox cbStartup, cbStartMenu;
    readonly float scale;
    bool updating;

    public SettingsForm(SwapContext ctx)
    {
        this.ctx = ctx;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;

        Text = "ChannelSwap";
        Icon = SwapContext.AppIcon;
        Font = new Font("Microsoft YaHei UI", 9f);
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
        int textWidth = S(400);

        lblStatus = new Label { AutoSize = true, Font = new Font(Font.FontFamily, 13f, FontStyle.Bold) };
        lblDetail = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(textWidth, 0), Margin = new Padding(S(3), 0, S(3), S(12)) };
        root.Controls.Add(lblStatus);
        root.Controls.Add(lblDetail);

        root.Controls.Add(new Label { Text = "模式", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        rbAuto = AddRadio(root, "自动：屏幕倒转 180° 时交换（推荐）", "auto");
        rbOn = AddRadio(root, "始终交换左右声道", "on");
        rbOff = AddRadio(root, "不交换", "off");

        root.Controls.Add(new Label { Text = "选项", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(S(3), S(12), S(3), S(3)) });
        cbStartup = new CheckBox { Text = "开机自动启动（在后台运行，不显示窗口）", AutoSize = true, Margin = new Padding(S(16), S(2), S(3), S(2)) };
        cbStartup.CheckedChanged += (s, e) => { if (!updating) ctx.SetStartup(cbStartup.Checked); };
        cbStartMenu = new CheckBox { Text = "在开始菜单中显示", AutoSize = true, Margin = new Padding(S(16), S(2), S(3), S(2)) };
        cbStartMenu.CheckedChanged += (s, e) => { if (!updating) ctx.SetStartMenu(cbStartMenu.Checked); };
        root.Controls.Add(cbStartup);
        root.Controls.Add(cbStartMenu);

        root.Controls.Add(new Label { Text = "Equalizer APO（必需）", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(S(3), S(12), S(3), S(3)) });
        lblApo = new Label { AutoSize = true, MaximumSize = new Size(textWidth, 0), Margin = new Padding(S(16), S(2), S(3), S(2)) };
        root.Controls.Add(lblApo);
        var links = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(S(13), 0, 0, 0) };
        var lnkDownload = new LinkLabel { Text = "下载 Equalizer APO", AutoSize = true };
        lnkDownload.LinkClicked += (s, e) => ctx.OpenApoDownload();
        var lnkGuide = new LinkLabel { Text = "安装教程", AutoSize = true };
        lnkGuide.LinkClicked += (s, e) => ctx.ShowApoGuide(this);
        links.Controls.Add(lnkDownload);
        links.Controls.Add(lnkGuide);
        root.Controls.Add(links);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, S(16), 0, 0) };
        var btnApo = MakeButton("打开 APO 配置文件夹", (s, e) => ctx.OpenConfigDir());
        var btnExit = MakeButton("退出（恢复正常声道）", (s, e) =>
        {
            if (MessageBox.Show(this, "退出后左右声道会恢复正常，也不会再随屏幕方向自动切换。\n确定退出 ChannelSwap 吗？", "ChannelSwap",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                ctx.ExitApp();
        });
        var btnClose = MakeButton("关闭窗口", (s, e) => Close());
        buttons.Controls.Add(btnApo);
        buttons.Controls.Add(btnExit);
        buttons.Controls.Add(btnClose);
        root.Controls.Add(buttons);
        CancelButton = btnClose;

        root.Controls.Add(new Label
        {
            Text = "关闭窗口后 ChannelSwap 会继续在后台运行。想再打开这个窗口，从开始菜单或双击 ChannelSwap.exe 即可。",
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

    RadioButton AddRadio(Control parent, string text, string mode)
    {
        var rb = new RadioButton { Text = text, AutoSize = true, Margin = new Padding(S(16), S(2), S(3), S(2)) };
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
        lblStatus.ForeColor = ctx.LastError != null ? Color.FromArgb(200, 50, 50) : SystemColors.ControlText;
        lblDetail.Text = ctx.DetailText;
        rbAuto.Checked = ctx.Mode == "auto";
        rbOn.Checked = ctx.Mode == "on";
        rbOff.Checked = ctx.Mode == "off";
        cbStartup.Checked = ctx.StartupEnabled;
        cbStartMenu.Checked = ctx.StartMenuEnabled;
        bool apo = ctx.ApoInstalled;
        lblApo.Text = apo ? "已安装" : "未安装：ChannelSwap 需要它才能切换声道，请先下载安装。";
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
