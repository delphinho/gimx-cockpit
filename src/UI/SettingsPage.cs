using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>"Settings" page: where GIMX and its profiles are.</summary>
    sealed class SettingsPage : UserControl
    {
        readonly AppState app;
        readonly TextBox exeBox = new TextBox { Width = 460 };
        readonly TextBox dirBox = new TextBox { Width = 460 };
        readonly NumericUpDown delay = new NumericUpDown { Minimum = 1, Maximum = 60, Width = 70 };
        readonly Label exeState = Theme.MakeLabel("", Theme.Small);
        readonly Label dirState = Theme.MakeLabel("", Theme.Small);
        public event Action PathsChanged;

        public SettingsPage(AppState state)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var card = new Card("Settings") { Dock = DockStyle.Fill };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, AutoScroll = true };
            card.Controls.Add(flow);
            Controls.Add(card);
            foreach (Control c in new Control[] { exeBox, dirBox, delay }) Theme.Style(c);

            flow.Controls.Add(Theme.MakeLabel("GIMX program (gimx.exe)", Theme.Bold));
            flow.Controls.Add(Row(exeBox, "Browse …", () =>
            {
                using (var d = new OpenFileDialog { Filter = "gimx.exe|gimx.exe|Programs|*.exe", FileName = "gimx.exe" })
                    if (d.ShowDialog(this) == DialogResult.OK) exeBox.Text = d.FileName;
            }));
            flow.Controls.Add(exeState);
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("Folder with the GIMX profiles (set by GIMX)", Theme.Bold));
            dirBox.ReadOnly = true;
            flow.Controls.Add(Row(dirBox, "Open folder", () =>
            {
                try { System.IO.Directory.CreateDirectory(app.ConfigDir); System.Diagnostics.Process.Start(app.ConfigDir); } catch (Exception) { }
            }));
            flow.Controls.Add(dirState);
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("Delay before an automatic restart (seconds)", Theme.Bold));
            flow.Controls.Add(delay);
            flow.Controls.Add(Spacer());


            var about = Theme.MakeLabel(
                "GIMX Cockpit runs gimx.exe in the background and shows all its messages in the log.\n" +
                "Profiles are normal GIMX configuration files and also work with the GIMX launcher.\n" +
                "Before each save, a backup (.bak) of the old file is made.\n\n" +
                "Note: the automatic steering range scaling and reconnecting the wheel\n" +
                "only work with the improved gimx.exe.", Theme.Small, Theme.Muted);
            flow.Controls.Add(about);

            exeBox.Text = app.GimxExe;
            dirBox.Text = app.ConfigDir;
            delay.Value = Math.Max(1, Math.Min(60, app.Settings.RestartDelaySeconds));
            exeBox.TextChanged += (s, e) => Apply();
            delay.ValueChanged += (s, e) => Apply();
            Validate_();
        }

        static Control Spacer() { return new Panel { Height = 14, Width = 10, BackColor = Color.Transparent }; }

        Control Row(TextBox box, string button, Action onClick)
        {
            var p = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Panel, WrapContents = false };
            var b = new FlatButton(button) { Width = 120, Height = 28, Margin = new Padding(8, 0, 0, 0) };
            b.Click += (s, e) => onClick();
            p.Controls.Add(box); p.Controls.Add(b);
            return p;
        }

        void Apply()
        {
            app.Settings.GimxExe = exeBox.Text.Trim();
            app.Settings.RestartDelaySeconds = (int)delay.Value;
            app.Runner.RestartDelaySeconds = (int)delay.Value;
            app.Settings.Save();
            Validate_();
            if (PathsChanged != null) PathsChanged();
        }

        void Validate_()
        {
            bool exeOk = File.Exists(exeBox.Text.Trim());
            bool bundled = exeOk && string.Equals(System.IO.Path.GetFullPath(exeBox.Text.Trim()), System.IO.Path.GetFullPath(GimxPaths.BundledExe()), StringComparison.OrdinalIgnoreCase);
            exeState.Text = !exeOk ? "✗ gimx.exe not found – please install GIMX or set the path"
                          : bundled ? "✓ improved gimx.exe included with GIMX Cockpit"
                          : "✓ found (original GIMX – steering range scaling and wheel reconnect are not available)";
            exeState.ForeColor = exeOk ? Theme.Ok : Theme.Error;
            bool dirOk = Directory.Exists(dirBox.Text.Trim());
            dirState.Text = dirOk ? "✓ " + GimxPaths.ListProfiles(dirBox.Text.Trim()).Length + " profiles" : "The folder does not exist yet – it is created when you first save";
            dirState.ForeColor = dirOk ? Theme.Ok : Theme.Warn;
        }
    }
}
