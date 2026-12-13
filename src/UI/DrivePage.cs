using System;
using System.Drawing;
using System.IO.Ports;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>"Drive" page: choose profile and port, start/stop, live view.</summary>
    sealed class DrivePage : UserControl
    {
        readonly AppState app;
        readonly ComboBox profileBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly ComboBox portBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        readonly CheckBox autoRestart = new ToggleSwitch { Text = "Restart automatically if it stops", AutoSize = true };
        readonly CheckBox showFfb = new ToggleSwitch { Text = "Show force feedback", AutoSize = true };
        readonly RimGauge gauge = new RimGauge { PlayStation = false };
        readonly RimGauge gameGauge = new RimGauge { PlayStation = true };
        readonly BarMeter gas = new BarMeter { Caption = "Throttle", BarColor = Theme.Ok };
        readonly BarMeter brake = new BarMeter { Caption = "Brake", BarColor = Theme.Error };
        readonly BarMeter clutch = new BarMeter { Caption = "Clutch", BarColor = Theme.Warn };
        readonly BarMeter ffb = new BarMeter { Caption = "Force feedback", Centered = true, BarColor = Theme.Accent };
        readonly Label sourceLabel = Theme.MakeLabel("", Theme.Small, Theme.Muted);
        readonly Label rangeValue = Theme.MakeLabel("–", Theme.Bold);
        readonly Label uptimeValue = Theme.MakeLabel("–", Theme.Bold);
        readonly Label restartsValue = Theme.MakeLabel("0", Theme.Bold);
        readonly Label lossValue = Theme.MakeLabel("none", Theme.Bold);
        readonly ListBox events = new ListBox { BorderStyle = BorderStyle.None, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22 };
        bool loading;

        public DrivePage(AppState state)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Back };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 168));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(grid);

            // --- connection ---
            var conn = new Card("Connection") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 10) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Panel, WrapContents = true };
            foreach (Control c in new Control[] { profileBox, portBox, autoRestart, showFfb }) Theme.Style(c);
            var refresh = new FlatButton("↻", Theme.PanelHi) { Width = 34, Height = 28, Margin = new Padding(2, 2, 12, 0) };
            var tip = new ToolTip(); tip.SetToolTip(refresh, "Rescan COM ports");
            refresh.Click += (s, e) => FillPorts();
            flow.Controls.Add(Pair("Profile", profileBox));
            flow.Controls.Add(Pair("GIMX adapter", portBox));
            flow.Controls.Add(refresh);
            var checks = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(6, 4, 0, 0) };
            checks.Controls.Add(autoRestart); checks.Controls.Add(showFfb);
            flow.Controls.Add(checks);
            conn.Controls.Add(flow);
            grid.Controls.Add(conn, 0, 0);

            // --- status numbers ---
            var info = new Card("Session") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 10) };
            var infoGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Panel };
            infoGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); infoGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            infoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); infoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            infoGrid.Controls.Add(Stat("Steering range in game", rangeValue), 0, 0);
            infoGrid.Controls.Add(Stat("Running time", uptimeValue), 1, 0);
            infoGrid.Controls.Add(Stat("Automatic restarts", restartsValue), 0, 1);
            infoGrid.Controls.Add(Stat("Last interruption", lossValue), 1, 1);
            info.Controls.Add(infoGrid);
            grid.Controls.Add(info, 1, 0);

            // --- live ---
            var live = new Card("Live") { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 10, 0) };
            var liveGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel };
            // both wheels get the same width, so they are drawn the same size
            liveGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            liveGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            liveGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            gauge.Dock = DockStyle.Fill;
            gameGauge.Dock = DockStyle.Fill;
            liveGrid.Controls.Add(gauge, 0, 0);
            liveGrid.Controls.Add(gameGauge, 1, 0);
            var bars = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.Panel, Padding = new Padding(16, 8, 4, 0) };
            foreach (var b in new[] { gas, brake, clutch, ffb }) { b.Dock = DockStyle.Top; b.Margin = new Padding(0, 0, 0, 12); bars.Controls.Add(b); }
            sourceLabel.Margin = new Padding(0, 6, 0, 0);
            sourceLabel.MaximumSize = new Size(260, 0);
            bars.Controls.Add(sourceLabel);
            // one column as wide as the cell: a long label must not widen it (that cut off the values on the right)
            bars.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bars.Resize += (s, e) => sourceLabel.MaximumSize = new Size(Math.Max(120, bars.ClientSize.Width - 24), 0);
            liveGrid.Controls.Add(bars, 2, 0);
            live.Controls.Add(liveGrid);
            grid.Controls.Add(live, 0, 1);

            // --- events ---
            var ev = new Card("Important messages") { Dock = DockStyle.Fill, Margin = new Padding(10, 10, 0, 0) };
            events.Dock = DockStyle.Fill; events.BackColor = Theme.Panel; events.ForeColor = Theme.Text; events.Font = Theme.Small;
            events.DrawItem += DrawEvent;
            ev.Controls.Add(events);
            grid.Controls.Add(ev, 1, 1);

            profileBox.SelectedIndexChanged += (s, e) =>
            {
                if (loading || profileBox.SelectedItem == null) return;
                string name = profileBox.SelectedItem.ToString();
                if (app.Profile != null && name == System.IO.Path.GetFileName(app.Profile.FilePath)) return;
                if (!MainForm.ConfirmDiscard(this, app)) { SelectCurrentProfile(); return; }
                try { app.LoadProfile(name); }
                catch (Exception ex) { MessageBox.Show(this, "The profile could not be loaded:\n" + ex.Message, "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            portBox.SelectedIndexChanged += (s, e) => { if (!loading && portBox.SelectedItem != null) { app.Settings.Port = portBox.SelectedItem.ToString(); app.Settings.Save(); } };
            autoRestart.CheckedChanged += (s, e) => { if (loading) return; app.Settings.AutoRestart = autoRestart.Checked; app.Runner.AutoRestart = autoRestart.Checked; app.Settings.Save(); };
            showFfb.CheckedChanged += (s, e) => { if (loading) return; app.Settings.ShowForceFeedback = showFfb.Checked; app.Settings.Save(); };
            app.ProfileChanged += () => { FillProfiles(); };
            app.ProfileEdited += () => { FillProfiles(); };
            app.LogAdded += OnLog;

            loading = true;
            autoRestart.Checked = app.Settings.AutoRestart;
            showFfb.Checked = app.Settings.ShowForceFeedback;
            loading = false;
            FillProfiles();
            FillPorts();
        }

        static Control Pair(string caption, Control c)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(0, 0, 10, 0) };
            p.Controls.Add(Theme.MakeLabel(caption, Theme.Small, Theme.Muted));
            p.Controls.Add(c);
            return p;
        }

        static Control Stat(string caption, Label value)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, BackColor = Theme.Panel };
            p.Controls.Add(Theme.MakeLabel(caption, Theme.Small, Theme.Muted));
            p.Controls.Add(value);
            return p;
        }

        public void FillProfiles()
        {
            loading = true;
            profileBox.Items.Clear();
            foreach (var f in GimxPaths.ListProfiles(app.ConfigDir)) profileBox.Items.Add(f);
            if (app.Profile != null)
            {
                string cur = System.IO.Path.GetFileName(app.Profile.FilePath);
                if (!profileBox.Items.Contains(cur)) profileBox.Items.Add(cur);
            }
            SelectCurrentProfile();
            loading = false;
        }

        void SelectCurrentProfile()
        {
            bool was = loading; loading = true;
            if (app.Profile != null) profileBox.SelectedItem = System.IO.Path.GetFileName(app.Profile.FilePath);
            loading = was;
        }

        public void FillPorts()
        {
            loading = true;
            portBox.Items.Clear();
            string[] ports;
            try { ports = SerialPort.GetPortNames(); } catch (Exception) { ports = new string[0]; }
            foreach (var p in ports.Distinct().OrderBy(p => p.Length).ThenBy(p => p)) portBox.Items.Add(p);
            if (!string.IsNullOrEmpty(app.Settings.Port) && !portBox.Items.Contains(app.Settings.Port)) portBox.Items.Add(app.Settings.Port);
            if (!string.IsNullOrEmpty(app.Settings.Port)) portBox.SelectedItem = app.Settings.Port;
            else if (portBox.Items.Count > 0) portBox.SelectedIndex = 0;
            loading = false;
        }

        public string SelectedPort { get { return portBox.SelectedItem == null ? "" : portBox.SelectedItem.ToString(); } }

        public void SetRunning(bool running)
        {
            profileBox.Enabled = !running;
            portBox.Enabled = !running;
            showFfb.Enabled = !running;
        }

        void OnLog(GimxLine l)
        {
            if (l.Kind == LineKind.Status || l.Kind == LineKind.ForceFeedback || l.Kind == LineKind.Info) return;
            events.Items.Insert(0, l);
            while (events.Items.Count > 200) events.Items.RemoveAt(events.Items.Count - 1);
        }

        void DrawEvent(object sender, DrawItemEventArgs e)
        {
            e.Graphics.FillRectangle(new SolidBrush(Theme.Panel), e.Bounds);
            if (e.Index < 0) return;
            var l = (GimxLine)events.Items[e.Index];
            Color c = l.Kind == LineKind.Error || l.Kind == LineKind.ConnectionLost ? Theme.Error : l.Kind == LineKind.Warning ? Theme.Warn : Theme.Accent;
            using (var b = new SolidBrush(c)) e.Graphics.FillEllipse(b, e.Bounds.X + 2, e.Bounds.Y + 7, 8, 8);
            TextRenderer.DrawText(e.Graphics, l.Time.ToString("HH:mm:ss"), Theme.Small, new Point(e.Bounds.X + 16, e.Bounds.Y + 3), Theme.Muted);
            var r = new Rectangle(e.Bounds.X + 76, e.Bounds.Y + 3, e.Bounds.Width - 80, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, l.Text, Theme.Small, r, Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        public void Tick()
        {
            if (app.GimxRunning)
            {
                var phys = app.RunningPhysicalAngle();
                int baseRange = app.Profile == null ? 0 : app.Profile.ForceFeedback.WheelRange;
                gauge.Set(phys, phys.HasValue && baseRange > 0 ? Math.Abs(phys.Value) / (baseRange / 2.0) : 0, false,
                    baseRange > 0 ? baseRange + "°" : "?", "WHEEL BASE", phys.HasValue ? "Your wheel" : "Your wheel (set the wheel base range)");
                double game = app.GameWheelAngle(), half = app.GameRange / 2;
                bool atLock = Math.Abs(game) >= half - 0.5;
                string sub = !app.RequestedRange.HasValue ? "In game (900° assumed)"
                           : app.GameStretched ? "In game, stretched (" + (int)Math.Round(app.GameRange) + "° on your " + baseRange + "°)"
                           : app.RangeScaled ? "In game, 1:1 (lock at ±" + (int)Math.Round(half) + "°)"
                           : "In game (not scaled)";
                gameGauge.Set(game, Math.Abs(game) / half, atLock, ((int)Math.Round(app.GameRange)) + "°", "CAR LOCK", sub);
                // buttons GIMX sends to the console right now (from its status line)
                gameGauge.SetPressed(app.EmulatedAxes.Where(kv => kv.Value != 0 && kv.Key != "wheel" && kv.Key != "gas"
                                                                 && kv.Key != "brake" && kv.Key != "clutch").Select(kv => kv.Key));
                gas.Set(app.EmulatedPedal("gas")); brake.Set(app.EmulatedPedal("brake")); clutch.Set(app.EmulatedPedal("clutch"));
                bool fresh = app.ConstantForce.HasValue && (DateTime.Now - app.LastForceFeedback).TotalSeconds < 2;
                ffb.Set(fresh ? app.ConstantForce.Value / 32767.0 : 0, fresh ? null : (app.Settings.ShowForceFeedback ? "–" : "off"));
                sourceLabel.Text = "Showing: what GIMX sends to the console.";
            }
            else
            {
                var angle = app.PhysicalWheelAngle();
                int baseRange = app.Profile == null ? 0 : app.Profile.ForceFeedback.WheelRange;
                gauge.Set(angle, angle.HasValue && baseRange > 0 ? Math.Abs(angle.Value) / (baseRange / 2.0) : 0, false,
                    baseRange > 0 ? baseRange + "°" : "900°?", "WHEEL BASE", angle.HasValue ? "Your wheel" : "Wheel not found");
                gameGauge.Set(null, 0, false, "–", "CAR LOCK", "In game (GIMX not running)");
                gameGauge.SetPressed(null);
                gas.Set(app.PhysicalPedal(app.Profile == null ? null : app.Profile.Gas) ?? 0);
                brake.Set(app.PhysicalPedal(app.Profile == null ? null : app.Profile.Brake) ?? 0);
                clutch.Set(app.PhysicalPedal(app.Profile == null ? null : app.Profile.Clutch) ?? 0);
                ffb.Set(0, "–");
                sourceLabel.Text = "Showing: your wheel and pedals directly (GIMX is not running).";
            }
            rangeValue.Text = app.RequestedRange.HasValue ? app.RequestedRange.Value + "°" : "–";
            var since = app.Runner.RunningSince;
            uptimeValue.Text = since.HasValue ? (DateTime.Now - since.Value).ToString(@"hh\:mm\:ss") : "–";
            restartsValue.Text = app.Runner.RestartCount.ToString();
            lossValue.Text = app.LastConnectionLoss.HasValue ? app.LastConnectionLoss.Value.ToString("HH:mm:ss") : "none";
            lossValue.ForeColor = app.LastConnectionLoss.HasValue ? Theme.Warn : Theme.Text;
        }
    }
}
