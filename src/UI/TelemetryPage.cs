using System;
using System.Collections.Generic;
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
        readonly BarMeter impactBar = Bar("Impact", Theme.Warn);
        readonly FlatButton recordBtn = new FlatButton("● Record CSV") { Width = 150, Height = 30 };
        readonly Label recordState = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly FlatButton ffbBtn = new FlatButton("Enrich FFB with telemetry: OFF") { Width = 250, Height = 30 };
        readonly FlatButton ffbTestBtn = new FlatButton("● Test") { Width = 90, Height = 30 };
        readonly Label strengthLabel = new Label { AutoSize = false, Width = 86, Height = 30, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly TrackBar strength = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Width = 150, Height = 30 };
        bool lastFfbEnabled, lastFfbTest;
        readonly Label ffbState = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
        readonly FlowLayoutPanel flow;

        // ---- effect strengths per car (Gr.1-Gr.4) ----
        sealed class TuningRow { public string Key; public TrackBar Slider; public Label Pct; public FlatButton Test; }
        readonly System.Collections.Generic.List<TuningRow> tuningRows = new System.Collections.Generic.List<TuningRow>();
        int carId;                    // GT7 car being driven (or last driven); 0 = none yet
        readonly Panel carCard = new Panel { Height = 160, BackColor = Theme.PanelHi, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 6, 0, 6) };
        readonly Label carName = new Label { AutoSize = true, Font = Theme.Section, ForeColor = Theme.Text, UseMnemonic = false };
        readonly Label carBadge = new Label { AutoSize = true, Font = Theme.Bold, Padding = new Padding(6, 1, 6, 1), UseMnemonic = false };
        readonly Label carNumber = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted };
        readonly Label carStatus = new Label { AutoSize = false, Height = 20, Font = Theme.Bold, ForeColor = Theme.Muted, UseMnemonic = false };
        readonly Label carHint = new Label { AutoSize = false, Height = 20, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false };
        readonly FlatButton carReset = new FlatButton("Reset to standard", Theme.Border) { Width = 150, Height = 28 };
        readonly CheckBox perCar = new CheckBox { Text = "Remember settings per car (Gr.1–Gr.4)", AutoSize = true, ForeColor = Theme.Text, UseMnemonic = false };
        readonly CheckBox alsoStd = new CheckBox { Text = "Also change my standard settings", AutoSize = true, ForeColor = Theme.Text, UseMnemonic = false };
        readonly Label ledState = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        readonly FlatButton ledOrderBtn = new FlatButton("Which LED is which?") { Width = 170, Height = 28 };
        readonly FlatButton ledDefaultsBtn = new FlatButton("Default colours") { Width = 140, Height = 28 };
        sealed class LedRow { public string Key; public CheckBox Check; public FlatButton Test; public List<Panel> Swatches = new List<Panel>(); }
        readonly List<LedRow> ledRows = new List<LedRow>();
        bool lastLedFound; string lastLedText, lastLedTest = "";
        readonly FlowLayoutPanel savedList = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(0) };

        static BarMeter Bar(string caption, Color c, bool centered = false)
        {
            return new BarMeter { Caption = caption, BarColor = c, Centered = centered, Height = 44, Margin = new Padding(0, 0, 0, 4) };
        }

        // an effect preview bar with its own strength slider (0..200 %) on the right; the value belongs to
        // the car being driven if it is a Gr.1-Gr.4 car, otherwise to the standard settings
        Control EffectRow(BarMeter bar, string key)
        {
            var panel = new Panel { Height = 48, Margin = new Padding(0, 0, 0, 4), BackColor = Theme.Panel };
            var slider = new TrackBar { Minimum = 0, Maximum = 200, TickStyle = TickStyle.None, Dock = DockStyle.Right, Width = 120, Height = 46, BackColor = Theme.Panel };
            var pct = new Label { Dock = DockStyle.Right, Width = 44, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight };
            var test = new FlatButton("▶") { Dock = DockStyle.Right, Width = 30, Height = 30, Margin = new Padding(0) };
            var tip = new ToolTip(); tip.SetToolTip(test, "Test this effect for a few seconds (GIMX must be running)");
            test.Click += (s, e) => ToggleEffectTest(key);
            tuningRows.Add(new TuningRow { Key = key, Slider = slider, Pct = pct, Test = test });
            slider.Scroll += (s, e) => ChangeTuning(key, slider.Value / 100.0);
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0);
            panel.Controls.Add(bar);
            panel.Controls.Add(pct);
            panel.Controls.Add(slider);
            panel.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Theme.Panel });
            panel.Controls.Add(test);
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
            flow.Controls.Add(Section("Car"));
            BuildCarCard();
            flow.Controls.Add(carCard);
            flow.Controls.Add(Section("Effect preview & per-effect strength"));
            flow.Controls.Add(EffectRow(engine, "engine"));
            flow.Controls.Add(EffectRow(rev, "rev"));
            flow.Controls.Add(EffectRow(spin, "spin"));
            flow.Controls.Add(EffectRow(lockup, "lock"));
            flow.Controls.Add(EffectRow(kerb, "kerb"));
            flow.Controls.Add(EffectRow(shiftBar, "shift"));
            flow.Controls.Add(EffectRow(impactBar, "impact"));
            var statusHost = new Panel { Height = 24, BackColor = Theme.Panel };
            statusHost.Controls.Add(status);
            flow.Controls.Add(statusHost);
            flow.Controls.Add(Section("Cars with their own settings"));
            flow.Controls.Add(savedList);

            flow.Controls.Add(Section("LEDs of a Fanatec wheel on this PC (also SRM kit)"));
            var ledStateHost = new Panel { Height = 36, BackColor = Theme.Panel };
            ledStateHost.Controls.Add(ledState);
            flow.Controls.Add(ledStateHost);
            flow.Controls.Add(LedEffectRow("rev", "Shift lights (top LEDs)", new[] { "rev1", "rev2", "rev3", "revlimit" }));
            flow.Controls.Add(LedEffectRow("lock", "Lock-up (side LEDs)", new[] { "lock" }));
            flow.Controls.Add(LedEffectRow("spin", "Wheelspin (side LEDs)", new[] { "spin" }));
            flow.Controls.Add(LedEffectRow("fuel", "Fuel for < 3 / < 2 laps (bottom LEDs)", new[] { "fuel_warn", "fuel_low" }));
            flow.Controls.Add(LedEffectRow("lastlap", "Last lap (side LEDs, 3 s)", new[] { "lastlap" }));
            flow.Controls.Add(LedEffectRow("finish", "Finish (side LEDs, checkered)", new[] { "finish" }));
            flow.Controls.Add(LedEffectRow("laptime", "Lap time: best / close / slower", new[] { "lap_best", "lap_close", "lap_slow" }));
            flow.Controls.Add(LedEffectRow("gear", "Gear on the wheel's display", new string[0]));
            var ledButtons = new FlowLayoutPanel { Height = 36, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(0, 4, 0, 0) };
            ledOrderBtn.Margin = new Padding(0, 0, 8, 0); ledDefaultsBtn.Margin = new Padding(0);
            new ToolTip().SetToolTip(ledOrderBtn, "Lights the six side LEDs one after another");
            ledOrderBtn.Click += (s, e) => ToggleLedTest("order");
            ledDefaultsBtn.Click += (s, e) => { app.Settings.Leds.ResetColours(); app.Settings.Save(); RefreshLedSwatches(); };
            ledButtons.Controls.Add(ledOrderBtn); ledButtons.Controls.Add(ledDefaultsBtn);
            flow.Controls.Add(ledButtons);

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
            strength.Scroll += (s, e) => ChangeTuning("strength", strength.Value / 100.0);
            ffbButtons.Controls.Add(strengthLabel);
            ffbButtons.Controls.Add(strength);
            var ffbStateHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            ffbStateHost.Controls.Add(ffbState);
            ffbBar.Controls.Add(ffbStateHost);
            ffbBar.Controls.Add(ffbButtons);
            ffbBtn.Click += (s, e) => ToggleFfbEnabled();
            RefreshCar();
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
                else { timer.Stop(); app.Telemetry.DisplayWanted = false; app.Telemetry.FfbTest = false; app.Telemetry.StopEffectTest(); UpdateEffectTestUi(); UpdateFfbUi(); }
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
                ffbState.Text = "ON – engine, kerbs, lock-up, wheelspin, shifts and impacts are added to the steering force while you drive. "
                    + "Effects pause automatically in menus." + hint;
            }
            else
            {
                ffbState.ForeColor = Theme.Muted;
                ffbState.Text = "Off – only the plain steering force from GT7 reaches the wheel. "
                    + "Turn on to feel engine, kerbs, lock-up, wheelspin, shifts and impacts." + hint;
            }
        }

        void ToggleEffectTest(string key)
        {
            if (app.Telemetry.TestEffect == key) { app.Telemetry.StopEffectTest(); UpdateEffectTestUi(); return; }
            app.Telemetry.FfbTest = false;
            app.Telemetry.StartEffectTest(key);
            UpdateEffectTestUi();
            if (!app.GimxRunning)
            {
                ffbState.ForeColor = Theme.Warn;
                ffbState.Text = "GIMX is not running: start it in the Drive tab to feel the test on your wheel.";
            }
        }

        string lastTestShown = "";
        void UpdateEffectTestUi()
        {
            string te = app.Telemetry.TestEffect ?? "";
            if (te == lastTestShown) return;
            if (te.Length == 0) UpdateFfbUi();          // a test ended: the line under the FFB switch shows the normal state again
            lastTestShown = te;
            foreach (var r in tuningRows)
            {
                bool on = r.Key == te;
                r.Test.Text = on ? "■" : "▶";
                r.Test.Fill = on ? Theme.Ok : Theme.PanelHi;
                r.Test.Invalidate();
            }
        }

        void ToggleFfbTest()
        {
            app.Telemetry.StopEffectTest();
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

        // ---- the "Car" card and the per-car strengths ----

        void BuildCarCard()
        {
            var line1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 30, WrapContents = false, BackColor = Theme.PanelHi, Padding = new Padding(0) };
            carName.Margin = new Padding(0, 2, 10, 0);
            carBadge.Margin = new Padding(0, 5, 10, 0);
            carNumber.Margin = new Padding(0, 8, 0, 0);
            line1.Controls.Add(carName); line1.Controls.Add(carBadge); line1.Controls.Add(carNumber);
            carStatus.Dock = DockStyle.Top; carHint.Dock = DockStyle.Top;
            var line4 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false, BackColor = Theme.PanelHi, Padding = new Padding(0, 4, 0, 0) };
            carReset.Margin = new Padding(0, 0, 14, 0);
            perCar.Margin = new Padding(0, 5, 0, 0);
            line4.Controls.Add(carReset); line4.Controls.Add(perCar);
            var line5 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 28, WrapContents = false, BackColor = Theme.PanelHi, Padding = new Padding(0, 2, 0, 0) };
            alsoStd.Margin = new Padding(164, 2, 0, 0);
            line5.Controls.Add(alsoStd);
            // docked to the top: added bottom-up
            carCard.Controls.Add(line5); carCard.Controls.Add(line4); carCard.Controls.Add(carHint); carCard.Controls.Add(carStatus); carCard.Controls.Add(line1);
            perCar.Checked = app.Settings.PerCarFfb;
            perCar.CheckedChanged += (s, e) => { app.Settings.PerCarFfb = perCar.Checked; app.Settings.Save(); RefreshCar(); };
            alsoStd.Checked = app.Settings.AlsoChangeStandard;
            alsoStd.CheckedChanged += (s, e) => { app.Settings.AlsoChangeStandard = alsoStd.Checked; app.Settings.Save(); RefreshCar(); };
            carReset.Click += (s, e) => { app.Settings.ForgetCar(carId); app.Settings.Save(); RefreshCar(); };
        }

        void ChangeTuning(string key, double value)
        {
            app.Settings.SetTuning(carId, key, value);
            app.Settings.Save();
            RefreshCar();
        }

        /// <summary>Shows the car being driven and puts the sliders to the strengths that apply to it.</summary>
        void RefreshCar()
        {
            var st = app.Settings;
            string group = CarDb.RaceGroup(carId);
            bool own = st.HasOwnTuning(carId);
            var eff = st.EffectiveTuning(carId);
            var std = st.StandardTuning();

            carName.Text = carId > 0 ? CarDb.Name(carId) : "No car yet";
            carNumber.Text = carId > 0 ? "GT7 car #" + carId : "";
            carBadge.Visible = carId > 0;
            carBadge.Text = group ?? "Road car";
            carBadge.BackColor = group != null ? Theme.Accent : Theme.Border;
            carBadge.ForeColor = group != null ? Color.FromArgb(11, 18, 32) : Theme.Text;
            carReset.Visible = own;
            alsoStd.Enabled = group != null && st.PerCarFfb;
            if (carId <= 0)
            {
                carStatus.ForeColor = Theme.Muted; carStatus.Text = "Standard settings";
                carHint.Text = "Drive a car in GT7: Gr.1–Gr.4 cars can have their own settings.";
            }
            else if (group == null)
            {
                carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings";
                carHint.Text = "Only Gr.1–Gr.4 cars get their own settings. Changes here change your standard settings.";
            }
            else if (!st.PerCarFfb)
            {
                carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings (per-car settings are off)";
                carHint.Text = "Tick the box below to give Gr.1–Gr.4 cars their own settings.";
            }
            else if (own)
            {
                carStatus.ForeColor = Theme.Ok; carStatus.Text = "✓ Own settings for this car loaded";
                carHint.Text = st.AlsoChangeStandard
                    ? "Changes are saved for this car and in your standard settings."
                    : "Changes are saved for this car and loaded the next time you drive it.";
            }
            else
            {
                carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings";
                carHint.Text = st.AlsoChangeStandard
                    ? "Move a slider: this car gets its own settings, and your standard settings change too."
                    : "Move a slider to give this car its own settings.";
            }

            int sv = (int)Math.Round(Math.Max(0, Math.Min(1, eff.Strength)) * 100);
            if (strength.Value != sv) strength.Value = sv;
            strengthLabel.Text = "Strength " + sv + "%";
            strengthLabel.ForeColor = own && Math.Abs(eff.Strength - std.Strength) > 0.004 ? Theme.Accent : Theme.Muted;
            foreach (var r in tuningRows)
            {
                double v = eff.Get(r.Key);
                int iv = (int)Math.Round(Math.Max(0, Math.Min(2, v)) * 100);
                if (r.Slider.Value != iv) r.Slider.Value = iv;
                r.Pct.Text = iv + "%";
                r.Pct.ForeColor = own && Math.Abs(v - std.Get(r.Key)) > 0.004 ? Theme.Accent : Theme.Muted;
            }
            RebuildSavedList();
        }

        // one LED effect: on/off, its colours (click to change), the lap-time threshold, and a test button
        Control LedEffectRow(string key, string text, string[] colourKeys)
        {
            var row = new FlowLayoutPanel { Height = 32, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            var r = new LedRow { Key = key };
            r.Check = new CheckBox { Text = text, AutoSize = false, Width = 290, Height = 26, ForeColor = Theme.Text, UseMnemonic = false, Margin = new Padding(0, 3, 6, 0),
                                     Checked = LedEffectOn(key) };
            r.Check.CheckedChanged += (s, e) =>
            {
                if (key == "rev") app.Settings.WheelShiftLights = r.Check.Checked;
                else if (key == "gear") app.Settings.Leds.Gear = r.Check.Checked;
                else app.Settings.Leds.SetOn(key, r.Check.Checked);
                app.Settings.Save();
                lastLedText = null; UpdateLedUi();
            };
            row.Controls.Add(r.Check);
            var tip = new ToolTip();
            // fixed-width columns, so the test buttons line up
            var swatches = new FlowLayoutPanel { Width = 120, Height = 30, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            var extra = new FlowLayoutPanel { Width = 118, Height = 30, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            row.Controls.Add(swatches); row.Controls.Add(extra);
            foreach (var ck in colourKeys)
            {
                string colourKey = ck;
                var sw = new Panel { Width = 24, Height = 22, Margin = new Padding(0, 5, 5, 0), Cursor = Cursors.Hand, BorderStyle = BorderStyle.FixedSingle, Tag = colourKey };
                tip.SetToolTip(sw, "Click to choose the colour");
                sw.Click += (s, e) => PickLedColour(key, colourKey);
                r.Swatches.Add(sw);
                swatches.Controls.Add(sw);
            }
            if (key == "rev")
            {
                var startPct = new NumericUpDown { Minimum = 50, Maximum = 98, DecimalPlaces = 0, Increment = 1, Width = 52, Margin = new Padding(0, 4, 2, 0),
                                                   Value = (decimal)Math.Max(50, Math.Min(98, app.Settings.Leds.ShiftStartPercent)) };
                tip.SetToolTip(startPct, "The LEDs start at this % of the rpm where GT7 flashes its shift light; all blink from there on");
                startPct.ValueChanged += (s, e) => { app.Settings.Leds.ShiftStartPercent = (double)startPct.Value; app.Settings.Save(); };
                extra.Controls.Add(startPct);
                extra.Controls.Add(new Label { Text = "% = start", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 8, 6, 0) });
            }
            if (key == "laptime")
            {
                var close = new NumericUpDown { Minimum = 0, Maximum = 5, DecimalPlaces = 1, Increment = 0.1m, Width = 52, Margin = new Padding(0, 4, 2, 0),
                                                Value = (decimal)Math.Max(0, Math.Min(5, app.Settings.Leds.LapCloseSeconds)) };
                tip.SetToolTip(close, "\"Close\" (yellow) = at most this many seconds slower than your best lap");
                close.ValueChanged += (s, e) => { app.Settings.Leds.LapCloseSeconds = (double)close.Value; app.Settings.Save(); };
                extra.Controls.Add(close);
                extra.Controls.Add(new Label { Text = "s = close", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 8, 6, 0) });
            }
            r.Test = new FlatButton("▶") { Width = 30, Height = 28, Margin = new Padding(0, 2, 0, 0) };
            tip.SetToolTip(r.Test, "Show this effect on the wheel for a few seconds");
            r.Test.Click += (s, e) => ToggleLedTest(key);
            row.Controls.Add(r.Test);
            ledRows.Add(r);
            RefreshLedSwatches();
            return row;
        }

        bool LedEffectOn(string key)
        {
            return key == "rev" ? app.Settings.WheelShiftLights : key == "gear" ? app.Settings.Leds.Gear : app.Settings.Leds.On(key);
        }

        void ToggleLedTest(string key)
        {
            if (app.Telemetry.LedTest == key) app.Telemetry.StopLedTest(); else app.Telemetry.StartLedTest(key);
            UpdateLedUi();
        }

        void PickLedColour(string effect, string colourKey)
        {
            int rgb = app.Settings.Leds.Colour(colourKey);
            using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                app.Settings.Leds.SetColour(colourKey, (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B);
            }
            app.Settings.Save();
            RefreshLedSwatches();
            if (app.Telemetry.LedFound) app.Telemetry.StartLedTest(effect);   // show the new colour on the wheel
        }

        void RefreshLedSwatches()
        {
            foreach (var r in ledRows)
                foreach (var sw in r.Swatches)
                {
                    int rgb = app.Settings.Leds.Colour((string)sw.Tag);
                    sw.BackColor = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                }
        }

        void UpdateLedUi()
        {
            var st = app.Settings;
            bool on = st.WheelShiftLights || st.Leds.AnySideOn || st.Leds.Gear, found = app.Telemetry.LedFound;
            string text = !on ? "All LED effects are off: GIMX Cockpit leaves the wheel's LEDs alone."
                : found ? "Wheel found (" + app.Telemetry.LedDevice + (app.Telemetry.DisplayFound ? ", with display output" : ", no display output") + "). Close the Fanatec App while driving, it controls the LEDs too."
                : "No Fanatec wheel found. Plug in its USB cable; GIMX Cockpit looks for it every few seconds.";
            string test = app.Telemetry.LedTest ?? "";
            if (found == lastLedFound && text == lastLedText && test == lastLedTest) return;
            lastLedFound = found; lastLedText = text; lastLedTest = test;
            ledState.Text = text;
            ledState.ForeColor = on && found ? Theme.Ok : Theme.Muted;
            foreach (var r in ledRows)
            {
                bool effOn = LedEffectOn(r.Key);
                r.Test.Enabled = found && effOn;
                r.Test.Text = test == r.Key ? "■" : "▶";
            }
            ledOrderBtn.Enabled = found;
            ledOrderBtn.Text = test == "order" ? "Stop" : "Which LED is which?";
        }

        string savedListKey;
        void RebuildSavedList()
        {
            var ids = app.Settings.SavedCars();
            string key = carId + ":" + string.Join(",", ids.Select(i => i.ToString()).ToArray());
            if (key == savedListKey) return;    // unchanged: don't rebuild while a slider is dragged
            savedListKey = key;
            savedList.SuspendLayout();
            foreach (Control c in savedList.Controls.Cast<Control>().ToList()) { savedList.Controls.Remove(c); c.Dispose(); }
            int w = Math.Max(200, flow.ClientSize.Width - 24);
            if (ids.Count == 0)
                savedList.Controls.Add(new Label { Text = "None yet: move a slider while driving a Gr.1–Gr.4 car.", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 2, 0, 6), UseMnemonic = false });
            foreach (int id in ids)
            {
                int car = id;
                var row = new Panel { Width = w, Height = 30, BackColor = Theme.Panel, Margin = new Padding(0) };
                var del = new FlatButton("✕") { Width = 34, Height = 26, Dock = DockStyle.Right };
                del.Click += (s, e) => { app.Settings.ForgetCar(car); app.Settings.Save(); RefreshCar(); };
                var grp = new Label { Dock = DockStyle.Left, Width = 52, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Font = Theme.Bold,
                                      Text = CarDb.RaceGroup(car) ?? "–" };
                var text = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, UseMnemonic = false,
                                       Text = CarDb.Name(car) + (car == carId ? "     (driving now)" : "") };
                row.Controls.Add(text); row.Controls.Add(grp); row.Controls.Add(del);
                savedList.Controls.Add(row);
            }
            savedList.ResumeLayout();
        }

        static Label Section(string t) { return new Label { Text = t, UseMnemonic = false, AutoSize = false, Height = 26, Font = Theme.Bold, ForeColor = Theme.Muted, TextAlign = ContentAlignment.BottomLeft }; }

        void LayoutWidths()
        {
            int w = flow.ClientSize.Width - 24;
            if (w < 50) return;
            foreach (Control c in flow.Controls) c.Width = w;
            foreach (Control c in savedList.Controls) if (c is Panel) c.Width = w;
        }


        void Refresh2()
        {
            Telemetry t; Effects e;
            rx.GetLatest(out t, out e);
            UpdateWheels(rx.Connected, t);
            UpdateEffectTestUi();
            UpdateLedUi();

            if (app.Telemetry.FfbEnabled != lastFfbEnabled || app.Telemetry.FfbTest != lastFfbTest)
            {
                lastFfbEnabled = app.Telemetry.FfbEnabled;
                lastFfbTest = app.Telemetry.FfbTest;
                UpdateFfbUi();
            }

            string ip = app.Settings.Ps5Ip;
            if (string.IsNullOrEmpty(ip)) { status.Text = "No PS5 IP set — enter it in Settings to see GT7 data (the wheel above still works)."; ClearTelemetry(); return; }

            if (rx.Connected && t.Valid && t.CarId > 0 && t.CarId != carId) { carId = t.CarId; RefreshCar(); }

            if (rx.Connected && t.Valid)
            {
                readout.ForeColor = Theme.Text;
                readout.Text = ((int)t.Rpm) + " rpm     Gear " + t.GearText + "     " + ((int)(t.CarMs * 3.6f)) + " km/h";
                throttle.Set(t.Throttle01);
                brake.Set(t.Brake01);
                for (int i = 0; i < 4; i++) { float s = t.Slip(i); slip[i].Set(Clamp(s - 1, -1, 1), s.ToString("0.00")); }
                engine.Set(e.EngineAmp, ((int)(e.EngineAmp * 100)) + "% @ " + ((int)e.EngineHz) + " Hz");
                rev.Set(e.RevLimit); spin.Set(e.Wheelspin); lockup.Set(e.Lockup); kerb.Set(e.Kerb); shiftBar.Set(e.Shift); impactBar.Set(e.Impact);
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
            engine.Set(0); rev.Set(0); spin.Set(0); lockup.Set(0); kerb.Set(0); shiftBar.Set(0); impactBar.Set(0);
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
