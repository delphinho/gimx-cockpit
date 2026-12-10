using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace GimxCockpit.Core
{
    public enum RunnerState { Stopped, Starting, Running, WaitingForRestart, Stopping }

    /// <summary>
    /// Runs gimx.exe in the background, reads its output and restarts it when it exits unexpectedly.
    /// Events are raised on worker threads: the UI has to marshal them.
    /// </summary>
    public sealed class GimxRunner : IDisposable
    {
        public event Action<GimxLine> LineReceived;
        public event Action<RunnerState> StateChanged;
        /// <summary>exit code, true if the exit was not requested by the user</summary>
        public event Action<int, bool> Exited;
        /// <summary>A message from the runner itself (restart, backoff...).</summary>
        public event Action<string, LineKind> Notice;

        public bool AutoRestart = true;
        public int RestartDelaySeconds = 3;
        public int BackoffDelaySeconds = 30;
        public int MaxRestartsPerMinute = 5;

        public RunnerState State { get; private set; }
        public int RestartCount { get; private set; }
        public DateTime? RunningSince { get; private set; }

        readonly object sync = new object();
        Process process;
        string exe, args, workDir;
        bool userStop;
        bool reconnecting;      // Reconnect() in progress: the exit is not a stop
        object restartToken;    // the pending restart, null if none
        readonly List<DateTime> restarts = new List<DateTime>();

        void SetState(RunnerState s)
        {
            State = s;
            var h = StateChanged; if (h != null) h(s);
        }

        void Say(string text, LineKind kind = LineKind.Info)
        {
            var h = Notice; if (h != null) h(text, kind);
        }

        public void Start(string exePath, string arguments, string workingDir = null)
        {
            lock (sync)
            {
                if (process != null) return;
                exe = exePath; args = arguments;
                workDir = workingDir ?? Path.GetDirectoryName(exePath);
                userStop = false;
                restarts.Clear();
                RestartCount = 0;
                Launch();
            }
        }

        void Launch()
        {
            SetState(RunnerState.Starting);
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,          // hidden console: output is shown in the app
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = workDir,
            };
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => { if (e.Data != null) Emit(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) Emit(e.Data); };
            p.Exited += OnExited;
            try
            {
                p.Start();
            }
            catch (Exception ex)
            {
                Say("GIMX could not be started: " + ex.Message, LineKind.Error);
                process = null;
                if (RestartCount > 0 && AutoRestart && !userStop) ScheduleRestart();
                else SetState(RunnerState.Stopped);
                return;
            }
            process = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            RunningSince = DateTime.Now;
            Say("GIMX started: " + Path.GetFileName(exe) + " " + args);
            SetState(RunnerState.Running);
        }

        void Emit(string text)
        {
            var h = LineReceived;
            if (h != null) h(GimxOutput.Parse(text, DateTime.Now));
        }

        void OnExited(object sender, EventArgs e)
        {
            var p = (Process)sender;
            lock (sync)
            {
                if (process != p) return;   // already handled
            }
            try { p.WaitForExit(); } catch (Exception) { } // flush the remaining output
            int code;
            try { code = p.ExitCode; } catch (Exception) { code = int.MinValue; }
            bool unexpected;
            lock (sync)
            {
                if (process != p) return;
                process = null;
                RunningSince = null;
                unexpected = !userStop;
            }

            Say(GimxOutput.DescribeExitCode(code) + (unexpected ? "." : " (stopped)."),
                unexpected ? (code == 0 ? LineKind.Warning : LineKind.Error) : LineKind.Info);
            var h = Exited; if (h != null) h(code, unexpected);

            lock (sync)
            {
                if (reconnecting) return;   // Reconnect() starts gimx again
                if (!unexpected || !AutoRestart || userStop)
                {
                    SetState(RunnerState.Stopped);
                    return;
                }
                ScheduleRestart();
            }
        }

        // must be called with sync held
        void ScheduleRestart()
        {
            var now = DateTime.Now;
            restarts.Add(now);
            restarts.RemoveAll(t => (now - t).TotalSeconds > 60);
            int delay = RestartDelaySeconds;
            if (restarts.Count > MaxRestartsPerMinute)
            {
                delay = BackoffDelaySeconds;
                Say("Many restarts in a short time – waiting " + delay + " seconds. Check the adapter, cable and COM port.", LineKind.Warning);
            }
            else
            {
                Say("Automatic restart in " + delay + " seconds …", LineKind.Warning);
            }
            SetState(RunnerState.WaitingForRestart);
            var token = new object();
            restartToken = token;
            var waiter = new Thread(() =>
            {
                Thread.Sleep(delay * 1000);
                lock (sync)
                {
                    if (userStop || process != null || restartToken != token) return;
                    restartToken = null;
                    RestartCount++;
                    Launch();
                }
            }) { IsBackground = true, Name = "gimx-restart" };
            waiter.Start();
        }

        /// <summary>
        /// Restart gimx right away (graceful stop, then start with the restart arguments), e.g. when the console
        /// lost the adapter. Does nothing when gimx is not running or about to restart.
        /// </summary>
        public void Reconnect()
        {
            Process p;
            lock (sync)
            {
                if (exe == null || (process == null && State != RunnerState.WaitingForRestart)) return;
                if (State == RunnerState.Stopping || State == RunnerState.Starting) return;
                userStop = true;          // the exit below is ours, no automatic restart
                reconnecting = true;
                restartToken = null;
                p = process;
                SetState(RunnerState.Stopping);
            }
            Say("Reconnect: restarting GIMX …", LineKind.Warning);
            var t = new Thread(() =>
            {
                if (p != null)
                {
                    bool graceful = SendCtrlC(p);
                    if (!graceful || !SafeWait(p, 4000))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
                        SafeWait(p, 2000);
                    }
                }
                lock (sync)
                {
                    if (process == p) { process = null; RunningSince = null; }
                    if (!reconnecting)    // Stop() was pressed meanwhile
                    {
                        if (process == null) SetState(RunnerState.Stopped);
                        return;
                    }
                    reconnecting = false;
                    if (process != null) return;
                    userStop = false;
                    RestartCount++;
                    Launch();
                }
            }) { IsBackground = true, Name = "gimx-reconnect" };
            t.Start();
        }

        /// <summary>Stop gimx (graceful first, so that it resets the adapter), and cancel any pending restart.</summary>
        public void Stop()
        {
            Process p;
            lock (sync)
            {
                userStop = true;
                reconnecting = false;
                restartToken = null;
                p = process;
                if (p == null) { SetState(RunnerState.Stopped); return; }
                SetState(RunnerState.Stopping);
            }
            Say("Stopping GIMX …");
            // own thread: the thread pool can be busy with the output readers
            var t = new Thread(() =>
            {
                bool graceful = SendCtrlC(p);
                if (!graceful || !SafeWait(p, 4000))
                {
                    try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
                }
            }) { IsBackground = true, Name = "gimx-stop" };
            t.Start();
        }

        static bool SafeWait(Process p, int ms)
        {
            try { return p.WaitForExit(ms); } catch (Exception) { return true; }
        }

        // ---------- graceful stop: Ctrl+C to the hidden console of gimx ----------

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool FreeConsole();
        [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
        [DllImport("kernel32.dll")] static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint groupId);

        static readonly object consoleLock = new object();

        static bool SendCtrlC(Process p)
        {
            try
            {
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    lock (consoleLock)
                    {
                        if (!AttachConsole((uint)p.Id)) return false;
                        SetConsoleCtrlHandler(IntPtr.Zero, true);   // don't stop ourselves
                        bool ok = GenerateConsoleCtrlEvent(0, 0);  // CTRL_C_EVENT
                        Thread.Sleep(100);
                        FreeConsole();
                        Thread.Sleep(100);
                        SetConsoleCtrlHandler(IntPtr.Zero, false);
                        return ok;
                    }
                }
                // Linux/macOS (tests): SIGINT
                using (var kill = Process.Start(new ProcessStartInfo("kill", "-INT " + p.Id) { UseShellExecute = false }))
                {
                    kill.WaitForExit();
                    return kill.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
