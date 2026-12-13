using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// "Dashboard": the live data to look at. The three wheels (yours, what GIMX sends, GT7's), the car's numbers,
    /// the tyres seen from above, lap times, the effects right now and fuel. Nothing to set here (that is GT7 FFB).
    /// </summary>
    sealed class DashboardPage : UserControl
    {
        readonly AppState app;
        readonly TelemetryReceiver rx;
        readonly Timer timer = new Timer { Interval = 50 };

        readonly Label rpm = Num(), gear = Num(), speed = Num();
        readonly LedStrip shiftLights = new LedStrip { Dock = DockStyle.Top, Height = 14 };
        readonly BarMeter throttle = new BarMeter { Caption = "Throttle", BarColor = Theme.Ok, Compact = true, CaptionWidth = 70, Height = 22, Dock = DockStyle.Top };
        readonly BarMeter brake = new BarMeter { Caption = "Brake", BarColor = Theme.Error, Compact = true, CaptionWidth = 70, Height = 22, Dock = DockStyle.Top };

        readonly RimGauge realWheel = new RimGauge { PlayStation = false, Dock = DockStyle.Fill };   // physical wheel base
        readonly RimGauge txWheel = new RimGauge { PlayStation = true, Dock = DockStyle.Fill };       // what GIMX sends to the console
        readonly RimGauge gameWheel = new RimGauge { PlayStation = true, Dock = DockStyle.Fill };     // actual in-game angle (GT7 packet B)

        readonly CarTyres tyres = new CarTyres { Dock = DockStyle.Fill };
        readonly Label lapHead = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Theme.Muted, BackColor = Theme.Panel, Font = Theme.Cap, TextAlign = ContentAlignment.MiddleRight };
        readonly Label running = new Label { Dock = DockStyle.Top, Height = 44, Font = Theme.NumberSmall, ForeColor = Theme.Text, BackColor = Theme.Selected, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 12, 0) };
        readonly ListView lapList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                                                   BorderStyle = BorderStyle.None, BackColor = Theme.Panel, ForeColor = Theme.Text, Font = Theme.Body };
        readonly BarMeter[] effects = new BarMeter[7];
        static readonly string[] EffectNames = { "Engine vibration", "Rev limit", "Wheelspin", "Lock-up", "Kerb / bump", "Shift", "Impact" };
        readonly Label fuelNow = new Label { AutoSize = true, Font = Theme.Number, ForeColor = Theme.Text };
        readonly Label fuelCap = new Label { AutoSize = true, Font = Theme.Body, ForeColor = Theme.Muted };
        readonly BarMeter fuelBar = new BarMeter { Compact = true, CaptionWidth = 0, Caption = "", BarColor = Theme.Ok, Height = 20, ValueText = "" };
        readonly Label fuelInfo = new Label { AutoSize = true, Font = Theme.Body, ForeColor = Theme.Muted, UseMnemonic = false };
        readonly Label fuelVerdict = new Label { AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Muted, UseMnemonic = false };

        readonly Label status = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        readonly FlatButton recordBtn = new FlatButton("● Record CSV") { Width = 160, Height = 34, Dock = DockStyle.Right };
        readonly Label recordState = new Label { AutoSize = false, Dock = DockStyle.Right, Width = 420, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false };
        string lapKey;

        static Label Num() { return new Label { AutoSize = true, Font = Theme.Number, ForeColor = Theme.Text, Text = "–", Margin = new Padding(0) }; }

        public DashboardPage(AppState state)
        {
            app = state;
            if (app.Telemetry == null) app.StartServices();
            rx = app.Telemetry.Rx;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(24, 8, 24, 16);

            var page = new ScrollPage();
            Controls.Add(page);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4, BackColor = Theme.Back, Padding = new Padding(0) };
            for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 136));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            page.Inner.Controls.Add(grid);
            page.ContentHeight = 136 + 300 + 300 + 48 + 4;

            // live numbers, shift lights, throttle and brake
            var live = new Card { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            var liveRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Theme.Panel }; liveRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            liveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            liveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            liveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            liveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            liveRow.Controls.Add(Stat("RPM", rpm), 0, 0);
            gear.ForeColor = Theme.Accent;
            liveRow.Controls.Add(Stat("Gear", gear), 1, 0);
            liveRow.Controls.Add(Stat("km/h", speed), 2, 0);
            var bars = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(10, 12, 0, 0) };
            bars.Controls.Add(brake); bars.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Panel });
            bars.Controls.Add(throttle); bars.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Theme.Panel });
            bars.Controls.Add(shiftLights);
            liveRow.Controls.Add(bars, 3, 0);
            live.Controls.Add(liveRow);
            grid.Controls.Add(live, 0, 0);
            grid.SetColumnSpan(live, 3);

            // the three wheels
            var steer = new Card("Steering  ·  your wheel · sent to the PS5 · in GT7") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 10) };
            var wheels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel }; wheels.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) wheels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            wheels.Controls.Add(realWheel, 0, 0); wheels.Controls.Add(txWheel, 1, 0); wheels.Controls.Add(gameWheel, 2, 0);
            steer.Controls.Add(wheels);
            grid.Controls.Add(steer, 0, 1);
            grid.SetColumnSpan(steer, 2);

            // lap times
            var lapsCard = new Card("Lap times") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 10) };
            lapList.Columns.Add("Lap", 60); lapList.Columns.Add("Time", 120); lapList.Columns.Add("Δ best", 90, HorizontalAlignment.Right);
            lapList.OwnerDraw = true;
            lapList.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.Small, e.Bounds, Theme.Muted,
                    (e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
            };
            lapList.DrawItem += (s, e) => { using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds); };
            lapList.DrawSubItem += (s, e) =>
            {
                using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Right, e.Bounds.Top);
                var col = e.SubItem.ForeColor;
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.ColumnIndex == 0 ? Theme.Body : Theme.Mono, e.Bounds, col,
                    (e.ColumnIndex == 2 ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
            };
            var lapBody = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            lapBody.Controls.Add(lapList);
            lapBody.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Theme.Panel });
            lapBody.Controls.Add(running);
            lapsCard.Controls.Add(lapBody);
            lapsCard.Controls.Add(lapHead);
            lapHead.Dock = DockStyle.None; lapHead.SetBounds(0, 10, 10, 22); lapHead.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lapsCard.Resize += (s, e) => { lapHead.SetBounds(lapsCard.Width - 200, 12, 182, 22); lapList.Columns[1].Width = Math.Max(90, lapList.ClientSize.Width - 160); };
            grid.Controls.Add(lapsCard, 2, 1);

            // tyres
            var tyreCard = new Card("Tyres  ·  °C · slip") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 10) };
            tyreCard.Controls.Add(tyres);
            grid.Controls.Add(tyreCard, 0, 2);

            // effects right now
            var effCard = new Card("Effects right now") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 10, 10) };
            var effFlow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, BackColor = Theme.Panel };
            for (int i = 0; i < 7; i++)
            {
                effects[i] = new BarMeter { Caption = EffectNames[i], Compact = true, CaptionWidth = 130, Height = 24, Dock = DockStyle.Top, BarColor = Theme.Accent, Margin = new Padding(0, 0, 0, 4) };
                effFlow.Controls.Add(effects[i], 0, i);
            }
            var adjust = new LinkLabel { Text = "Adjust the strengths in GT7 FFB →", AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Text, Font = Theme.Small, Margin = new Padding(0, 6, 0, 0) };
            adjust.LinkClicked += (s, e) => { if (GoToFfb != null) GoToFfb(); };
            effFlow.Controls.Add(adjust, 0, 7);
            effCard.Controls.Add(effFlow);
            grid.Controls.Add(effCard, 1, 2);

            // fuel
            var fuelCard = new Card("Fuel") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 10) };
            var fuelFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
            var fuelTop = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            fuelCap.Margin = new Padding(6, 22, 0, 0);
            fuelTop.Controls.Add(fuelNow); fuelTop.Controls.Add(fuelCap);
            fuelFlow.Controls.Add(fuelTop);
            fuelBar.Width = 300; fuelBar.Margin = new Padding(0, 6, 0, 10);
            fuelFlow.Controls.Add(fuelBar);
            fuelFlow.Controls.Add(fuelInfo);
            fuelVerdict.Margin = new Padding(0, 10, 0, 0);
            fuelFlow.Controls.Add(fuelVerdict);
            fuelFlow.Resize += (s, e) => fuelBar.Width = Math.Max(100, fuelFlow.ClientSize.Width - 6);
            fuelCard.Controls.Add(fuelFlow);
            grid.Controls.Add(fuelCard, 2, 2);

            // status and recording
            var bottom = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, Padding = new Padding(4, 6, 0, 6) };
            bottom.Controls.Add(status);
            bottom.Controls.Add(recordState);
            bottom.Controls.Add(recordBtn);
            grid.Controls.Add(bottom, 0, 3);
            grid.SetColumnSpan(bottom, 3);
            recordBtn.Click += (s, e) => ToggleRecord();
            new ToolTip().SetToolTip(recordBtn, "Record the telemetry to a CSV file (for tuning the effects)");

            timer.Tick += (s, e) => Tick();
            VisibleChanged += (s, e) => { if (Visible) timer.Start(); else timer.Stop(); };
        }

        /// <summary>Raised by "Adjust the strengths" (the main form shows GT7 FFB).</summary>
        public event Action GoToFfb;

        static Control Stat(string caption, Label value)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0) };
            var c = new Label { Text = caption.ToUpperInvariant(), AutoSize = true, Font = Theme.Cap, ForeColor = Theme.Muted, Location = new Point(0, 8) };
            value.Location = new Point(-4, 26);
            p.Controls.Add(value); p.Controls.Add(c);
            return p;
        }

        void ToggleRecord()
        {
            if (rx.Recording) { rx.StopRecording(); UpdateRecordUi(); return; }
            string ip = app.Settings.Ps5Ip;
            if (string.IsNullOrEmpty(ip)) { recordState.ForeColor = Theme.Warn; recordState.Text = "Set the PS5 IP in Settings first."; return; }
            if (!rx.Running) rx.Start(ip);
            string path = rx.StartRecording(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings"));
            if (path == null) { recordState.ForeColor = Theme.Error; recordState.Text = rx.Status; }
            UpdateRecordUi();
        }

        void UpdateRecordUi()
        {
            if (rx.Recording)
            {
                recordBtn.Text = "■ Stop recording";
                recordState.ForeColor = Theme.Ok;
                recordState.Text = "Recording … " + rx.RecordedRows + " rows";
            }
            else
            {
                recordBtn.Text = "● Record CSV";
                if (!string.IsNullOrEmpty(rx.RecordPath) && rx.RecordedRows > 0) { recordState.ForeColor = Theme.Muted; recordState.Text = "Saved " + rx.RecordedRows + " rows to " + rx.RecordPath; }
            }
        }

        void Tick()
        {
            Telemetry t; Effects e;
            rx.GetLatest(out t, out e);
            UpdateWheels(rx.Connected, t);
            UpdateRecordUi();
            string ip = app.Settings.Ps5Ip;
            bool live = !string.IsNullOrEmpty(ip) && rx.Connected && t.Valid;
            if (live)
            {
                rpm.Text = ((int)t.Rpm).ToString(); gear.Text = t.GearText; speed.Text = ((int)(t.CarMs * 3.6f)).ToString();
                rpm.ForeColor = speed.ForeColor = Theme.Text;
                shiftLights.Set(ShiftLights.Compute(t.Rpm, t.MinAlertRpm, app.Telemetry.Clock, app.Settings.Leds));
                throttle.Set(t.Throttle01); brake.Set(t.Brake01);
                var slips = new float[4]; for (int i = 0; i < 4; i++) slips[i] = t.Slip(i);
                tyres.Set(t.TyreTemp, slips);
                float[] ev = { e.EngineAmp, e.RevLimit, e.Wheelspin, e.Lockup, e.Kerb, e.Shift, e.Impact };
                for (int i = 0; i < 7; i++) effects[i].Set(ev[i]);
                UpdateFuel(t);
                status.Text = "GT7 connected to " + ip + "  ·  " + rx.PacketsPerSecond + " packets/s  ·  reading only";
            }
            else
            {
                rpm.Text = gear.Text = speed.Text = "–";
                shiftLights.Set(new ushort[9]);
                throttle.Set(0); brake.Set(0); tyres.Set(null, null);
                foreach (var b in effects) b.Set(0);
                fuelNow.Text = "–"; fuelCap.Text = ""; fuelBar.Set(0, ""); fuelInfo.Text = ""; fuelVerdict.Text = "";
                status.Text = string.IsNullOrEmpty(ip) ? "No PS5 IP set: enter it in Settings to see GT7 data (the wheels above work without it)."
                                                       : "GT7: " + rx.Status + "  (" + ip + ")";
            }
            UpdateLaps();
        }

        void UpdateFuel(Telemetry t)
        {
            if (t.FuelCapacity <= 0) { fuelNow.Text = "–"; fuelCap.Text = ""; fuelInfo.Text = "No fuel data for this car."; fuelVerdict.Text = ""; return; }
            fuelNow.Text = t.Fuel.ToString("0.0");
            fuelCap.Text = "/ " + t.FuelCapacity.ToString("0") + " l";
            double f = t.Fuel / t.FuelCapacity;
            fuelBar.BarColor = app.Telemetry.FuelLevel >= 2 ? Theme.Error : app.Telemetry.FuelLevel == 1 ? Theme.Warn : Theme.Ok;
            fuelBar.Set(f, "");
            double perLap = app.Telemetry.FuelPerLap, left = app.Telemetry.FuelLapsLeft;
            fuelInfo.Text = double.IsNaN(perLap) ? "Fuel per lap: after the first full lap"
                          : left.ToString("0.0") + " laps left  ·  " + perLap.ToString("0.0") + " l per lap";
            int toGo = t.TotalLaps > 0 && t.Lap >= 1 ? t.TotalLaps - t.Lap + 1 : 0;
            if (double.IsNaN(perLap) || toGo <= 0) { fuelVerdict.Text = ""; return; }
            bool enough = left >= toGo;
            fuelVerdict.ForeColor = enough ? Theme.Ok : Theme.Warn;
            fuelVerdict.Text = enough ? "✓ Enough to the finish (" + toGo + (toGo == 1 ? " lap" : " laps") + " to go)"
                                      : "Not enough to the finish (" + toGo + " laps to go)";
        }

        void UpdateLaps()
        {
            var lt = app.Telemetry.Laps;
            double run = lt.Running(app.Telemetry.Clock);
            lapHead.Text = lt.CurrentLap > 0 ? ("LAP " + lt.CurrentLap + (lt.TotalLaps > 0 ? " / " + lt.TotalLaps : "")) : "";
            running.Text = double.IsNaN(run) ? "–" : "Lap " + lt.CurrentLap + "   " + LapTimer.Format((int)(run * 1000)).Replace(",", ".");
            var laps = lt.Completed();
            int best = lt.BestMs();
            string key = best + ":" + string.Join(",", laps.Select(l => l.Number + "=" + l.Ms).ToArray());
            if (key == lapKey) return;
            lapKey = key;
            lapList.BeginUpdate();
            lapList.Items.Clear();
            if (laps.Count == 0)
            {
                var it = new ListViewItem("–") { UseItemStyleForSubItems = false };
                it.SubItems.Add("No laps yet").ForeColor = Theme.Muted; it.SubItems.Add("");
                it.ForeColor = Theme.Muted;
                lapList.Items.Add(it);
            }
            foreach (var l in laps)
            {
                var it = new ListViewItem(l.Number.ToString()) { UseItemStyleForSubItems = false, ForeColor = Theme.Text };
                bool isBest = l.Ms == best;
                double d = (l.Ms - best) / 1000.0;
                var tsub = it.SubItems.Add(LapTimer.Format(l.Ms)); tsub.ForeColor = isBest ? Theme.Ok : Theme.Text;
                var dsub = it.SubItems.Add(isBest ? "best" : "+" + d.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                dsub.ForeColor = isBest ? Theme.Ok : d <= app.Settings.Leds.LapCloseSeconds ? Theme.Warn : Theme.Error;
                lapList.Items.Add(it);
            }
            lapList.EndUpdate();
        }

        // three wheels: your real wheel base, what GIMX transmits, and the actual in-game angle (GT7 packet B)
        void UpdateWheels(bool haveTelemetry, Telemetry t)
        {
            if (app.GimxRunning)
            {
                int baseRange = app.Profile == null ? 0 : app.Profile.ForceFeedback.WheelRange;
                var phys = app.RunningPhysicalAngle();
                realWheel.Set(phys, phys.HasValue && baseRange > 0 ? Math.Abs(phys.Value) / (baseRange / 2.0) : 0, false,
                              baseRange > 0 ? baseRange + "°" : "?", "WHEEL BASE", "Your wheel");
                double game = app.GameWheelAngle(), half = app.GameRange / 2;
                bool atLock = Math.Abs(game) >= half - 0.5;
                txWheel.Set(game, half > 0 ? Math.Abs(game) / half : 0, atLock,
                            ((int)Math.Round(app.GameRange)) + "°", "TRANSMITTED", "Sent to the PS5");
                txWheel.SetPressed(app.EmulatedAxes.Where(kv => kv.Value != 0 && kv.Key != "wheel" && kv.Key != "gas"
                                                              && kv.Key != "brake" && kv.Key != "clutch").Select(kv => kv.Key));
            }
            else
            {
                realWheel.Set(null, 0, false, "–", "WHEEL BASE", "Your wheel (GIMX off)");
                txWheel.Set(null, 0, false, "–", "TRANSMITTED", "GIMX not running");
                txWheel.SetPressed(null);
            }
            if (haveTelemetry && t.Valid && t.HasMotion)
            {
                // GT7 counts the wheel rotation positive to the LEFT; the other two wheels count right as positive
                double deg = -t.SteerAngle * 180.0 / Math.PI;
                double gameHalf = app.GimxRunning ? app.GameRange / 2 : 0;
                gameWheel.Set(deg, gameHalf > 0 ? Math.Min(1.0, Math.Abs(deg) / gameHalf) : 0, false,
                              ((int)Math.Round(deg)) + "°", "IN GAME", "In GT7");
            }
            else gameWheel.Set(null, 0, false, "–", "IN GAME", app.GimxRunning ? "In GT7 (needs GT7 driving)" : "In GT7");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Stop();
            base.Dispose(disposing);
        }
    }
}
