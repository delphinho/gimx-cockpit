using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>"Log" page: every gimx message with a timestamp.</summary>
    sealed class LogPage : UserControl
    {
        readonly AppState app;
        readonly RichTextBox box = new RichTextBox { ReadOnly = true, BorderStyle = BorderStyle.None, WordWrap = false, DetectUrls = false };
        readonly CheckBox onlyImportant = new ToggleSwitch { Text = "Important only", AutoSize = true, Checked = false };
        readonly System.Collections.Generic.List<GimxLine> queue = new System.Collections.Generic.List<GimxLine>();

        public LogPage(AppState state)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var card = new Card { Dock = DockStyle.Fill };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.Panel };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            var copy = new FlatButton("Copy") { Width = 96 };
            var save = new FlatButton("Save …") { Width = 110 };
            var clear = new FlatButton("Clear") { Width = 86 };
            Theme.Style(onlyImportant);
            onlyImportant.Margin = new Padding(14, 8, 0, 0);
            bar.Controls.AddRange(new Control[] { copy, save, clear, onlyImportant });
            layout.Controls.Add(bar, 0, 0);
            box.Dock = DockStyle.Fill; box.BackColor = Theme.Panel; box.ForeColor = Theme.Text; box.Font = Theme.Mono;
            layout.Controls.Add(box, 0, 1);
            card.Controls.Add(layout);
            Controls.Add(card);

            copy.Click += (s, e) => { if (box.TextLength > 0) Clipboard.SetText(box.Text); };
            save.Click += (s, e) => SaveLog();
            clear.Click += (s, e) => { app.Log.Clear(); box.Clear(); };
            onlyImportant.CheckedChanged += (s, e) => Rebuild();
            app.LogAdded += l => { lock (queue) queue.Add(l); };
        }

        bool IsShown(GimxLine l)
        {
            // live data (status, force feedback) is only shown on the Drive page, never kept in the log
            if (l.Kind == LineKind.Status || l.Kind == LineKind.ForceFeedback) return false;
            if (onlyImportant.Checked && (l.Kind == LineKind.Info || l.Kind == LineKind.Status || l.Kind == LineKind.ForceFeedback)) return false;
            return true;
        }

        static Color ColorOf(GimxLine l)
        {
            switch (l.Kind)
            {
                case LineKind.Error: case LineKind.ConnectionLost: return Theme.Error;
                case LineKind.Warning: return Theme.Warn;
                case LineKind.Range: return Theme.Accent;
                case LineKind.Status: case LineKind.ForceFeedback: return Theme.Muted;
                default: return Theme.Text;
            }
        }

        void Append(GimxLine l)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionColor = Theme.Muted;
            box.AppendText(l.Time.ToString("HH:mm:ss.fff") + "  ");
            box.SelectionColor = ColorOf(l);
            box.AppendText(l.Text + "\n");
        }

        void Rebuild()
        {
            box.SuspendLayout();
            box.Clear();
            foreach (var l in app.Log.Where(IsShown).Skip(Math.Max(0, app.Log.Count(IsShown) - 3000))) Append(l);
            box.ResumeLayout();
            box.SelectionStart = box.TextLength; box.ScrollToCaret();
        }

        /// <summary>Called by the UI timer: appends queued lines in one go.</summary>
        public void Tick()
        {
            GimxLine[] lines;
            lock (queue) { if (queue.Count == 0) return; lines = queue.ToArray(); queue.Clear(); }
            var vis = lines.Where(IsShown).ToList();
            if (vis.Count == 0) return;
            if (box.TextLength > 2000000) { Rebuild(); return; }
            foreach (var l in vis) Append(l);
            box.SelectionStart = box.TextLength; box.ScrollToCaret();
        }

        void SaveLog()
        {
            using (var d = new SaveFileDialog { Filter = "Text file|*.txt", FileName = "gimx-log-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm") + ".txt" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllLines(d.FileName, app.Log.Select(l => l.Time.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + l.Text));
            }
        }
    }
}
