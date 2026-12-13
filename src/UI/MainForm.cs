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
        readonly StatusPill status = new StatusPill();
        readonly FlatButton startStop = new FlatButton("▶  Start", Theme.Ok) { Width = 150, Height = 40 };
        readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
        readonly DrivePage drive;
        readonly ProfilePage profile;
        readonly LogPage log;
        readonly TelemetryPage telemetry;
        readonly SettingsPage settings;
        readonly NavTab[] tabs;
        readonly Control[] pages;
        readonly Timer timer = new Timer { Interval = 33 };
        readonly Label inputWarning = Theme.MakeLabel("", Theme.Small, Theme.Warn);
        readonly LinkLabel updateLink = new LinkLabel { AutoSize = true, Visible = false, Font = Theme.Bold, LinkColor = Theme.Accent,
                                                         ActiveLinkColor = Theme.Text, VisitedLinkColor = Theme.Accent, BackColor = Color.Transparent };
        string updateUrl;

        public MainForm(AppState state, string startupNote)
        {
            app = state;
            Text = "GIMX Cockpit";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ClientSize = new Size(1320, 860);
            MinimumSize = new Size(1080, 720);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            // header
            var header = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = Theme.Back };
            var title = Theme.MakeLabel("GIMX Cockpit", Theme.Title);
            title.Location = new Point(20, 16);
            status.Location = new Point(210, 19);
            inputWarning.AutoSize = true;
            header.Controls.AddRange(new Control[] { title, status, startStop, inputWarning, updateLink });
            updateLink.Location = new Point(460, 25);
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
                            updateLink.Location = new Point(460, 25);
                            updateLink.Visible = true;
                        }));
                    }
                    catch (Exception) { }
                });
            };
            header.Resize += (s, e) =>
            {
                startStop.Location = new Point(header.Width - startStop.Width - 20, 13);
                inputWarning.Location = new Point(startStop.Left - inputWarning.Width - 16, 25);
            };

            // navigation
            var nav = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.Back };
            tabs = new[] { new NavTab("Drive"), new NavTab("Profile"), new NavTab("GT7 Telemetry"), new NavTab("Log"), new NavTab("Settings") };
            int x = 10;
            foreach (var t in tabs) { t.Location = new Point(x, 0); x += t.Width; nav.Controls.Add(t); }
            var line = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Border };
            nav.Controls.Add(line);

            drive = new DrivePage(app);
            profile = new ProfilePage(app);
            log = new LogPage(app);
            telemetry = new TelemetryPage(app);
            settings = new SettingsPage(app);
            pages = new Control[] { drive, profile, telemetry, log, settings };
            foreach (var p in pages) { p.Visible = false; content.Controls.Add(p); }

            Controls.Add(content);
            Controls.Add(nav);
            Controls.Add(header);

            for (int i = 0; i < tabs.Length; i++) { int k = i; tabs[i].Click += (s, e) => ShowPage(k); }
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
            ShowPage(File.Exists(app.GimxExe) ? (app.Profile == null ? 1 : 0) : 4);
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void ShowPage(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                tabs[i].Selected = i == index; tabs[i].Invalidate();
                pages[i].Visible = i == index;
            }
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
                    status.Set("Stopped", Theme.Muted);
                    startStop.Text = "▶  Start"; startStop.Fill = Theme.Ok; startStop.HoverFill = ControlPaint.Light(Theme.Ok, 0.15f);
                    app.EmulatedAxes = new System.Collections.Generic.Dictionary<string, int>();
                    app.ConstantForce = null;
                    app.Input.Resume();
                    profile.OnDevicesChanged();
                    break;
                case RunnerState.Starting: status.Set("Starting …", Theme.Warn); break;
                case RunnerState.Running:
                    status.Set("Running", Theme.Ok);
                    watchFrom = DateTime.Now.AddSeconds(2);   // let gimx open the wheel first
                    break;
                case RunnerState.WaitingForRestart: status.Set("Interrupted – restarting", Theme.Warn); break;
                case RunnerState.Stopping: status.Set("Stopping …", Theme.Warn); break;
            }
            if (s != RunnerState.Stopped)
            {
                startStop.Text = "■  Stop"; startStop.Fill = Theme.Error; startStop.HoverFill = ControlPaint.Light(Theme.Error, 0.15f);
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
                ShowPage(4); return;
            }
            if (app.Profile == null)
            {
                MessageBox.Show(this, "Please choose or create a profile first.", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowPage(1); return;
            }
            string port = drive.SelectedPort;
            if (string.IsNullOrEmpty(port))
            {
                MessageBox.Show(this, "No COM port found for the GIMX adapter. Is the adapter plugged in?", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowPage(0); return;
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
