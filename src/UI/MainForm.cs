using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    sealed class MainForm : Form
    {
        readonly AppState app;
        readonly FlatButton startStop = new FlatButton("▶  Start GIMX", Theme.Ok) { Width = 170, Height = 42 };
        readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
        readonly DrivePage drive;
        readonly ProfilePage profile;
        readonly LogPage log;
        readonly DashboardPage dashboard;
        readonly FfbPage ffbPage;
        readonly LedsPage ledsPage;
        readonly SettingsPage settings;
        readonly SideNav nav = new SideNav { Dock = DockStyle.Fill };
        readonly StatusBlock statusBlock = new StatusBlock { Dock = DockStyle.Bottom, Height = 132 };
        readonly Label pageTitle = new SmoothLabel { AutoSize = true, Font = Theme.PageTitle, ForeColor = Theme.Text, BackColor = Theme.Back };
        readonly Label pageSub = new SmoothLabel { AutoSize = true, Font = Theme.Body, ForeColor = Theme.Muted, BackColor = Theme.Back, UseMnemonic = false };
        static readonly string[] PageNames = { "Drive", "Dashboard", "GT7 FFB", "Wheel LEDs", "Settings", "Log" };
        static readonly string[] PageSubs = {
            "Start GIMX and see your wheel and pedals live.",
            "Live data from Gran Turismo 7.",
            "The strength of GT7's force feedback per car, and extra effects from GT7's telemetry.",
            "The LEDs and display of a Fanatec wheel on this PC.",
            "Your GIMX profile, the connection and the app.",
            "Everything GIMX and GIMX Cockpit report." };
        const int PDrive = 0, PDashboard = 1, PFfb = 2, PLeds = 3, PSettings = 4, PLog = 5;
        readonly Control[] pages;
        readonly Timer timer = new Timer { Interval = 33 };
        readonly Label inputWarning = Theme.MakeLabel("", Theme.Small, Theme.Warn);
        readonly LinkLabel updateLink = new LinkLabel { AutoSize = true, Visible = false, Font = Theme.Bold, LinkColor = Theme.Accent,
                                                         ActiveLinkColor = Theme.Text, VisitedLinkColor = Theme.Accent, BackColor = Theme.Back };
        string updateUrl;
        int statusTick;

        // WS_EX_COMPOSITED: Windows draws the whole window, children included, into one buffer and shows it at once.
        // Without it the many live values (20 updates a second) flicker, each control erasing and redrawing on screen.
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; }
        }

        public MainForm(AppState state, string startupNote)
        {
            app = state;
            Text = "GIMX Cockpit";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ClientSize = new Size(1440, 900);
            MinimumSize = new Size(1180, 760);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            // side menu with the status of GIMX, GT7 and the wheel at the bottom
            var side = new Panel { Dock = DockStyle.Left, Width = 220, BackColor = Theme.Side, Padding = new Padding(0, 0, 1, 0) };
            side.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height); };
            var statusHost = new Panel { Dock = DockStyle.Bottom, Height = 150, BackColor = Theme.Side, Padding = new Padding(12, 0, 12, 18) };
            statusHost.Controls.Add(statusBlock);
            side.Controls.Add(nav);
            side.Controls.Add(statusHost);
            nav.Items.AddRange(PageNames);

            // top bar: page title, update notice, input warning, Start/Stop
            var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Theme.Back };
            pageTitle.Location = new Point(24, 16);
            pageSub.Location = new Point(26, 50);
            inputWarning.AutoSize = true;
            header.Controls.AddRange(new Control[] { pageTitle, pageSub, startStop, inputWarning, updateLink });
            updateLink.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start(updateUrl ?? UpdateCheck.ReleasesPage); } catch (Exception) { } };
            Shown += (s, e) =>
            {
                if (!app.Settings.CheckUpdates) return;
                UpdateCheck.Start(GetType().Assembly.GetName().Version, (ver, url) =>
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            updateUrl = url;
                            updateLink.Text = "GIMX Cockpit " + ver + " is available – download";
                            updateLink.Visible = true;
                            LayoutHeader(header);
                        }));
                    }
                    catch (Exception) { }
                });
            };
            header.Resize += (s, e) => LayoutHeader(header);

            drive = new DrivePage(app);
            profile = new ProfilePage(app);
            log = new LogPage(app);
            dashboard = new DashboardPage(app);
            ffbPage = new FfbPage(app);
            ledsPage = new LedsPage(app);
            settings = new SettingsPage(app, profile);
            pages = new Control[] { drive, dashboard, ffbPage, ledsPage, settings, log };
            foreach (var p in pages) { p.Visible = false; content.Controls.Add(p); }

            Controls.Add(content);
            Controls.Add(header);
            Controls.Add(side);

            nav.ItemClicked += i => ShowPage(i);
            dashboard.GoToFfb += () => ShowPage(PFfb);
            startStop.Click += (s, e) => { if (app.GimxRunning) StopGimx(); else StartGimx(); };
            settings.PathsChanged += () => drive.FillProfiles();

            // runner events arrive on worker threads
            app.Runner.LineReceived += l => Ui(() => OnLine(l));
            app.Runner.Notice += (t, k) => Ui(() => app.AddLog(t, k));
            app.Runner.StateChanged += s => Ui(() => OnState(s));

            timer.Tick += (s, e) => OnTick();
            timer.Start();

            if (!app.Input.Available)
                inputWarning.Text = app.Input.ErrorText ?? "Input devices not available";
            if (!string.IsNullOrEmpty(startupNote)) app.AddLog(startupNote, LineKind.Warning);

            OnState(RunnerState.Stopped);
            ShowPage(File.Exists(app.GimxExe) && app.Profile != null ? PDrive : PSettings);
        }

        void LayoutHeader(Panel header)
        {
            startStop.Location = new Point(header.Width - startStop.Width - 24, 20);
            inputWarning.Location = new Point(startStop.Left - inputWarning.Width - 16, 34);
            int right = (inputWarning.Text.Length > 0 ? inputWarning.Left : startStop.Left) - 20;
            updateLink.Location = new Point(Math.Max(pageTitle.Right + 30, right - updateLink.Width), 33);
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void ShowPage(int index)
        {
            nav.Select(index);
            pageTitle.Text = PageNames[index];
            pageSub.Text = PageSubs[index];
            // the telemetry pages need GT7's data while they are shown
            if (app.Telemetry != null) app.Telemetry.DisplayWanted = index == PDashboard || index == PFfb || index == PLeds;
            for (int i = 0; i < pages.Length; i++) if (i != index) pages[i].Visible = false;
            pages[index].Visible = true;
        }

        void OnLine(GimxLine l)
        {
            switch (l.Kind)
            {
                case LineKind.Status:
                    app.EmulatedAxes = l.Axes;
                    return; // not kept in the log list: too many
                case LineKind.ForceFeedback:
                    if (l.ConstantForce.HasValue) { app.ConstantForce = l.ConstantForce; app.LastForceFeedback = l.Time; }
                    return;
                case LineKind.Range:
                    app.RequestedRange = l.RequestedRange;
                    if (l.RangeScaled) app.RangeScaled = true;
                    break;
                case LineKind.ConnectionLost:
                    app.LastConnectionLoss = l.Time; app.LastConnectionLossText = l.Text;
                    break;
            }
            app.AddLog(l);
        }

        void OnState(RunnerState s)
        {
            switch (s)
            {
                case RunnerState.Stopped:
                    statusBlock.Set(0, "Stopped", Theme.Muted);
                    startStop.Text = "▶  Start GIMX"; startStop.Fill = Color.FromArgb(34, 160, 84); startStop.HoverFill = Color.FromArgb(44, 180, 98);
                    app.EmulatedAxes = new System.Collections.Generic.Dictionary<string, int>();
                    app.ConstantForce = null;
                    app.Input.Resume();
                    profile.OnDevicesChanged();
                    break;
                case RunnerState.Starting: statusBlock.Set(0, "Starting …", Theme.Warn); break;
                case RunnerState.Running:
                    statusBlock.Set(0, "Running", Theme.Ok);
                    watchFrom = DateTime.Now.AddSeconds(2);   // let gimx open the wheel first
                    break;
                case RunnerState.WaitingForRestart: statusBlock.Set(0, "Restarting", Theme.Warn); break;
                case RunnerState.Stopping: statusBlock.Set(0, "Stopping …", Theme.Warn); break;
            }
            if (s != RunnerState.Stopped)
            {
                startStop.Text = "■  Stop GIMX"; startStop.Fill = Theme.Danger; startStop.HoverFill = ControlPaint.Light(Theme.Danger, 0.15f);
            }
            startStop.Invalidate();
            bool running = s != RunnerState.Stopped;
            drive.SetRunning(running);
            profile.SetRunning(running);
        }

        void StartGimx()
        {
            string exe = app.GimxExe;
            if (!File.Exists(exe))
            {
                MessageBox.Show(this, "gimx.exe was not found. Please set it under \"Settings\".", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowPage(PSettings); return;
            }
            if (app.Profile == null)
            {
                MessageBox.Show(this, "Please choose or create a profile first (Settings).", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowPage(PSettings); return;
            }
            string port = drive.SelectedPort;
            if (string.IsNullOrEmpty(port))
            {
                MessageBox.Show(this, "No COM port found for the GIMX adapter. Is the adapter plugged in?", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowPage(PDrive); return;
            }
            profile.CommitPendingEdits();
            if (app.ProfileDirty)
            {
                var r = MessageBox.Show(this, "The profile has unsaved changes. Save now?\n(GIMX uses the saved file.)",
                    "GIMX Cockpit", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes && !profile.Save(false)) return;
            }
            app.RequestedRange = null;
            app.RangeScaled = false;
            app.Input.Suspend();  // GIMX needs the wheel to itself
            app.Runner.AutoRestart = app.Settings.AutoRestart;
            app.Runner.RestartDelaySeconds = app.Settings.RestartDelaySeconds;
            string file = Path.GetFileName(app.Profile.FilePath);
            app.Runner.Start(exe, GimxPaths.BuildArguments(port, file, app.Settings.ShowForceFeedback));
        }

        void StopGimx()
        {
            app.Runner.Stop();
        }

        // ---------- reconnect button on the wheel (held ~1 s while GIMX runs) ----------

        DateTime? watchFrom;        // start reading the reconnect button from then on
        DateTime? reconnectHeldSince;
        bool reconnectFired;
        bool ffbWasDown;
        const double ReconnectHoldSeconds = 1.0;

        void WatchSpecialButtons()
        {
            var reconnect = app.Settings.ReconnectButton;
            var ffb = app.Settings.FfbToggleButton;
            var watchDev = reconnect ?? ffb;   // both are normally on the same wheel
            if (watchDev == null || !app.Input.Available) return;
            if (!app.Input.Watching)
            {
                if (!watchFrom.HasValue || DateTime.Now < watchFrom.Value) return;
                app.Input.Watch(watchDev);
            }
            app.Input.Poll();

            // reconnect: hold ~1 s
            if (reconnect != null)
            {
                bool pressed = app.Input.ButtonPressed(reconnect) == true;
                if (!pressed) { reconnectHeldSince = null; reconnectFired = false; }
                else
                {
                    if (!reconnectHeldSince.HasValue) reconnectHeldSince = DateTime.Now;
                    if (!reconnectFired && (DateTime.Now - reconnectHeldSince.Value).TotalSeconds >= ReconnectHoldSeconds
                        && (app.Runner.State == RunnerState.Running || app.Runner.State == RunnerState.WaitingForRestart))
                    {
                        reconnectFired = true;   // once per press
                        app.AddLog("Reconnect button held – restarting GIMX, then press PS", LineKind.Warning);
                        app.Runner.Reconnect();
                    }
                }
            }

            // telemetry FFB: toggle on each press
            if (ffb != null)
            {
                bool down = app.Input.ButtonPressed(ffb) == true;
                if (down && !ffbWasDown)
                {
                    bool now = !app.Settings.TelemetryEnrichFfb;
                    app.Settings.TelemetryEnrichFfb = now;
                    app.Settings.Save();
                    app.AddLog("Telemetry force feedback " + (now ? "ON" : "OFF") + " (wheel button)", LineKind.Info);
                }
                ffbWasDown = down;
            }
            else ffbWasDown = false;
        }

        void OnTick()
        {
            if (!app.GimxRunning && app.Input.Available)
            {
                if (app.Input.Poll()) { profile.OnDevicesChanged(); }
            }
            else if (app.GimxRunning)
            {
                WatchSpecialButtons();
            }
            drive.Tick();
            profile.Tick();
            log.Tick();
            if (++statusTick % 15 == 0) UpdateStatusBlock();
        }

        // GT7 and wheel lines of the status block (GIMX's line follows the runner's state)
        void UpdateStatusBlock()
        {
            var tel = app.Telemetry;
            if (tel == null) return;
            if (string.IsNullOrEmpty(app.Settings.Ps5Ip)) statusBlock.Set(1, "No PS5 IP", Theme.Muted);
            else if (tel.Rx.Running && tel.Rx.Connected) statusBlock.Set(1, tel.Rx.PacketsPerSecond + " Hz", Theme.Ok);
            else if (tel.Rx.Running) statusBlock.Set(1, "Waiting", Theme.Warn);
            else statusBlock.Set(1, "Off", Theme.Muted);
            bool ledsOn = app.Settings.WheelShiftLights || app.Settings.Leds.AnySideOn || app.Settings.Leds.Gear;
            statusBlock.Set(2, tel.LedFound ? "Fanatec" : ledsOn ? "Not found" : "Off", tel.LedFound ? Theme.Ok : Theme.Muted);
        }

        public static bool ConfirmDiscard(IWin32Window owner, AppState app)
        {
            if (!app.ProfileDirty || app.Profile == null) return true;
            return MessageBox.Show(owner, "Discard unsaved changes to the profile?", "GIMX Cockpit",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (app.ProfileDirty && app.Profile != null)
            {
                var r = MessageBox.Show(this, "Save changes to the profile?", "GIMX Cockpit", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.Yes && !profile.Save(false)) { e.Cancel = true; return; }
            }
            if (app.GimxRunning)
            {
                if (MessageBox.Show(this, "GIMX is still running. Closing will stop GIMX. Continue?", "GIMX Cockpit",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { e.Cancel = true; return; }
                app.Runner.Stop();
                var until = DateTime.Now.AddSeconds(6);
                while (app.GimxRunning && DateTime.Now < until) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
            }
            timer.Stop();
            app.Input.Dispose();
            base.OnFormClosing(e);
        }
    }
}
