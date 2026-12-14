using System;
using System.Drawing;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CountdownWidget
{
    static class Program
    {
        public static float Scale = 1.0f;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool FlashWindow(IntPtr hWnd, bool bInvert);

        private const string MutexName = "Local\\CountdownWidget_SingleInstance_7B21";

        [STAThread]
        static void Main(string[] args)
        {
            bool createdNew = false;

            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // 已经有一个在跑，不再开新窗口，直接把旧的叫到前面
                    BringExistingToFront();
                    return;
                }

                try
                {
                    SetProcessDPIAware();
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                        Scale = g.DpiX / 96f;
                }
                catch { Scale = 1.0f; }
                if (Scale <= 0) Scale = 1.0f;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new WidgetForm(args.Length > 0 ? string.Join(" ", args) : null));
            }
        }

        static void BringExistingToFront()
        {
            try
            {
                IntPtr h = FindWindow(null, "倒计时");
                if (h == IntPtr.Zero) return;
                ShowWindow(h, 9); // SW_RESTORE
                if (!SetForegroundWindow(h)) FlashWindow(h, true);
            }
            catch { }
        }
    }

    public class WidgetForm : Form
    {
        private TextBox txtInput;
        // 开始按钮已移除：输入后按回车开始
        private Button btnClose;
        private Label lblTime;
        private Label lblHint;
        private Timer tickTimer;
        private Timer flashTimer;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;

        private DateTime? target = null;
        private bool finished = false;
        private bool blinkOn = false;
        private double totalSeconds = 0;   // 本次倒计时总时长，用于算进度
        private double progressRatio = 0;  // 剩余比例 0..1，底部进度条用

        // 当天基准：当天第一次开始倒计时的时刻，进度条按「当前目标 - 当日基准」算比例
        private DateTime? dayBase = null;
        private bool dayFinished = false;
        private bool dayLoaded = false;

        private const string Placeholder = "例：1903 / 18:30 / 45m";
        private bool showingPlaceholder = true;

        private static readonly Color Bg = Color.FromArgb(17, 20, 25);
        private static readonly Color BgFlash = Color.FromArgb(74, 30, 36);
        private static readonly Color TextMain = Color.White;
        private static readonly Color TextDim = Color.FromArgb(153, 255, 255, 255);
        private static readonly Color Red = Color.FromArgb(255, 107, 107);
        private static readonly Color Blue = Color.FromArgb(61, 111, 216);
        private static readonly Color BoxBg = Color.FromArgb(38, 43, 52);

        private string initialExpr;
        private bool dragging;
        private Point dragCursor;
        private Point dragLoc;

        private int opacityPercent = 100;
        private ToolStripMenuItem opacityMenu;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const uint LWA_ALPHA = 0x00000002;

        private static string OpacityFilePath
        {
            get
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CountdownWidget");
                return System.IO.Path.Combine(dir, "opacity.ini");
            }
        }

        private void LoadOpacity()
        {
            try
            {
                if (!System.IO.File.Exists(OpacityFilePath)) return;
                int v;
                if (int.TryParse(System.IO.File.ReadAllText(OpacityFilePath).Trim(), out v))
                {
                    if (v >= 50 && v <= 100) opacityPercent = v;
                }
            }
            catch { }
        }

        private void SaveOpacity()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(OpacityFilePath);
                if (dir != null && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(OpacityFilePath, opacityPercent.ToString());
            }
            catch { }
        }

        // 整体透明度：整窗叠加 alpha，不新增后备位图，内存开销可忽略
        private void ApplyOpacity()
        {
            try
            {
                int ex = GetWindowLong(Handle, GWL_EXSTYLE);
                if (opacityPercent >= 100)
                {
                    // 恢复不透明：撤掉分层样式，让 DWM 圆角与投影重新生效
                    SetWindowLong(Handle, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                    Region = null;
                    ApplyRoundedCorners();
                    return;
                }
                SetWindowLong(Handle, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                byte alpha = (byte)Math.Round(opacityPercent * 255.0 / 100.0);
                SetLayeredWindowAttributes(Handle, 0, alpha, LWA_ALPHA);
                // 分层窗口会丢掉 DWM 圆角，用 Region 补齐
                ApplyRegionRounding();
            }
            catch { }
        }

        private void SetOpacity(int percent)
        {
            if (percent > 100) percent = 100;
            if (percent < 50) percent = 50;
            opacityPercent = percent;
            SaveOpacity();
            ApplyOpacity();
            if (opacityMenu != null)
            {
                foreach (ToolStripItem it in opacityMenu.DropDownItems)
                {
                    ToolStripMenuItem mi = it as ToolStripMenuItem;
                    if (mi != null) mi.Checked = (mi.Text == percent.ToString() + "%");
                }
            }
        }

        private void ShowFromTray()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            try { SetForegroundWindow(Handle); } catch { }
        }

        // 窗口位置记忆文件：%LOCALAPPDATA%\CountdownWidget\pos.ini
        private static string PosFilePath
        {
            get
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CountdownWidget");
                return System.IO.Path.Combine(dir, "pos.ini");
            }
        }

        private void SavePosition()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(PosFilePath);
                if (dir != null && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(PosFilePath,
                    Location.X.ToString() + "," + Location.Y.ToString());
            }
            catch { }
        }

        private static bool TryLoadPosition(out Point pt)
        {
            pt = Point.Empty;
            try
            {
                if (!System.IO.File.Exists(PosFilePath)) return false;
                string s = System.IO.File.ReadAllText(PosFilePath).Trim();
                string[] parts = s.Split(',');
                if (parts.Length != 2) return false;
                int x;
                int y;
                if (!int.TryParse(parts[0], out x)) return false;
                if (!int.TryParse(parts[1], out y)) return false;

                // 位置必须落在当前所有屏幕组成的虚拟桌面内（拔掉副屏后不会跑到屏幕外）
                if (!SystemInformation.VirtualScreen.Contains(new Point(x, y))) return false;

                pt = new Point(x, y);
                return true;
            }
            catch { return false; }
        }

        // 当日基准文件：%LOCALAPPDATA%\CountdownWidget\day.ini，内容 2026-12-10|09:12:30|active
        private static string DayFilePath
        {
            get
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CountdownWidget");
                return System.IO.Path.Combine(dir, "day.ini");
            }
        }

        private void LoadDayBase()
        {
            dayLoaded = true;
            dayBase = null;
            dayFinished = false;
            try
            {
                if (!System.IO.File.Exists(DayFilePath)) return;
                string s = System.IO.File.ReadAllText(DayFilePath).Trim();
                string[] parts = s.Split('|');
                if (parts.Length < 2) return;

                DateTime day;
                if (!DateTime.TryParse(parts[0], out day)) return;
                DateTime t;
                if (!DateTime.TryParse(parts[1], out t)) return;

                dayBase = t;
                dayFinished = parts.Length > 2 && parts[2].Trim().ToLower() == "finished";
                if (day.Date != DateTime.Now.Date) dayBase = null; // 跨天作废
            }
            catch { dayBase = null; dayFinished = false; }
        }

        private void SaveDayBase()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(DayFilePath);
                if (dir != null && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                string state = dayFinished ? "finished" : "active";
                string content = dayBase == null
                    ? ""
                    : dayBase.Value.ToString("yyyy-MM-dd") + "|" + dayBase.Value.ToString("HH:mm:ss") + "|" + state;
                System.IO.File.WriteAllText(DayFilePath, content);
            }
            catch { }
        }

        // 取当天基准：进行中被重新设置则沿用；已响完或跨天则重建
        private void EnsureDayBase(DateTime now)
        {
            if (!dayLoaded) LoadDayBase();

            if (dayBase != null && dayBase.Value.Date == now.Date && !dayFinished)
                return;

            dayBase = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
            dayFinished = false;
            SaveDayBase();
        }

        // 托盘菜单：清掉今日基准，让进度条按"本次时长"从满格重新开始
        private void ResetDayBase()
        {
            dayBase = null;
            dayFinished = true;
            dayLoaded = true;
            SaveDayBase();

            RefreshBarFromDayBase();
            try
            {
                trayIcon.ShowBalloonTip(2000, "倒计时小组件",
                    "今日基准已重置，本次进度条从满格重新开始", ToolTipIcon.None);
            }
            catch { }
        }

        // 按当前 dayBase 重算进度条（不改倒计时本身）
        private void RefreshBarFromDayBase()
        {
            if (!finished && target != null)
            {
                DateTime now = DateTime.Now;
                double remain = (target.Value - now).TotalSeconds;
                if (remain > 0.5)
                {
                    double denom = remain;
                    if (dayBase != null && !dayFinished)
                    {
                        double span = (target.Value - dayBase.Value).TotalSeconds;
                        if (span > 1.0) denom = span;
                    }
                    totalSeconds = denom;
                    progressRatio = Math.Max(0.0, Math.Min(1.0, remain / denom));
                    InvalidateBar();
                }
            }
            UpdateHint();
        }

        // 托盘菜单：手动指定今日基准时刻（避免误点"重置"后无法复原）
        private void EditDayBase()
        {
            if (!dayLoaded) LoadDayBase();
            DateTime now = DateTime.Now;
            string cur = (dayBase != null && dayBase.Value.Date == now.Date)
                ? dayBase.Value.ToString("HH:mm")
                : now.ToString("HH:mm");

            string input = PromptDayBase(cur);
            if (input == null) return;

            input = input.Trim();
            if (input.Length == 0) { ResetDayBase(); return; }

            DateTime? parsed = ParseClock(input, now);
            if (parsed == null)
            {
                try { trayIcon.ShowBalloonTip(2500, "倒计时小组件", "格式没看懂，请输入 09:00 或 900", ToolTipIcon.None); }
                catch { }
                return;
            }

            dayBase = parsed.Value;
            dayFinished = false;
            dayLoaded = true;
            SaveDayBase();
            RefreshBarFromDayBase();
            try { trayIcon.ShowBalloonTip(2000, "倒计时小组件", "今日基准已改为 " + dayBase.Value.ToString("HH:mm"), ToolTipIcon.None); }
            catch { }
        }

        private DateTime? ParseClock(string s, DateTime now)
        {
            int h, mi;
            Match m = Regex.Match(s, @"^(\d{1,2})[:\uFF1A](\d{1,2})$");
            if (m.Success)
            {
                h = int.Parse(m.Groups[1].Value);
                mi = int.Parse(m.Groups[2].Value);
            }
            else if (Regex.IsMatch(s, @"^\d{4}$"))
            {
                h = int.Parse(s.Substring(0, 2)); mi = int.Parse(s.Substring(2, 2));
            }
            else if (Regex.IsMatch(s, @"^\d{3}$"))
            {
                h = int.Parse(s.Substring(0, 1)); mi = int.Parse(s.Substring(1, 2));
            }
            else return null;

            if (h > 23 || mi > 59) return null;
            return new DateTime(now.Year, now.Month, now.Day, h, mi, 0);
        }

        private string PromptDayBase(string cur)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = "修改今日基准";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterScreen;
                dlg.TopMost = true;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ClientSize = new Size(S(320), S(116));
                dlg.BackColor = Bg;
                dlg.ForeColor = TextMain;
                dlg.Font = new Font("Microsoft YaHei UI", 8.5f);

                Label lb = new Label();
                lb.Text = "今天的基准时刻（如 09:00；留空 = 清除基准）";
                lb.ForeColor = TextDim;
                lb.SetBounds(S(14), S(12), S(292), S(20));
                dlg.Controls.Add(lb);

                TextBox tb = new TextBox();
                tb.Text = cur;
                tb.BackColor = BoxBg;
                tb.ForeColor = TextMain;
                tb.BorderStyle = BorderStyle.FixedSingle;
                tb.SetBounds(S(14), S(38), S(150), S(28));
                dlg.Controls.Add(tb);

                Button ok = new Button();
                ok.Text = "确定";
                ok.DialogResult = DialogResult.OK;
                ok.FlatStyle = FlatStyle.Flat;
                ok.BackColor = BoxBg;
                ok.ForeColor = TextMain;
                ok.FlatAppearance.BorderSize = 0;
                ok.SetBounds(S(176), S(38), S(60), S(28));
                dlg.Controls.Add(ok);

                Button cancel = new Button();
                cancel.Text = "取消";
                cancel.DialogResult = DialogResult.Cancel;
                cancel.FlatStyle = FlatStyle.Flat;
                cancel.BackColor = BoxBg;
                cancel.ForeColor = TextDim;
                cancel.FlatAppearance.BorderSize = 0;
                cancel.SetBounds(S(244), S(38), S(60), S(28));
                dlg.Controls.Add(cancel);

                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;

                return dlg.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }

        private void UpdateHint()
        {
            if (target == null || finished) return;
            string s = "目标 " + target.Value.ToString("MM-dd HH:mm:ss");
            if (dayBase != null && !dayFinished)
                s += " · 今日" + dayBase.Value.ToString("HH:mm") + "起算";
            lblHint.ForeColor = TextDim;
            lblHint.Text = s;
        }

        private void ApplyRoundedCorners()
        {
            try
            {
                int pref = 2; // DWMWCP_ROUND
                int hr = DwmSetWindowAttribute(Handle, 33, ref pref, 4);
                if (hr == 0) return;
            }
            catch { }

            ApplyRegionRounding();
        }

        // 自绘圆角裁剪（老系统或分层窗口下 DWM 圆角失效时使用）
        private void ApplyRegionRounding()
        {
            try
            {
                int r = S(12);
                int w = Width;
                int h = Height;
                using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    gp.AddArc(0, 0, r, r, 180, 90);
                    gp.AddArc(w - r - 1, 0, r, r, 270, 90);
                    gp.AddArc(w - r - 1, h - r - 1, r, r, 0, 90);
                    gp.AddArc(0, h - r - 1, r, r, 90, 90);
                    gp.CloseFigure();
                    Region = new Region(gp);
                }
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundedCorners();
            ApplyOpacity();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        private static int S(int v) { return (int)Math.Round(v * Program.Scale); }
        private static float FS(float v) { return v * Program.Scale; }

        public WidgetForm(string initialExpr)
        {
            this.initialExpr = initialExpr;
            Text = "倒计时";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(320), S(158));
            BackColor = Bg;
            ShowInTaskbar = false;
            TopMost = false;
            DoubleBuffered = true;

            LoadOpacity();

            Font inputFont = new Font("Microsoft YaHei UI", 9f);

            txtInput = new TextBox();
            txtInput.BorderStyle = BorderStyle.None;
            txtInput.BackColor = BoxBg;
            txtInput.ForeColor = TextDim;
            txtInput.Font = inputFont;
            txtInput.Text = Placeholder;
            txtInput.SetBounds(S(14), S(16), S(248), S(26));
            txtInput.GotFocus += delegate
            {
                if (showingPlaceholder)
                {
                    txtInput.Text = "";
                    txtInput.ForeColor = TextMain;
                    showingPlaceholder = false;
                }
            };
            txtInput.LostFocus += delegate
            {
                if (txtInput.Text.Trim().Length == 0)
                {
                    txtInput.Text = Placeholder;
                    txtInput.ForeColor = TextDim;
                    showingPlaceholder = true;
                }
            };
            txtInput.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { StartCountdown(); e.SuppressKeyPress = true; }
            };
            Controls.Add(txtInput);

            btnClose = new Button();
            btnClose.Text = "✕";
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.BackColor = Bg;
            btnClose.ForeColor = TextDim;
            btnClose.Font = inputFont;
            btnClose.SetBounds(S(276), S(13), S(30), S(28));
            btnClose.Click += delegate { SavePosition(); Hide(); };
            Controls.Add(btnClose);

            lblTime = new Label();
            lblTime.Text = "00:00:00";
            lblTime.Font = new Font("Consolas", 36f, FontStyle.Bold);
            lblTime.ForeColor = TextMain;
            lblTime.BackColor = Color.Transparent;
            lblTime.TextAlign = ContentAlignment.MiddleCenter;
            lblTime.SetBounds(S(2), S(36), S(316), S(66));
            Controls.Add(lblTime);

            lblHint = new Label();
            lblHint.Text = "输入时间后按回车开始";
            lblHint.Font = new Font("Microsoft YaHei UI", 7.5f);
            lblHint.ForeColor = TextDim;
            lblHint.BackColor = Color.Transparent;
            lblHint.TextAlign = ContentAlignment.MiddleCenter;
            lblHint.SetBounds(S(4), S(116), S(312), S(18));
            Controls.Add(lblHint);

            tickTimer = new Timer();
            tickTimer.Interval = 250;
            tickTimer.Tick += delegate { OnTick(); };

            flashTimer = new Timer();
            flashTimer.Interval = 450;
            flashTimer.Tick += delegate { OnFlash(); };

            // 托盘图标：任务栏按钮已隐藏，靠它找回窗口和退出
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("显示窗口", null, delegate { ShowFromTray(); });
            trayMenu.Items.Add("修改今日基准", null, delegate { EditDayBase(); });
            trayMenu.Items.Add("重置今日基准", null, delegate { ResetDayBase(); });

            opacityMenu = new ToolStripMenuItem("窗口透明度");
            int[] percents = new int[] { 100, 75, 50 };
            foreach (int pc in percents)
            {
                int p0 = pc;
                ToolStripMenuItem it = new ToolStripMenuItem(pc.ToString() + "%", null,
                    delegate { SetOpacity(p0); });
                it.Checked = (pc == opacityPercent);
                opacityMenu.DropDownItems.Add(it);
            }
            trayMenu.Items.Add(opacityMenu);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, delegate
            {
                trayIcon.Visible = false;
                Close();
            });

            trayIcon = new NotifyIcon();
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Text = "倒计时小组件";
            try { trayIcon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { trayIcon.Icon = SystemIcons.Application; }
            trayIcon.DoubleClick += delegate { ShowFromTray(); };
            trayIcon.Visible = true;

            MouseEventHandler onDown = delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    dragging = true;
                    dragCursor = Cursor.Position;
                    dragLoc = Location;
                    Capture = true;
                }
            };
            MouseEventHandler onMove = delegate
            {
                if (!dragging) return;
                Point p = Cursor.Position;
                Location = new Point(dragLoc.X + (p.X - dragCursor.X), dragLoc.Y + (p.Y - dragCursor.Y));
            };
            MouseEventHandler onUp = delegate
            {
                if (dragging)
                {
                    dragging = false;
                    SavePosition();
                }
            };

            this.MouseDown += onDown;
            this.MouseMove += onMove;
            this.MouseUp += onUp;
            lblTime.MouseDown += onDown;
            lblTime.MouseMove += onMove;
            lblTime.MouseUp += onUp;
            lblHint.MouseDown += onDown;
            lblHint.MouseMove += onMove;
            lblHint.MouseUp += onUp;

            this.FormClosing += delegate { SavePosition(); };
            this.FormClosed += delegate
            {
                try { trayIcon.Visible = false; trayIcon.Dispose(); trayMenu.Dispose(); }
                catch { }
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // 句柄可能在构造函数里就已创建，这里再应用一次存档的透明度
            ApplyOpacity();

            // 优先恢复上次的位置（自动跟随上次所在的那块屏）；没有记录或已不在任何屏幕内时回到主屏右下角
            Point saved;
            if (TryLoadPosition(out saved))
            {
                Location = saved;
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.Right - Width - S(36), wa.Bottom - Height - S(36));
            }

            // 只有参数确实是合法时间才自动开始，避免把无关内容显示成程序路径
            if (!string.IsNullOrEmpty(initialExpr))
            {
                string expr = initialExpr.Trim();
                if (ParseTarget(expr, DateTime.Now) != null)
                {
                    txtInput.Text = expr;
                    showingPlaceholder = false;
                    txtInput.ForeColor = TextMain;
                    StartCountdown();
                }
            }
        }

        private void StartCountdown()
        {
            string raw = (txtInput.Text ?? "").Trim();
            if (raw == Placeholder) raw = "";

            DateTime now = DateTime.Now;
            DateTime? t = ParseTarget(raw, now);

            if (t == null)
            {
                lblHint.Text = "没看懂，试试 1903 / 18:30 / 45m";
                lblHint.ForeColor = Red;
                return;
            }
            if (t.Value <= now)
            {
                lblHint.Text = "这个时间已经过去了";
                lblHint.ForeColor = Red;
                return;
            }

            target = t;
            finished = false;
            blinkOn = false;
            flashTimer.Stop();
            BackColor = Bg;

            // 进度条分母：优先按「当前目标 - 当天首次开始时刻」，避免重新设置时进度条整条回满
            EnsureDayBase(now);
            double denom = Math.Max(0.001, (t.Value - now).TotalSeconds);
            if (dayBase != null && !dayFinished)
            {
                double daySpan = (t.Value - dayBase.Value).TotalSeconds;
                if (daySpan > 1.0) denom = daySpan;
            }
            totalSeconds = denom;
            progressRatio = Math.Max(0.0, Math.Min(1.0, (t.Value - now).TotalSeconds / denom));
            lblTime.ForeColor = TextMain;
            lblTime.Font = new Font("Consolas", 36f, FontStyle.Bold);
            lblHint.ForeColor = TextDim;
            UpdateHint();
            tickTimer.Start();
            OnTick();
        }

        private DateTime? ParseTarget(string raw, DateTime now)
        {
            if (raw.Length == 0) return null;

            // 4 位数字视为 HHMM（如 1903 = 19:03），3 位视为 HMM（如 930 = 9:30）
            if (Regex.IsMatch(raw, @"^\d{4}$"))
            {
                int hh4 = int.Parse(raw.Substring(0, 2));
                int mm4 = int.Parse(raw.Substring(2, 2));
                if (hh4 < 24 && mm4 < 60)
                {
                    DateTime t4 = new DateTime(now.Year, now.Month, now.Day, hh4, mm4, 0);
                    if (t4 <= now) t4 = t4.AddDays(1);
                    return t4;
                }
            }

            if (Regex.IsMatch(raw, @"^\d{3}$"))
            {
                int hh3 = int.Parse(raw.Substring(0, 1));
                int mm3 = int.Parse(raw.Substring(1, 2));
                if (hh3 < 24 && mm3 < 60)
                {
                    DateTime t3 = new DateTime(now.Year, now.Month, now.Day, hh3, mm3, 0);
                    if (t3 <= now) t3 = t3.AddDays(1);
                    return t3;
                }
            }

            // 其余纯数字：按分钟数
            if (Regex.IsMatch(raw, @"^\d+$"))
                return now.AddMinutes(double.Parse(raw));

            Match m = Regex.Match(raw, @"^(\d+(?:\.\d+)?)\s*(m|min|mins|minute|minutes|分钟|分)$", RegexOptions.IgnoreCase);
            if (m.Success) return now.AddMinutes(double.Parse(m.Groups[1].Value));

            m = Regex.Match(raw, @"^(\d+(?:\.\d+)?)\s*(s|sec|secs|second|seconds|秒)$", RegexOptions.IgnoreCase);
            if (m.Success) return now.AddSeconds(double.Parse(m.Groups[1].Value));

            m = Regex.Match(raw, @"^(\d+(?:\.\d+)?)\s*(h|hr|hrs|hour|hours|小时|时)$", RegexOptions.IgnoreCase);
            if (m.Success) return now.AddHours(double.Parse(m.Groups[1].Value));

            m = Regex.Match(raw, @"^(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})[ T]+(\d{1,2}):(\d{1,2})(?::(\d{1,2}))?$");
            if (m.Success)
            {
                int ss = m.Groups[6].Success ? int.Parse(m.Groups[6].Value) : 0;
                try
                {
                    return new DateTime(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value),
                                        int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value), ss);
                }
                catch { return null; }
            }

            m = Regex.Match(raw, @"^(\d{1,2}):(\d{1,2})(?::(\d{1,2}))?$");
            if (m.Success)
            {
                int ss = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
                try
                {
                    DateTime t2 = new DateTime(now.Year, now.Month, now.Day,
                                               int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), ss);
                    if (t2 <= now) t2 = t2.AddDays(1);
                    return t2;
                }
                catch { return null; }
            }

            return null;
        }

        private void OnTick()
        {
            if (target == null || finished) return;

            TimeSpan span = target.Value - DateTime.Now;
            if (span.TotalSeconds <= 0)
            {
                finished = true;
                tickTimer.Stop();
                progressRatio = 0;
                InvalidateBar();
                // 本轮结束：标记当日基准作废，下一轮重新起算
                dayFinished = true;
                SaveDayBase();
                lblTime.Font = new Font("Microsoft YaHei UI", 25f, FontStyle.Bold);
                lblTime.Text = "时间到";
                lblHint.Text = "倒计时结束";
                flashTimer.Start();
                try { SystemSounds.Exclamation.Play(); } catch { }
                return;
            }

            progressRatio = Math.Max(0.0, Math.Min(1.0, span.TotalSeconds / totalSeconds));
            InvalidateBar();

            long total = (long)Math.Floor(span.TotalSeconds);
            int d = (int)(total / 86400);
            int h = (int)((total % 86400) / 3600);
            int mi = (int)((total % 3600) / 60);
            int s = (int)(total % 60);

            string text = d > 0
                ? string.Format("{0}天 {1:00}:{2:00}:{3:00}", d, h, mi, s)
                : string.Format("{0:00}:{1:00}:{2:00}", h, mi, s);

            float fs = d > 0 ? 28f : 36f;
            if (Math.Abs(lblTime.Font.Size - fs) > 0.5f)
                lblTime.Font = new Font("Consolas", fs, FontStyle.Bold);

            if (lblTime.Text != text) lblTime.Text = text;
        }

        private int BarHeight()
        {
            return Math.Max(2, S(10));
        }

        private void InvalidateBar()
        {
            int h = BarHeight();
            Invalidate(new Rectangle(0, ClientSize.Height - h, ClientSize.Width, h));
        }

        // 底部进度条：靠右对齐，宽度 = 剩余时间占本次总时长的比例；
        // 随剩余时间减少，左端从左往右退（从左往右收缩）
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (progressRatio <= 0) return;

            int h = BarHeight();
            int w = (int)Math.Round(ClientSize.Width * Math.Min(1.0, progressRatio));
            if (w <= 0) return;

            using (SolidBrush br = new SolidBrush(Blue))
                e.Graphics.FillRectangle(br, ClientSize.Width - w, ClientSize.Height - h, w, h);
        }

        private void OnFlash()
        {
            blinkOn = !blinkOn;
            if (blinkOn)
            {
                BackColor = BgFlash;
                lblTime.ForeColor = Red;
            }
            else
            {
                BackColor = Bg;
                lblTime.ForeColor = TextMain;
            }
        }
    }
}
