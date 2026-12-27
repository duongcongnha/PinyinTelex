using System;
using System.Drawing;
using System.Windows.Forms;

namespace PinyinTelex
{
    /// <summary>Bảng điều khiển. Đóng cửa sổ chỉ ẩn xuống khay, bộ gõ vẫn chạy.</summary>
    sealed class PanelForm : Form
    {
        readonly TrayApp app;
        readonly CheckBox fix, sogou, startup, showPanel, update;
        readonly RadioButton[] modes = new RadioButton[4];
        bool loading;

        public PanelForm(TrayApp app)
        {
            this.app = app;
            SuspendLayout();
            Text = "PinyinTelex " + Updater.Current;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            var root = Column();
            root.Padding = new Padding(12);

            var modeBox = Column();
            for (int i = 0; i < 4; i++)
            {
                var mode = (InputMode)i;
                var r = modes[i] = new RadioButton { Text = TrayApp.ModeNames[i], AutoSize = true };
                r.CheckedChanged += (s, e) => { if (!loading && r.Checked) app.SetMode(mode); };
                modeBox.Controls.Add(r);
            }
            modeBox.Controls.Add(sogou = Check("Dùng với Sogou", () => app.SetSogou(sogou.Checked)));
            modeBox.Controls.Add(new Label
            {
                Text = "Ctrl+Shift: chuyển Việt / Anh\nCtrl+Alt+Shift+1…5: chọn nhanh theo thứ tự trên",
                AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3)
            });
            root.Controls.Add(Group("Chế độ gõ", modeBox));

            var options = Column();
            options.Controls.Add(fix = Check("Sửa lỗi gợi ý (Chrome, Excel)", () => app.SetFix(fix.Checked)));
            options.Controls.Add(startup = Check("Khởi động cùng Windows", () => app.SetStartup(startup.Checked)));
            options.Controls.Add(showPanel = Check("Hiện bảng này khi mở app", () => app.SetShowPanel(showPanel.Checked)));
            options.Controls.Add(update = Check("Tự động cập nhật", () => app.SetAutoUpdate(update.Checked)));
            Button checkNow = null;
            checkNow = Button("Kiểm tra cập nhật", async () =>
            {
                checkNow.Enabled = false;
                await app.CheckUpdateNow();
                if (!checkNow.IsDisposed) checkNow.Enabled = true;
            });
            options.Controls.Add(checkNow);
            root.Controls.Add(Group("Tùy chọn", options));

            var test = new TextBox { Width = 330, Margin = new Padding(6) };
            var testBox = Column();
            testBox.Controls.Add(test);
            root.Controls.Add(Group("Gõ thử", testBox));

            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 8, 0, 0) };
            buttons.Controls.Add(Button("Hướng dẫn", app.ShowHelp));
            buttons.Controls.Add(Button("Thoát hẳn", app.Quit));
            var close = Button("Đóng", Close);
            buttons.Controls.Add(close);
            root.Controls.Add(buttons);

            Controls.Add(root);
            ActiveControl = test;
            ResumeLayout(true);
        }

        static TableLayoutPanel Column()
        {
            return new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        }

        static GroupBox Group(string title, Control content)
        {
            var g = new GroupBox
            {
                Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Padding = new Padding(8, 4, 8, 4)
            };
            content.Dock = DockStyle.Fill;
            g.Controls.Add(content);
            return g;
        }

        CheckBox Check(string text, Action changed)
        {
            var c = new CheckBox { Text = text, AutoSize = true };
            c.CheckedChanged += (s, e) => { if (!loading) changed(); };
            return c;
        }

        static Button Button(string text, Action click)
        {
            var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 30) };
            b.Click += (s, e) => click();
            return b;
        }

        public void Sync()
        {
            loading = true;
            for (int i = 0; i < 4; i++) modes[i].Checked = i == (int)app.Mode;
            fix.Checked = app.Fix;
            sogou.Checked = app.WithSogou;
            startup.Checked = TrayApp.RunsAtStartup;
            showPanel.Checked = app.ShowPanelAtStart;
            update.Checked = app.AutoUpdate;
            loading = false;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); app.PanelHidden(); }
            base.OnFormClosing(e);
        }
    }
}
