using System;
using System.Drawing;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>Two steps: pedal released, then pressed fully a few times.</summary>
    sealed class CalibrationDialog : Form
    {
        readonly AppState app;
        readonly AxisMapping pedal;
        readonly Label step = Theme.MakeLabel("", Theme.Section);
        readonly Label text = Theme.MakeLabel("", Theme.Body, Theme.Muted);
        readonly BarMeter raw = new BarMeter { Caption = "Raw value", Centered = true };
        readonly BarMeter result = new BarMeter { Caption = "Result", BarColor = Theme.Ok };
        readonly FlatButton next = new FlatButton("Next", Theme.Accent) { Width = 110 };
        readonly FlatButton cancel = new FlatButton("Cancel") { Width = 110 };
        readonly Timer timer = new Timer { Interval = 30 };
        PedalCalibrator calibrator;
        public PedalCalibration Result { get; private set; }

        public CalibrationDialog(AppState state, AxisMapping mapping, string name)
        {
            app = state; pedal = mapping;
            Text = name + " – calibration";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            BackColor = Theme.Panel; ForeColor = Theme.Text;
            ClientSize = new Size(440, 300);

            step.Location = new Point(20, 18);
            text.Location = new Point(20, 50); text.MaximumSize = new Size(400, 0);
            raw.SetBounds(20, 104, 400, 44);
            result.SetBounds(20, 160, 400, 44);
            result.Visible = false;
            next.Location = new Point(190, 248);
            cancel.Location = new Point(310, 248);
            Controls.AddRange(new Control[] { step, text, raw, result, next, cancel });

            next.Click += (s, e) => Next();
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            timer.Tick += (s, e) => Tick();

            step.Text = "1. Release the pedal";
            text.Text = "Take your foot off the pedal and click \"Next\".";
            timer.Start();
        }

        int? Value()
        {
            app.Input.Poll();
            return app.Input.AxisValue(pedal.Input);
        }

        void Next()
        {
            var v = Value();
            if (!v.HasValue) { text.Text = "The pedal is not connected."; text.ForeColor = Theme.Error; return; }
            if (calibrator == null)
            {
                calibrator = new PedalCalibrator(pedal.Input, v.Value);
                step.Text = "2. Press the pedal all the way";
                text.Text = "Now press the pedal all the way down two or three times and release it. Then click \"Done\".";
                next.Text = "Done";
                result.Visible = true;
                return;
            }
            if (!calibrator.IsUsable)
            {
                text.Text = "Hardly any movement detected – please press the pedal all the way.";
                text.ForeColor = Theme.Warn;
                return;
            }
            Result = calibrator.Result();
            DialogResult = DialogResult.OK;
            Close();
        }

        void Tick()
        {
            var v = Value();
            raw.Set(v.HasValue ? v.Value / 32768.0 : 0, v.HasValue ? v.Value.ToString() : "–");
            if (calibrator != null && v.HasValue)
            {
                calibrator.Update(v.Value);
                var r = calibrator.Result();
                if (calibrator.IsUsable)
                {
                    int lv, hv, lc, hc;
                    r.ToCorrection(out lv, out hv, out lc, out hc);
                    result.Set(Math.Max(0, Math.Min(1, PedalCalibration.Apply(v.Value, lv, hv, lc, hc) / 32767.0)));
                }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            base.OnFormClosed(e);
        }
    }
}
