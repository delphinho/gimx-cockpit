// Test harness: runs the real UI with virtual SDL devices and a fake gimx, takes screenshots.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GimxCockpit.Core;
using GimxCockpit.UI;

static class UiDemo
{
    [StructLayout(LayoutKind.Sequential)]
    struct VirtualDesc
    {
        public ushort version, type, naxes, nbuttons, nhats, vendor_id, product_id, padding;
        public uint button_mask, axis_mask;
        public IntPtr name, userdata, Update, SetPlayerIndex, Rumble, RumbleTriggers, SetLED, SendEffect;
    }
    [DllImport("SDL2")] static extern int SDL_JoystickAttachVirtualEx(ref VirtualDesc d);
    [DllImport("SDL2")] static extern int SDL_NumJoysticks();
    [DllImport("SDL2")] static extern int SDL_JoystickGetDeviceInstanceID(int i);
    [DllImport("SDL2")] static extern IntPtr SDL_JoystickOpen(int index);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualAxis(IntPtr j, int axis, short value);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualButton(IntPtr j, int button, byte value);

    static IntPtr Attach(string name, int axes, int buttons, int hats)
    {
        var d = new VirtualDesc { version = 1, type = 3, naxes = (ushort)axes, nbuttons = (ushort)buttons, nhats = (ushort)hats, vendor_id = 0x16d0, product_id = 0x0d5a, name = Marshal.StringToHGlobalAnsi(name) };
        int idx = SDL_JoystickAttachVirtualEx(ref d);
        return SDL_JoystickOpen(idx);
    }

    static void Shot(string name)
    {
        Application.DoEvents();
        using (var p = Process.Start(new ProcessStartInfo("import", "-window root " + name) { UseShellExecute = false })) p.WaitForExit();
        Console.WriteLine("screenshot " + name);
    }

    static void Wait(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }

    static T Find<T>(Control root) where T : Control
    {
        if (root is T) return (T)root;
        foreach (Control c in root.Controls) { var r = Find<T>(c); if (r != null) return r; }
        return null;
    }

    [STAThread]
    static void Main()
    {
        string cfgDir = "/tmp/cockpit_demo/config";
        Directory.CreateDirectory(cfgDir);
        File.Copy("/tmp/cockpit_out.xml", Path.Combine(cfgDir, "Simucube PS5.xml"), true);
        File.Copy("/tmp/cockpit_out.xml", Path.Combine(cfgDir, "Simucube PC-Test.xml"), true);
        var settings = AppSettings.Load("/tmp/cockpit_demo/settings.txt");
        settings.GimxExe = Path.GetFullPath("tests/fake/demo-gimx.sh");
        settings.ConfigDir = cfgDir; settings.Port = "COM3"; settings.Profile = "Simucube PS5.xml";
        settings.Save();

        Application.EnableVisualStyles();
        var app = new AppState { Settings = settings };
        Environment.SetEnvironmentVariable("SDL_JOYSTICK_HIDAPI", "0");
        app.Input.Init(null);
        var wheel = Attach("Simucube 3 Pro", 1, 32, 1);
        var pedals = Attach("SC-Link Hub", 3, 0, 0);
        app.Input.Poll();
        SDL_JoystickSetVirtualAxis(wheel, 0, 6500);
        SDL_JoystickSetVirtualAxis(pedals, 0, -32768);
        SDL_JoystickSetVirtualAxis(pedals, 1, 9000);   // gas ~60 %
        SDL_JoystickSetVirtualAxis(pedals, 2, -20000); // brake
        app.LoadProfile("Simucube PS5.xml");
        // the sample profile maps pedals of "SC-Link Hub": axis 1 gas, axis 2 brake
        app.AddLog("[2026-12-10 17:13:15] gimx: connection lost: read error on the adapter serial port (USB cable, USB power saving or adapter reset?)", LineKind.ConnectionLost);
        app.AddLog("Automatic restart in 3 seconds …", LineKind.Warning);

        var form = new MainForm(app, null);
        form.Show();
        Wait(800);
        Shot("/tmp/shot_1_fahren_gestoppt.png");

        // profile page, press a physical button -> waiting for a click
        var tabs = new System.Collections.Generic.List<Control>();
        Action<Control> collect = null;
        collect = c => { if (c.GetType().Name == "NavTab") tabs.Add(c); foreach (Control k in c.Controls) collect(k); };
        collect(form);
        var click = typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        click.Invoke(tabs[1], new object[] { EventArgs.Empty });
        Wait(400);
        SDL_JoystickSetVirtualButton(wheel, 5, 1);
        Wait(300);
        Shot("/tmp/shot_2_profil_taste_erkannt.png");
        SDL_JoystickSetVirtualButton(wheel, 5, 0);
        // click on "Kreis" via the control's event
        var map = Find<WheelMapControl>(form);
        var ev = typeof(WheelMapControl).GetField("TargetClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var del = (Action<string>)ev.GetValue(map);
        del("abs_axis_8");
        Wait(300);
        // live highlight: press the mapped cross button (button 4)
        SDL_JoystickSetVirtualButton(wheel, 4, 1);
        Wait(300);
        Shot("/tmp/shot_3_profil_zugeordnet.png");
        SDL_JoystickSetVirtualButton(wheel, 4, 0);
        Wait(200);
        Console.WriteLine("mapped circle: " + (app.Profile.Buttons.ContainsKey("abs_axis_8") ? AppState.Describe(app.Profile.Buttons["abs_axis_8"], false) : "NO"));
        Console.WriteLine("dirty: " + app.ProfileDirty);

        // drive page while running
        app.ProfileDirty = false;
        click.Invoke(tabs[0], new object[] { EventArgs.Empty });
        var start = form.GetType().GetMethod("StartGimx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        start.Invoke(form, null);
        Wait(2500);
        Shot("/tmp/shot_4_fahren_laeuft.png");
        Console.WriteLine("state: " + app.Runner.State + ", requested range: " + app.RequestedRange + ", wheel: " + (app.EmulatedAxes.ContainsKey("wheel") ? app.EmulatedAxes["wheel"].ToString() : "-"));

        click.Invoke(tabs[2], new object[] { EventArgs.Empty });
        Wait(600);
        Shot("/tmp/shot_5_protokoll.png");

        click.Invoke(tabs[3], new object[] { EventArgs.Empty });
        Wait(300);
        Shot("/tmp/shot_6_einstellungen.png");

        app.Runner.Stop();
        Wait(1500);
        Console.WriteLine("after stop: " + app.Runner.State + ", devices: " + app.Input.Devices.Count);
        form.Close();
    }
}
