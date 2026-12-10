using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using GimxCockpit.Core;

static class RunnerTests
{
    static int fails, passes;
    static void Check(bool ok, string what) { if (ok) { passes++; Console.WriteLine("ok: " + what); } else { fails++; Console.WriteLine("FAIL: " + what); } }

    static bool WaitFor(Func<bool> cond, int ms)
    {
        var end = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < end) { if (cond()) return true; Thread.Sleep(20); }
        return cond();
    }

    static int Main()
    {
        string fake = Path.GetFullPath("tests/fake/fake-gimx.sh");

        // ---- scenario 1: crash once, automatic restart, then user stop ----
        File.Delete("/tmp/fake_gimx_runs");
        Environment.SetEnvironmentVariable("FAKE_MODE", "crash-once");
        var lines = new List<GimxLine>(); var notices = new List<string>(); var exits = new List<Tuple<int, bool>>();
        var states = new List<RunnerState>();
        var r = new GimxRunner { RestartDelaySeconds = 1 };
        r.LineReceived += l => { lock (lines) lines.Add(l); };
        r.Notice += (t, k) => { lock (notices) notices.Add(t); };
        r.Exited += (c, u) => { lock (exits) exits.Add(Tuple.Create(c, u)); };
        r.StateChanged += s => { lock (states) states.Add(s); };

        r.Start(fake, "--status --port COM3");
        Check(WaitFor(() => { lock (exits) return exits.Count == 1; }, 3000), "detects the crash");
        lock (exits) Check(exits[0].Item2 && exits[0].Item1 != 0, "crash is reported as unexpected with error code");
        Check(WaitFor(() => r.State == RunnerState.Running && r.RestartCount == 1, 4000), "restarts automatically after the delay");
        lock (lines)
        {
            Check(lines.Any(l => l.Kind == LineKind.Status && l.Axes.ContainsKey("wheel") && l.Axes["wheel"] == -1234), "status lines parsed (wheel)");
            Check(lines.Any(l => l.Kind == LineKind.ForceFeedback && l.ConstantForce == -5000), "force feedback lines parsed");
            Check(lines.Any(l => l.Kind == LineKind.Range && l.RequestedRange == 599), "range lines parsed");
            Check(lines.Any(l => l.Kind == LineKind.ConnectionLost), "stderr connection-lost line captured");
        }
        Thread.Sleep(300);
        r.Stop();
        Check(WaitFor(() => r.State == RunnerState.Stopped, 6000), "user stop ends in Stopped");
        lock (exits) Check(exits.Count == 2 && !exits[1].Item2 && exits[1].Item1 == 0, "graceful stop (SIGINT -> exit 0), not unexpected");
        lock (lines) Check(lines.Any(l => l.Text == "Exiting"), "gimx got the stop signal (printed Exiting)");
        Thread.Sleep(1500);
        Check(r.State == RunnerState.Stopped && File.ReadAllText("/tmp/fake_gimx_runs").Trim() == "2", "no restart after a user stop");

        // ---- scenario 2: always crashing -> backoff ----
        File.Delete("/tmp/fake_gimx_runs");
        Environment.SetEnvironmentVariable("FAKE_MODE", "always-crash");
        var notices2 = new List<string>();
        var r2 = new GimxRunner { RestartDelaySeconds = 1, MaxRestartsPerMinute = 2, BackoffDelaySeconds = 30 };
        r2.Notice += (t, k) => { lock (notices2) notices2.Add(t); };
        r2.Start(fake, "");
        Check(WaitFor(() => { lock (notices2) return notices2.Any(n => n.Contains("Many restarts")); }, 8000), "backs off after repeated crashes");
        int runs = int.Parse(File.ReadAllText("/tmp/fake_gimx_runs").Trim());
        Check(runs == 3, "exactly 3 runs before the backoff (got " + runs + ")");
        r2.Stop();
        Check(WaitFor(() => r2.State == RunnerState.Stopped, 2000), "stop during backoff cancels the restart");

        // ---- scenario 3: auto restart disabled ----
        File.Delete("/tmp/fake_gimx_runs");
        var r3 = new GimxRunner { RestartDelaySeconds = 1, AutoRestart = false };
        r3.Start(fake, "");
        Check(WaitFor(() => r3.State == RunnerState.Stopped, 3000), "without auto restart it stays stopped");

        // ---- scenario 4: gimx.exe missing ----
        var r4 = new GimxRunner(); var n4 = new List<string>();
        r4.Notice += (t, k) => { lock (n4) n4.Add(t); };
        r4.Start("/nonexistent/gimx.exe", "");
        Check(r4.State == RunnerState.Stopped && n4.Any(n => n.Contains("could not be started")), "missing gimx.exe reported");

        // ---- scenario 5: stop while gimx streams lots of live data ----
        var r5 = new GimxRunner(); int n5 = 0;
        r5.LineReceived += l => Interlocked.Increment(ref n5);
        r5.Start(Path.GetFullPath("tests/fake/demo-gimx.sh"), "");
        Thread.Sleep(1500);
        var t0 = DateTime.Now;
        r5.Stop();
        Check(WaitFor(() => r5.State == RunnerState.Stopped, 6000), "stops quickly while streaming (" + (int)(DateTime.Now - t0).TotalMilliseconds + " ms, " + n5 + " lines)");

        // ---- scenario 6: reconnect (button on the wheel) ----
        File.Delete("/tmp/fake_gimx_runs");
        Environment.SetEnvironmentVariable("FAKE_MODE", "run");
        var r6 = new GimxRunner { RestartDelaySeconds = 1 }; var st6 = new List<RunnerState>(); var ex6 = new List<bool>();
        r6.StateChanged += s6 => { lock (st6) st6.Add(s6); };
        r6.Exited += (c, u) => { lock (ex6) ex6.Add(u); };
        r6.Start(fake, "");
        Check(WaitFor(() => r6.State == RunnerState.Running, 3000), "reconnect: running");
        Thread.Sleep(300);
        lock (st6) st6.Clear();
        r6.Reconnect();
        Check(WaitFor(() => File.ReadAllText("/tmp/fake_gimx_runs").Trim() == "2" && r6.State == RunnerState.Running, 6000), "reconnect: gimx stopped and started again right away");
        lock (st6) Check(!st6.Contains(RunnerState.Stopped) && !st6.Contains(RunnerState.WaitingForRestart), "reconnect: never shows Stopped or waits for the restart delay");
        lock (ex6) Check(ex6.Count == 1 && !ex6[0], "reconnect: old gimx exited gracefully");
        Thread.Sleep(1500);
        Check(File.ReadAllText("/tmp/fake_gimx_runs").Trim() == "2", "reconnect: no extra automatic restart");
        r6.Reconnect(); Thread.Sleep(50); r6.Stop();
        Check(WaitFor(() => r6.State == RunnerState.Stopped, 6000), "reconnect: Stop during a reconnect wins");
        string runsAtStop = File.ReadAllText("/tmp/fake_gimx_runs").Trim();
        Thread.Sleep(2000);
        Check(r6.State == RunnerState.Stopped && File.ReadAllText("/tmp/fake_gimx_runs").Trim() == runsAtStop, "reconnect: nothing started after that Stop (runs " + runsAtStop + ")");
        var r7 = new GimxRunner(); r7.Reconnect();
        Check(r7.State == RunnerState.Stopped, "reconnect: does nothing when GIMX is not running");

        Console.WriteLine(fails == 0 ? "ALL RUNNER TESTS PASSED (" + passes + ")" : fails + " RUNNER TESTS FAILED");
        return fails == 0 ? 0 : 1;
    }
}
