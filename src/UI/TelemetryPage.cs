using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// "Telemetry" page. Combines two sources: the in-game wheel (angle and pressed buttons) from GIMX,
    /// and Gran Turismo 7 data (RPM, gear, speed, slip, tyre temperatures, effects) received over the network.
    /// Read-only; nothing is sent to the console.
    /// </summary>
    sealed class TelemetryPage : UserControl
    {
        readonly AppState app;
        readonly TelemetryReceiver rx;
        readonly Timer timer = new Timer { Interval = 50 };

        readonly RimGauge realWheel = new RimGauge { PlayStation = false, Dock = DockStyle.Fill };   // physical wheel base
        readonly RimGauge txWheel = new RimGauge { PlayStation = true, Dock = DockStyle.Fill };       // what GIMX sends to the console
        readonly RimGauge gameWheel = new RimGauge { PlayStation = true, Dock = DockStyle.Fill };     // actual in-game angle (GT7 packet B)
        readonly TyreGrid tyres = new TyreGrid { Height = 118, Dock = DockStyle.Fill };

        readonly Label readout = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Big, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label status = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly BarMeter throttle = Bar("Throttle", Theme.Ok);
        readonly BarMeter brake = Bar("Brake", Theme.Error);
        readonly BarMeter[] slip = { Bar("Slip FL", Theme.Accent, true), Bar("Slip FR", Theme.Accent, true), Bar("Slip RL", Theme.Accent, true), Bar("Slip RR", Theme.Accent, true) };
        readonly BarMeter engine = Bar("Engine vibration", Theme.Accent);
        readonly BarMeter rev = Bar("Rev limit", Theme.Warn);
        readonly BarMeter spin = Bar("Wheelspin", Theme.Warn);
        readonly BarMeter lockup = Bar("Lock-up", Theme.Warn);
        readonly BarMeter kerb = Bar("Kerb / bump", Theme.Accent);
        readonly BarMeter shiftBar = Bar("Shift", Theme.Accent);
        readonly FlatButton recordBtn = new FlatButton("● Record CSV") { Width = 150, Height = 30 };
        readonly Label recordState = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly FlatButton ffbBtn = new FlatButton("Enrich FFB with telemetry: OFF") { Width = 250, Height = 30 };
        readonly FlatButton ffbTestBtn = new FlatButton("● Test") { Width = 90, Height = 30 };
        readonly Label strengthLabel = new Label { AutoSize = false, Width = 86, Height = 30, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly TrackBar strength = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Width = 150, Height = 30 };
        bool lastFfbEnabled, lastFfbTest;
        readonly Label ffbState = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly FlowLayoutPanel flow;

        static BarMeter Bar(string caption, Color c, bool centered = false)
        {
            return new BarMeter { Caption = caption, BarColor = c, Centered = centered, Height = 44, Margin = new Padding(0, 0, 0, 4) };
        }

        // an effect preview bar with its own strength slider (0..200 %) on the right
        Control EffectRow(BarMeter bar, Func<double> get, Action<double> set)
        {
            var panel = new Panel { Height = 48, Margin = new Padding(0, 0, 0, 4), BackColor = Theme.Panel };
            var slider = new TrackBar { Minimum = 0, Maximum = 200, TickStyle = TickStyle.None, Dock = DockStyle.Right, Width = 120, Height = 46, BackColor = Theme.Panel };
            var pct = new Label { Dock = DockStyle.Right, Width = 44, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight };
            slider.Value = (int)Math.Round(Math.Max(0, Math.Min(2, get())) * 100);
            pct.Text = slider.Value + "%";
            slider.Scroll += (s, e) => { set(slider.Value / 100.0); app.Settings.Save(); pct.Text = slider.Value + "%"; };
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0);
            panel.Controls.Add(bar);
            panel.Controls.Add(pct);
            panel.Controls.Add(slider);
            return panel;
        }

        public TelemetryPage(AppState state)
        {
            app = state;
            if (app.Telemetry == null) app.StartServices();
            rx = app.Telemetry.Rx;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var card = new Card("Gran Turismo 7 telemetry") { Dock = DockStyle.Fill };

            var cols = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel };
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));

            // left: three wheels (real / transmitted / in-game) + tyre temperatures
            var wheels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel };
            for (int i = 0; i < 3; i++) wheels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            wheels.Controls.Add(realWheel, 0, 0);
            wheels.Controls.Add(txWheel, 1, 0);
            wheels.Controls.Add(gameWheel, 2, 0);

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Panel };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
            left.Controls.Add(wheels, 0, 0);
            left.Controls.Add(tyres, 0, 1);

            // right: numbers, bars, status
            flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Panel };
            var head = new Panel { Height = 56, BackColor = Theme.Panel };
            head.Controls.Add(readout);
            flow.Controls.Add(head);
            flow.Controls.Add(throttle);
            flow.Controls.Add(brake);
            foreach (var b in slip) flow.Controls.Add(b);
            flow.Controls.Add(Section("Effect preview & per-effect strength"));
            flow.Controls.Add(EffectRow(engine, () => app.Settings.FfbGainEngine, v => app.Settings.FfbGainEngine = v));
            flow.Controls.Add(EffectRow(rev, () => app.Settings.FfbGainRev, v => app.Settings.FfbGainRev = v));
            flow.Controls.Add(EffectRow(spin, () => app.Settings.FfbGainSpin, v => app.Settings.FfbGainSpin = v));
            flow.Controls.Add(EffectRow(lockup, () => app.Settings.FfbGainLock, v => app.Settings.FfbGainLock = v));
            flow.Controls.Add(EffectRow(kerb, () => app.Settings.FfbGainKerb, v => app.Settings.FfbGainKerb = v));
            flow.Controls.Add(EffectRow(shiftBar, () => app.Settings.FfbGainShift, v => app.Settings.FfbGainShift = v));
            var statusHost = new Panel { Height = 24, BackColor = Theme.Panel };
            statusHost.Controls.Add(status);
            flow.Controls.Add(statusHost);

            flow.Controls.Add(Section("Record a lap to CSV (for tuning the effects)"));
            var recHost = new Panel { Height = 34, BackColor = Theme.Panel };
            var recState = new Panel { Height = 20, BackColor = Theme.Panel };
            recState.Controls.Add(recordState);
            recordBtn.Dock = DockStyle.Left;
            recHost.Controls.Add(recordBtn);
            flow.Controls.Add(recHost);
            flow.Controls.Add(recState);
            recordBtn.Click += (s, e) => ToggleRecord();

            cols.Controls.Add(left, 0, 0);
            cols.Controls.Add(flow, 1, 0);

            // always-visible force-feedback bar, fixed at the top of the tab
            var ffbBar = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Theme.Panel, Padding = new Padding(0, 2, 0, 8) };
            var ffbButtons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Theme.Panel };
            ffbBtn.Margin = ffbTestBtn.Margin = new Padding(0, 0, 8, 0);
            ffbButtons.Controls.Add(ffbBtn);
            ffbButtons.Controls.Add(ffbTestBtn);
            strength.Value = (int)Math.Round(Math.Max(0, Math.Min(1, app.Settings.FfbStrength)) * 100);
            strength.Scroll += (s, e) =>
            {
                app.Settings.FfbStrength = strength.Value / 100.0;
                app.Settings.Save();
                strengthLabel.Text = "Strength " + strength.Value + "%";
            };
            strengthLabel.Text = "Strength " + strength.Value + "%";
            ffbButtons.Controls.Add(strengthLabel);
            ffbButtons.Controls.Add(strength);
            var ffbStateHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            ffbStateHost.Controls.Add(ffbState);
            ffbBar.Controls.Add(ffbStateHost);
            ffbBar.Controls.Add(ffbButtons);
            ffbBtn.Click += (s, e) => ToggleFfbEnabled();
            ffbTestBtn.Click += (s, e) => ToggleFfbTest();
            UpdateFfbUi();

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            body.Controls.Add(cols);
            body.Controls.Add(ffbBar);
            card.Controls.Add(body);
            Controls.Add(card);

            flow.Resize += (s, e) => LayoutWidths();
            timer.Tick += (s, e) => Refresh2();
            VisibleChanged += (s, e) =>
            {
                if (Visible) { app.Telemetry.DisplayWanted = true; timer.Start(); LayoutWidths(); }
                else { timer.Stop(); app.Telemetry.DisplayWanted = false; app.Telemetry.FfbTest = false; UpdateFfbUi(); }
            };
        }

        void ToggleFfbEnabled()
        {
            app.Telemetry.FfbEnabled = !app.Telemetry.FfbEnabled;
            if (app.Telemetry.FfbEnabled) app.Telemetry.FfbTest = false;
            UpdateFfbUi();
        }

        void UpdateFfbUi()
        {
            bool on = app.Telemetry.FfbEnabled;
            ffbBtn.Text = on ? "Enrich FFB with telemetry: ON" : "Enrich FFB with telemetry: OFF";
            string hint = app.Settings.FfbToggleButton == null
                ? "  Assign a wheel button in the Profile tab to toggle this on the wheel."
                : "  Your assigned wheel button toggles it on the wheel.";
            if (app.Telemetry.FfbTest)
            {
                ffbState.ForeColor = Theme.Ok;
                ffbState.Text = "Test vibration ON – a fixed gentle rumble is sent to the wheel (for checking the connection).";
            }
            else if (on)
            {
                ffbState.ForeColor = Theme.Ok;
                ffbState.Text = "ON – engine, kerbs, lock-up, wheelspin and shifts are added to the steering force while you drive. "
                    + "Effects pause automatically in menus." + hint;
            }
            else
            {
                ffbState.ForeColor = Theme.Muted;
                ffbState.Text = "Off – only the plain steering force from GT7 reaches the wheel. "
                    + "Turn on to feel engine, kerbs, lock-up, wheelspin and shifts." + hint;
            }
        }

        void ToggleFfbTest()
        {
            app.Telemetry.FfbTest = !app.Telemetry.FfbTest;
            ffbTestBtn.Text = app.Telemetry.FfbTest ? "■ Stop test" : "● Test vibration";
            UpdateFfbUi();
        }

        void ToggleRecord()
        {
            if (rx.Recording) { rx.StopRecording(); UpdateRecordUi(); return; }
            string ip = app.Settings.Ps5Ip;
            if (string.IsNullOrEmpty(ip))
            {
                recordState.ForeColor = Theme.Warn;
                recordState.Text = "Set the PS5 IP in Settings first.";
                return;
            }
            if (!rx.Running) rx.Start(ip);
            string path = rx.StartRecording(RecordingsFolder());
            if (path == null) { recordState.ForeColor = Theme.Error; recordState.Text = rx.Status; }
            UpdateRecordUi();
        }

        static string RecordingsFolder()
        {
            return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings");
        }

        void UpdateRecordUi()
        {
            if (rx.Recording)
            {
                recordBtn.Text = "■ Stop recording";
                recordState.ForeColor = Theme.Ok;
            }
            else
            {
                recordBtn.Text = "● Record CSV";
                if (!string.IsNullOrEmpty(rx.RecordPath) && rx.RecordedRows > 0)
                {
                    recordState.ForeColor = Theme.Muted;
                    recordState.Text = "Saved " + rx.RecordedRows + " rows to " + rx.RecordPath;
                }
            }
        }

        static Label Section(string t) { return new Label { Text = t, UseMnemonic = false, AutoSize = false, Height = 26, Font = Theme.Bold, ForeColor = Theme.Muted, TextAlign = ContentAlignment.BottomLeft }; }

        void LayoutWidths()
        {
            int w = flow.ClientSize.Width - 24;
            if (w < 50) return;
            foreach (Control c in flow.Controls) c.Width = w;
        }


        void Refresh2()
        {
            Telemetry t; Effects e;
            rx.GetLatest(out t, out e);
            UpdateWheels(rx.Connected, t);

            if (app.Telemetry.FfbEnabled != lastFfbEnabled || app.Telemetry.FfbTest != lastFfbTest)
            {
                lastFfbEnabled = app.Telemetry.FfbEnabled;
                lastFfbTest = app.Telemetry.FfbTest;
                UpdateFfbUi();
            }

            string ip = app.Settings.Ps5Ip;
            if (string.IsNullOrEmpty(ip)) { status.Text = "No PS5 IP set — enter it in Settings to see GT7 data (the wheel above still works)."; ClearTelemetry(); return; }

            if (rx.Connected && t.Valid)
            {
                readout.ForeColor = Theme.Text;
                readout.Text = ((int)t.Rpm) + " rpm     Gear " + t.GearText + "     " + ((int)(t.CarMs * 3.6f)) + " km/h";
                throttle.Set(t.Throttle01);
                brake.Set(t.Brake01);
                for (int i = 0; i < 4; i++) { float s = t.Slip(i); slip[i].Set(Clamp(s - 1, -1, 1), s.ToString("0.00")); }
                engine.Set(e.EngineAmp, ((int)(e.EngineAmp * 100)) + "% @ " + ((int)e.EngineHz) + " Hz");
                rev.Set(e.RevLimit); spin.Set(e.Wheelspin); lockup.Set(e.Lockup); kerb.Set(e.Kerb); shiftBar.Set(e.Shift);
                tyres.Set(t.TyreTemp);
                status.Text = "GT7 connected to " + ip + "   (" + rx.PacketsPerSecond + " packets/s)   —   reading only";
            }
            else
            {
                readout.ForeColor = Theme.Muted;
                readout.Text = "–  waiting for GT7 data";
                ClearTelemetry();
                status.Text = "GT7: " + rx.Status + "   (" + ip + ")";
            }

            if (rx.Recording)
            {
                recordBtn.Text = "■ Stop recording";
                recordState.ForeColor = Theme.Ok;
                recordState.Text = "Recording … " + rx.RecordedRows + " rows  (" + rx.RecordPath + ")";
            }
        }

        void ClearTelemetry()
        {
            throttle.Set(0); brake.Set(0);
            foreach (var b in slip) b.Set(0, "–");
            engine.Set(0); rev.Set(0); spin.Set(0); lockup.Set(0); kerb.Set(0); shiftBar.Set(0);
            tyres.Set(null);
        }

        // three wheels: your real wheel base, what GIMX transmits, and the actual in-game angle (GT7 packet B)
        void UpdateWheels(bool haveTelemetry, Telemetry t)
        {
            if (app.GimxRunning)
            {
                int baseRange = app.Profile == null ? 0 : app.Profile.ForceFeedback.WheelRange;
                var phys = app.RunningPhysicalAngle();
                realWheel.Set(phys, phys.HasValue && baseRange > 0 ? Math.Abs(phys.Value) / (baseRange / 2.0) : 0, false,
                              baseRange > 0 ? baseRange + "°" : "?", "WHEEL BASE", "Real wheel");

                double game = app.GameWheelAngle(), half = app.GameRange / 2;
                bool atLock = Math.Abs(game) >= half - 0.5;
                txWheel.Set(game, half > 0 ? Math.Abs(game) / half : 0, atLock,
                            ((int)Math.Round(app.GameRange)) + "°", "TRANSMITTED", "To console (GIMX)");
                txWheel.SetPressed(app.EmulatedAxes.Where(kv => kv.Value != 0 && kv.Key != "wheel" && kv.Key != "gas"
                                                              && kv.Key != "brake" && kv.Key != "clutch").Select(kv => kv.Key));
            }
            else
            {
                realWheel.Set(null, 0, false, "–", "WHEEL BASE", "Real wheel (GIMX off)");
                txWheel.Set(null, 0, false, "–", "TRANSMITTED", "GIMX not running");
                txWheel.SetPressed(null);
            }

            // in-game wheel from GT7 telemetry (packet B)
            if (haveTelemetry && t.Valid && t.HasMotion)
            {
                // GT7 counts the wheel rotation positive to the LEFT; the other two wheels count right as positive
                double deg = -t.SteerAngle * 180.0 / Math.PI;
                double gameHalf = app.GimxRunning ? app.GameRange / 2 : 0;   // LEDs: share of the game's range, like the console wheel
                gameWheel.Set(deg, gameHalf > 0 ? Math.Min(1.0, Math.Abs(deg) / gameHalf) : 0, false,
                              ((int)Math.Round(deg)) + "°", "IN GAME", "In-game (GT7)");
            }
            else
            {
                gameWheel.Set(null, 0, false, "–", "IN GAME",
                              app.GimxRunning ? "In-game (needs GT7 driving)" : "In-game (GT7)");
            }
        }

        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Stop(); app.Telemetry.DisplayWanted = false; app.Telemetry.FfbTest = false; }
            base.Dispose(disposing);
        }

        // ---- 2x2 tyre temperature grid with the °C number in each cell ----
        sealed class TyreGrid : Control
        {
            float[] temp;   // FL,FR,RL,RR; null = no data
            public TyreGrid()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                         | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            public void Set(float[] t)
            {
                if (Same(t, temp)) return;
                temp = t == null ? null : (float[])t.Clone();
                Invalidate();
            }
            static bool Same(float[] a, float[] b)
            {
                if (a == null || b == null) return a == b;
                for (int i = 0; i < 4; i++) if (Math.Abs(a[i] - b[i]) > 0.5f) return false;
                return true;
            }

            // cold -> optimal -> hot
            static Color Heat(float c)
            {
                var stops = new[] {
                    new { t = 40f, col = Color.FromArgb(70, 110, 200) },
                    new { t = 80f, col = Color.FromArgb(63, 185, 80) },
                    new { t = 100f, col = Color.FromArgb(210, 153, 34) },
                    new { t = 120f, col = Color.FromArgb(220, 70, 60) } };
                if (c <= stops[0].t) return stops[0].col;
                for (int i = 1; i < stops.Length; i++)
                    if (c <= stops[i].t)
                    {
                        float f = (c - stops[i - 1].t) / (stops[i].t - stops[i - 1].t);
                        return Lerp(stops[i - 1].col, stops[i].col, f);
                    }
                return stops[stops.Length - 1].col;
            }
            static Color Lerp(Color a, Color b, float f)
            {
                return Color.FromArgb(
                    (int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                TextRenderer.DrawText(g, "Tyre temperature", Theme.Body, new Point(0, 0), Theme.Muted);
                int top = 20, gap = 8;
                int cw = (Width - gap) / 2, ch = (Height - top - gap) / 2;
                string[] name = { "FL", "FR", "RL", "RR" };
                for (int i = 0; i < 4; i++)
                {
                    int cx = (i % 2) * (cw + gap), cy = top + (i / 2) * (ch + gap);
                    var r = new Rectangle(cx, cy, cw, ch);
                    bool has = temp != null && temp[i] > 1;
                    Color bg = has ? Heat(temp[i]) : Theme.PanelHi;
                    using (var p = Theme.Round(r, 8)) using (var b = new SolidBrush(bg)) g.FillPath(b, p);
                    Color fg = has && Bright(bg) ? Color.FromArgb(20, 22, 26) : Color.White;
                    TextRenderer.DrawText(g, name[i], Theme.Small, new Rectangle(cx + 8, cy + 4, cw, 16), has ? fg : Theme.Muted, TextFormatFlags.Left);
                    string txt = has ? ((int)Math.Round(temp[i])) + " °C" : "–";
                    TextRenderer.DrawText(g, txt, Theme.Section, r, has ? fg : Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            static bool Bright(Color c) { return (c.R * 299 + c.G * 587 + c.B * 114) / 1000 > 150; }
        }
    }
}
