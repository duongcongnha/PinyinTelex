using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PinyinTelex
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "PinyinTelex.SingleInstance", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "PinyinTelex.ShowPanel"))
            {
                if (!first) { show.Set(); return; }         // đang chạy rồi: mở bảng của bản đó
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new TrayApp(show, Array.IndexOf(args, "--tray") >= 0)) Application.Run(app);
            }
        }
    }

    sealed class TrayApp : ApplicationContext
    {
        const string SettingsKey = @"Software\PinyinTelex";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static readonly string[] ModeNames = { "Tiếng Việt", "Tiếng Anh (tắt bộ gõ)", "Việt + Pinyin", "Chỉ Pinyin" };

        readonly KeyEngine engine = new KeyEngine(InputMode.Viet);
        readonly KeyboardHook hook;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly PanelForm panel;
        readonly RegisteredWaitHandle showWait;
        readonly ToolStripMenuItem sogouItem, fixItem, startupItem;
        readonly ToolStripMenuItem[] modeItems = new ToolStripMenuItem[4];
        // đợi cửa sổ hiện xong thì mới đọc được phương thức nhập liệu
        readonly System.Windows.Forms.Timer startCheck = new System.Windows.Forms.Timer { Interval = 800 };
        HelpForm help;
        bool hiddenHintShown, unreadableShown;

        const string NoSogou = "Không tìm thấy Sogou. Hãy cài Sogou và thêm vào danh sách phương thức nhập liệu của Windows.";
        const string SelectSogou = "Hãy chọn Sogou làm phương thức nhập liệu chính.";
        const string SogouUnreadable = "Không đọc được trạng thái Anh/Trung của Sogou.";
        const string UseEnglish = "Hãy chọn tiếng Anh (ENG) làm phương thức nhập liệu chính, nếu không app có thể gặp lỗi không dự báo trước.";

        public InputMode Mode { get { return engine.Mode; } }
        public bool Fix { get { return hook.FixAutocomplete; } }
        public bool WithSogou { get { return hook.WithSogou; } }
        public bool ShowPanelAtStart { get; private set; }

        public TrayApp(WaitHandle showRequest, bool startHidden)
        {
            hook = new KeyboardHook(engine);
            hook.ToggleRequested += ToggleEnglish;
            using (var k = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                int m = k.GetValue("InputMode") as int? ?? 0;
                engine.Mode = m >= 0 && m <= 3 ? (InputMode)m : InputMode.Viet;
                hook.FixAutocomplete = (k.GetValue("FixAutocomplete") as int? ?? 1) != 0;
                hook.WithSogou = (k.GetValue("WithSogou") as int? ?? 0) != 0;
                ShowPanelAtStart = (k.GetValue("ShowPanel") as int? ?? 1) != 0;
            }

            var menu = new ContextMenuStrip();
            var open = new ToolStripMenuItem("Bảng điều khiển", null, (s, e) => ShowPanel());
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());
            for (int i = 0; i < 4; i++)
            {
                var mode = (InputMode)i;
                modeItems[i] = new ToolStripMenuItem(ModeNames[i], null, (s, e) => SetMode(mode));
                menu.Items.Add(modeItems[i]);
            }
            sogouItem = new ToolStripMenuItem("Dùng với Sogou", null, (s, e) => SetSogou(!WithSogou));
            menu.Items.Add(sogouItem);
            menu.Items.Add(new ToolStripSeparator());
            fixItem = new ToolStripMenuItem("Sửa lỗi gợi ý (Chrome, Excel)", null, (s, e) => SetFix(!Fix));
            startupItem = new ToolStripMenuItem("Khởi động cùng Windows", null, (s, e) => SetStartup(!RunsAtStartup));
            menu.Items.Add(fixItem);
            menu.Items.Add(startupItem);
            menu.Items.Add("Hướng dẫn sử dụng", null, (s, e) => ShowHelp());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Thoát", null, (s, e) => Quit());

            tray.ContextMenuStrip = menu;
            var beforeClick = Mode;
            tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                beforeClick = Mode;
                NextMode();
            };
            tray.MouseDoubleClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                SetMode(beforeClick);           // lần bấm đầu của cú nhấp đúp đã đổi chế độ, trả lại
                ShowPanel();
            };

            panel = new PanelForm(this);
            var handle = panel.Handle;          // tạo sẵn để gọi BeginInvoke được từ luồng khác
            showWait = ThreadPool.RegisterWaitForSingleObject(showRequest,
                (s, t) => panel.BeginInvoke((Action)ShowPanel), null, Timeout.Infinite, false);
            Refresh();
            tray.Visible = true;
            if (ShowPanelAtStart && !startHidden) ShowPanel();

            hook.ImeUnreadable += () => panel.BeginInvoke((Action)WarnUnreadable);
            startCheck.Tick += (s, e) => { startCheck.Stop(); CheckInputMethod(); };
            startCheck.Start();
        }

        /// <summary>Lúc mở app: bật Sogou thì Sogou phải dùng được, không thì không được đang gõ tiếng Trung.</summary>
        void CheckInputMethod()
        {
            if (!WithSogou) { WarnIfChinese(); return; }
            string error = !InputMethod.SogouAdded ? NoSogou
                : InputMethod.SogouSelected && InputMethod.Of(panel.Handle) == ImeState.Unknown ? SogouUnreadable : null;
            if (error == null) return;
            ApplySogou(false);
            Warn(error);
        }

        void WarnIfChinese()
        {
            if (InputMethod.Current() == ImeState.Chinese) Warn(UseEnglish);
        }

        void WarnUnreadable()
        {
            if (unreadableShown) return;
            unreadableShown = true;
            Warn(SogouUnreadable);
        }

        void Warn(string message)
        {
            const MessageBoxOptions topMost = (MessageBoxOptions)0x40000;       // lỗi có thể hiện lúc đang ở app khác
            MessageBox.Show(message, "PinyinTelex", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, topMost);
        }

        /// <summary>Gọi từ bảng hoặc menu khay, lúc đó app đang ở trên cùng. Có lỗi thì ô không bật.</summary>
        public void SetSogou(bool on)
        {
            string error = !on ? null
                : !InputMethod.SogouAdded ? NoSogou
                : !InputMethod.SogouSelected ? SelectSogou
                : InputMethod.Of(panel.Handle) == ImeState.Unknown ? SogouUnreadable : null;
            ApplySogou(on && error == null);
            if (error != null) Warn(error);
            else if (!on) WarnIfChinese();
        }

        void ApplySogou(bool on)
        {
            hook.WithSogou = on;
            Save("WithSogou", on ? 1 : 0);
            Refresh();
        }

        void ShowPanel()
        {
            panel.Show();
            if (panel.WindowState == FormWindowState.Minimized) panel.WindowState = FormWindowState.Normal;
            panel.Activate();
        }

        public void PanelHidden()
        {
            if (hiddenHintShown) return;
            hiddenHintShown = true;
            tray.ShowBalloonTip(3000, "PinyinTelex vẫn đang chạy", "Nhấp đúp vào biểu tượng này để mở lại bảng.", ToolTipIcon.Info);
        }

        public void Quit() { ExitThread(); }

        /// <summary>Ctrl+Shift: chỉ qua lại Việt và Anh. Đang ở chế độ Pinyin thì về Anh trước.</summary>
        void ToggleEnglish() { SetMode(Mode == InputMode.English ? InputMode.Viet : InputMode.English); }

        void NextMode() { SetMode((InputMode)(((int)Mode + 1) % 4)); }

        public void SetMode(InputMode mode)
        {
            engine.Mode = mode;
            Save("InputMode", (int)mode);
            Refresh();
        }

        public void SetFix(bool on)
        {
            hook.FixAutocomplete = on;
            Save("FixAutocomplete", on ? 1 : 0);
            Refresh();
        }

        public void SetShowPanel(bool on)
        {
            ShowPanelAtStart = on;
            Save("ShowPanel", on ? 1 : 0);
        }

        static void Save(string name, int value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(SettingsKey)) k.SetValue(name, value);
        }

        static string StartupCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        public static bool RunsAtStartup
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && (k.GetValue("PinyinTelex") as string) == StartupCommand;
            }
        }

        public void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("PinyinTelex", StartupCommand); else k.DeleteValue("PinyinTelex", false);
            Refresh();
        }

        void Refresh()
        {
            int m = (int)engine.Mode;
            for (int i = 0; i < 4; i++) modeItems[i].Checked = i == m;
            sogouItem.Checked = WithSogou;
            fixItem.Checked = hook.FixAutocomplete;
            startupItem.Checked = RunsAtStartup;
            tray.Text = "PinyinTelex: " + ModeNames[m];
            panel.Sync();

            var old = tray.Icon;
            tray.Icon = DrawIcon(new[] { "V", "E", "VP", "P" }[m],
                new[] { Color.Firebrick, Color.SteelBlue, Color.Purple, Color.SeaGreen }[m]);
            if (old != null) { Native.DestroyIcon(old.Handle); old.Dispose(); }
        }

        static Icon DrawIcon(string text, Color back)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(back))
            using (var font = new Font("Segoe UI", text.Length > 1 ? 17 : 24, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var center = new StringFormat(StringFormat.GenericTypographic)
            { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.FillRectangle(brush, 0, 0, 32, 32);
                g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, 32, 32), center);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public void ShowHelp()
        {
            if (help == null || help.IsDisposed) help = new HelpForm();
            help.Show();
            if (help.WindowState == FormWindowState.Minimized) help.WindowState = FormWindowState.Normal;
            help.Activate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { startCheck.Dispose(); showWait.Unregister(null); panel.Dispose(); help?.Dispose(); tray.Visible = false; tray.Dispose(); hook.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
