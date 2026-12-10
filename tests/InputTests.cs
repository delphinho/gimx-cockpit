using System;
using System.Linq;
using System.Runtime.InteropServices;
using GimxCockpit.Core;

static class InputTests
{
    [DllImport("SDL2")] static extern int SDL_JoystickAttachVirtual(int type, int naxes, int nbuttons, int nhats);
    [DllImport("SDL2")] static extern IntPtr SDL_JoystickOpen(int index);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualAxis(IntPtr j, int axis, short value);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualButton(IntPtr j, int button, byte value);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualHat(IntPtr j, int hat, byte value);
    [DllImport("SDL2")] static extern int SDL_JoystickDetachVirtual(int index);

    static int fails, passes;
    static void Check(bool ok, string what) { if (ok) { passes++; Console.WriteLine("ok: " + what); } else { fails++; Console.WriteLine("FAIL: " + what); } }

    static int Main()
    {
        Environment.SetEnvironmentVariable("SDL_JOYSTICK_HIDAPI", "0");
        var input = new InputManager();
        Check(input.Init(null), "SDL starts");
        // two identical wheels (same name) + nothing else
        int w1 = SDL_JoystickAttachVirtual(3 /*wheel*/, 3, 10, 1);
        int w2 = SDL_JoystickAttachVirtual(3, 3, 10, 1);
        input.Poll();   // detects the new devices and reopens
        Check(input.Devices.Count == 2, "finds 2 devices (" + input.Devices.Count + ")");
        Check(input.Devices[0].Name == input.Devices[1].Name && input.Devices[0].GimxId == 0 && input.Devices[1].GimxId == 1,
              "same name -> GIMX ids 0 and 1 like gimx");
        Check(input.Devices[0].Buttons.Length == 14, "hat adds 4 buttons after the 10 physical ones");

        var v1 = SDL_JoystickOpen(w1); var v2 = SDL_JoystickOpen(w2);

        // live values
        SDL_JoystickSetVirtualAxis(v1, 0, 12000); input.Poll();
        Check(input.AxisValue(input.Devices[0].Ref(0)) == 12000, "reads axis value");

        // capture a button on the second device
        var cap = new InputCapture(input, InputCapture.Kind.Button);
        input.Poll(); Check(cap.Check(input) == null, "nothing captured while idle");
        SDL_JoystickSetVirtualButton(v2, 7, 1); input.Poll();
        var got = cap.Check(input);
        Check(got != null && got.DeviceId == 1 && got.Index == 7, "captures button 7 of device 2");
        SDL_JoystickSetVirtualButton(v2, 7, 0);

        // hat -> button like gimx: base 10 + 4*0 + log2(right=2) = 11
        cap = new InputCapture(input, InputCapture.Kind.Button);
        SDL_JoystickSetVirtualHat(v1, 0, 2); input.Poll();
        got = cap.Check(input);
        Check(got != null && got.Index == 11, "hat right -> button 11 (got " + (got == null ? "null" : got.Index.ToString()) + ")");
        SDL_JoystickSetVirtualHat(v1, 0, 0);

        // capture an axis (pedal) and calibrate it
        input.Poll();
        cap = new InputCapture(input, InputCapture.Kind.Axis);
        SDL_JoystickSetVirtualAxis(v2, 2, 5000); input.Poll();
        Check(cap.Check(input) == null, "small axis noise is ignored");
        SDL_JoystickSetVirtualAxis(v2, 2, -32768); input.Poll();
        SDL_JoystickSetVirtualAxis(v2, 2, 30000); input.Poll();
        got = cap.Check(input);
        Check(got != null && got.DeviceId == 1 && got.Index == 2, "captures pedal axis 2 of device 2");

        SDL_JoystickSetVirtualAxis(v2, 2, -32768); input.Poll();
        var calib = new PedalCalibrator(got, input.AxisValue(got).Value);
        foreach (short v in new short[] { -20000, 0, 31000, 32767, 20000 }) { SDL_JoystickSetVirtualAxis(v2, 2, v); input.Poll(); calib.Update(input.AxisValue(got).Value); }
        var res = calib.Result();
        int lv, hv, lc, hc; res.ToCorrection(out lv, out hv, out lc, out hc);
        Check(calib.IsUsable && res.Rest == -32768, "calibration rest value");
        Check(PedalCalibration.Apply(32767, lv, hv, lc, hc) >= 32767, "fully pressed pedal reaches 100 %");
        Check(PedalCalibration.Apply(-32768, lv, hv, lc, hc) == 0, "released pedal is 0 %");

        // suspend / resume (while gimx runs)
        input.Suspend();
        Check(input.Devices.Count == 0, "suspend closes the devices");
        input.Resume();
        // (SDL deletes virtual devices when its joystick part is closed: plug them in again)
        SDL_JoystickAttachVirtual(3, 3, 10, 1); SDL_JoystickAttachVirtual(3, 3, 10, 1);
        input.Poll();
        Check(input.Devices.Count == 2, "resume reopens the devices");

        // unplug
        SDL_JoystickDetachVirtual(1); input.Poll();
        Check(input.Devices.Count == 1, "unplugged device disappears");

        Console.WriteLine(fails == 0 ? "ALL INPUT TESTS PASSED (" + passes + ")" : fails + " INPUT TESTS FAILED");
        return fails == 0 ? 0 : 1;
    }
}
