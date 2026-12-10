using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace GimxCockpit.Core
{
    public enum LineKind { Info, Warning, Error, ConnectionLost, Status, ForceFeedback, Range }

    /// <summary>One line of gimx output, classified.</summary>
    public sealed class GimxLine
    {
        public DateTime Time;
        public string Text;
        public LineKind Kind;

        // Status lines: emulated controller state
        public Dictionary<string, int> Axes;

        // Force feedback lines (--debug.haptic): constant force level -32768..32767
        public int? ConstantForce;

        // Range lines: degrees requested by the game
        public int? RequestedRange;
        // true when the improved gimx scales the steering to that range
        public bool RangeScaled;
    }

    /// <summary>Parses what gimx.exe prints (--status, --debug.haptic and normal messages).</summary>
    public static class GimxOutput
    {
        // "0 12.345678, wheel (-1234), gas (200)" or "0 12.345678" (all axes at 0)
        static readonly Regex StatusRe = new Regex(@"^\d+ \d+\.\d{6}(?:, .*)?$", RegexOptions.Compiled);
        static readonly Regex AxisRe = new Regex(@", ([^,()]+) \((-?\d+)\)", RegexOptions.Compiled);
        static readonly Regex ConstantRe = new Regex(@"^< CONSTANT, level: (-?\d+)", RegexOptions.Compiled);
        static readonly Regex AdjustRangeRe = new Regex(@"adjust your wheel range to (\d+) degrees", RegexOptions.Compiled);
        static readonly Regex ScaledRangeRe = new Regex(@"steering scaled for a (\d+) degrees range", RegexOptions.Compiled);

        public static GimxLine Parse(string text, DateTime time)
        {
            var line = new GimxLine { Time = time, Text = text ?? "", Kind = LineKind.Info };
            string t = line.Text.Trim();

            if (StatusRe.IsMatch(t))
            {
                line.Kind = LineKind.Status;
                line.Axes = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (Match m in AxisRe.Matches(t))
                    line.Axes[m.Groups[1].Value] = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                return line;
            }

            var c = ConstantRe.Match(t);
            if (c.Success)
            {
                line.Kind = LineKind.ForceFeedback;
                line.ConstantForce = int.Parse(c.Groups[1].Value, CultureInfo.InvariantCulture);
                return line;
            }
            if (t.StartsWith("< ", StringComparison.Ordinal))
            {
                line.Kind = LineKind.ForceFeedback; // other effects (spring, damper...)
                return line;
            }

            var r = AdjustRangeRe.Match(t);
            bool scaled = false;
            if (!r.Success) { r = ScaledRangeRe.Match(t); scaled = r.Success; }
            if (r.Success)
            {
                line.Kind = LineKind.Range;
                line.RequestedRange = int.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture);
                line.RangeScaled = scaled;
                return line;
            }

            string lower = t.ToLowerInvariant();
            if (lower.Contains("connection lost") || lower.Contains("disconnected"))
                line.Kind = LineKind.ConnectionLost;
            else if (lower.Contains("error") || lower.Contains("failed") || lower.Contains("can't") || lower.Contains("cannot")
                     || lower.Contains("not detected") || lower.Contains("could not"))
                line.Kind = LineKind.Error;
            else if (lower.Contains("warning") || lower.Contains("skipping") || lower.Contains("ignoring")
                     || lower.Contains("full lock can't"))
                line.Kind = LineKind.Warning;
            return line;
        }

        /// <summary>German explanation for gimx exit codes (see e_gimx_status).</summary>
        public static string DescribeExitCode(int code)
        {
            switch (code)
            {
                case 0: return "GIMX exited normally";
                case -1: return "GIMX exited because of an error (e.g. connection to the adapter lost)";
                case -2: return "GIMX adapter not found (check cable, COM port and firmware)";
                case -3: return "The controller was not activated";
                case -4: return "Stopped because of inactivity";
                case -5: return "Connection problem with the authentication controller";
                case 1: case 2: case 3: return "Authentication controller missing";
                default: return "GIMX exited (code " + code + ")";
            }
        }
    }
}
