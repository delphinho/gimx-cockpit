using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace GimxCockpit.Core
{
    /// <summary>A physical input: a joystick axis or button on a device as GIMX/SDL names it.</summary>
    public sealed class InputRef
    {
        public string DeviceName = "";
        public int DeviceId;      // index among devices with the same name
        public int Index;         // SDL axis or button index

        public InputRef Clone() { return (InputRef)MemberwiseClone(); }
        public override string ToString() { return DeviceName + " #" + DeviceId + " / " + Index; }
    }

    /// <summary>Pedal calibration: raw SDL values at rest and fully pressed.</summary>
    public sealed class PedalCalibration
    {
        public int Rest;
        public int Full;

        public PedalCalibration(int rest, int full) { Rest = rest; Full = full; }

        /// <summary>
        /// GIMX joystick correction coefficients so that Rest -> 0 and Full -> 32767.
        /// GIMX applies: v > low_value ? (v &lt; high_value ? 0 : high_coef*(v-high_value)>>14) : low_coef*(v-low_value)>>14
        /// </summary>
        public void ToCorrection(out int lowValue, out int highValue, out int lowCoef, out int highCoef)
        {
            int span = Full - Rest;
            if (span == 0) throw new InvalidOperationException("Pedal calibration: rest and full values are the same.");
            int coef = (int)Math.Round(32767.0 * 16384.0 / span);
            if (span < 0)
            {
                // pressing decreases the value: low branch, everything above Rest is 0
                lowValue = Rest; lowCoef = coef;
                highValue = 32767; highCoef = 0;
            }
            else
            {
                // pressing increases the value: everything up to Rest is 0, high branch above
                lowValue = Rest; lowCoef = 0;
                highValue = Rest; highCoef = coef;
            }
        }

        /// <summary>Same formula as GIMX, to show the corrected value (0..32767).</summary>
        public static int Apply(int v, int lowValue, int highValue, int lowCoef, int highCoef)
        {
            long r = v > lowValue ? (v < highValue ? 0 : ((long)highCoef * (v - highValue)) >> 14)
                                  : ((long)lowCoef * (v - lowValue)) >> 14;
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, r));
        }

        public static PedalCalibration FromCorrection(int lowValue, int highValue, int lowCoef, int highCoef)
        {
            if (lowCoef != 0 && highCoef == 0)
                return new PedalCalibration(lowValue, lowValue + (int)Math.Round(32767.0 * 16384.0 / lowCoef));
            if (highCoef != 0 && lowCoef == 0)
                return new PedalCalibration(highValue, highValue + (int)Math.Round(32767.0 * 16384.0 / highCoef));
            return null; // not a shape we created
        }
    }

    public sealed class AxisMapping
    {
        public string Target;            // e.g. "rel_axis_0" (wheel) or "abs_axis_17" (gas)
        public InputRef Input;           // null = not mapped
        public PedalCalibration Calibration; // pedals only
        public bool Invert;              // wheel only

        // as loaded from the file: kept unchanged on save if the mapping was not changed
        internal InputRef LoadedInput;
        internal bool LoadedInvert;
        internal XmlElement LoadedEvent;
        internal PedalCalibration LoadedCalibration;
        internal XmlElement LoadedCorrection;

        internal bool InputUnchanged
        {
            get
            {
                return Input != null && LoadedInput != null && Input.DeviceName == LoadedInput.DeviceName
                    && Input.DeviceId == LoadedInput.DeviceId && Input.Index == LoadedInput.Index;
            }
        }
    }

    public sealed class ForceFeedbackSettings
    {
        public InputRef Device;          // Index unused
        public bool Invert;
        public int Rumble = 100, Constant = 100, Spring = 100, Damper = 100;
        public int WheelRange;           // 0 = not set
    }

    /// <summary>Description of an emulated wheel: names and GIMX ids of its controls.</summary>
    public sealed class EmulatedWheel
    {
        public string Type;              // GIMX type name in the config, e.g. "G27 PS3"
        public string Label;
        public int WheelMax;             // max signed value of the wheel axis
        public int PedalMaxUnsigned;     // 255 or 65535
        public List<KeyValuePair<string, string>> Buttons; // (gimx id, label)

        public static readonly string WheelId = "rel_axis_0", GasId = "abs_axis_17", BrakeId = "abs_axis_18", ClutchId = "abs_axis_19";
        public const string SelectId = "abs_axis_0", StartId = "abs_axis_1", PsId = "abs_axis_2";

        /// <summary>
        /// Wheels without a PS button (G27): the Brook adapter logs in with Select+Start pressed together.
        /// </summary>
        public bool NeedsPsCombo { get { return !Buttons.Any(b => b.Key == PsId); } }

        static List<KeyValuePair<string, string>> B(params string[] pairs)
        {
            var l = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < pairs.Length; i += 2) l.Add(new KeyValuePair<string, string>(pairs[i], pairs[i + 1]));
            return l;
        }

        static readonly List<KeyValuePair<string, string>> Common = B(
            "abs_axis_9", "Cross", "abs_axis_8", "Circle", "abs_axis_10", "Square", "abs_axis_7", "Triangle",
            "abs_axis_3", "D-pad up", "abs_axis_5", "D-pad down", "abs_axis_6", "D-pad left", "abs_axis_4", "D-pad right",
            "abs_axis_11", "L1", "abs_axis_12", "R1", "abs_axis_13", "L2", "abs_axis_14", "R2", "abs_axis_15", "L3", "abs_axis_16", "R3",
            "abs_axis_20", "Gear 1", "abs_axis_21", "Gear 2", "abs_axis_22", "Gear 3", "abs_axis_23", "Gear 4", "abs_axis_24", "Gear 5", "abs_axis_25", "Gear 6", "abs_axis_26", "Reverse");

        public static readonly EmulatedWheel[] All =
        {
            new EmulatedWheel { Type = "G27 PS3", Label = "Logitech G27 (for Brook adapter)", WheelMax = 8192, PedalMaxUnsigned = 255,
                Buttons = B("abs_axis_1", "Start", "abs_axis_0", "Share").Concat(Common)
                          .Concat(B("abs_axis_27", "L4", "abs_axis_28", "R4", "abs_axis_29", "L5", "abs_axis_30", "R5")).ToList() },
            new EmulatedWheel { Type = "G29 PS4", Label = "Logitech G29 (PS4)", WheelMax = 32768, PedalMaxUnsigned = 65535,
                Buttons = B("abs_axis_2", "PS", "abs_axis_1", "Options", "abs_axis_0", "Share").Concat(Common)
                          .Concat(B("abs_axis_27", "Plus", "abs_axis_28", "Minus", "abs_axis_29", "Dial up", "abs_axis_30", "Dial down", "abs_axis_31", "Enter")).ToList() },
            new EmulatedWheel { Type = "T300RS PS4", Label = "Thrustmaster T300RS (PS4)", WheelMax = 32768, PedalMaxUnsigned = 65535,
                Buttons = B("abs_axis_2", "PS", "abs_axis_1", "Options", "abs_axis_0", "Share").Concat(Common.Where(p => !p.Value.StartsWith("Gear") && p.Value != "Reverse")).ToList() },
        };

        public static EmulatedWheel Find(string type)
        {
            return All.FirstOrDefault(w => string.Equals(w.Type, type, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>GIMX multiplier so that a full SDL axis (32767) reaches the full emulated axis.</summary>
        public double WheelMultiplier()
        {
            double scale = (WheelMax * 2 - 1) / 255.0;    // controller_get_axis_scale
            return WheelMax / (scale * 32767.0);
        }

        public double PedalMultiplier()
        {
            double scale = PedalMaxUnsigned / 255.0;
            return PedalMaxUnsigned / (scale * 32767.0);  // corrected pedal value 0..32767 -> 0..max
        }
    }

    /// <summary>
    /// A GIMX configuration file, edited in place: only the parts this app manages are changed,
    /// everything else (mouse settings, macros, other profiles, keyboard mappings...) is kept.
    /// The app manages controller 1, profile (configuration) 1.
    /// </summary>
    public sealed class GimxProfile
    {
        public string FilePath { get; private set; }
        public XmlDocument Doc { get; private set; }

        public string ControllerType = "G27 PS3";
        public AxisMapping Wheel = new AxisMapping { Target = EmulatedWheel.WheelId };
        public AxisMapping Gas = new AxisMapping { Target = EmulatedWheel.GasId };
        public AxisMapping Brake = new AxisMapping { Target = EmulatedWheel.BrakeId };
        public AxisMapping Clutch = new AxisMapping { Target = EmulatedWheel.ClutchId };
        public Dictionary<string, InputRef> Buttons = new Dictionary<string, InputRef>(); // gimx id -> joystick button
        /// <summary>One wheel button that presses Select and Start together ("PS" for the Brook adapter, G27 only).</summary>
        public InputRef PsCombo;
        public ForceFeedbackSettings ForceFeedback = new ForceFeedbackSettings();

        // axis inputs found when loading: their corrections are rewritten (or removed) on save
        readonly List<InputRef> loadedAxisInputs = new List<InputRef>();

        public IEnumerable<AxisMapping> Axes { get { yield return Wheel; yield return Gas; yield return Brake; yield return Clutch; } }

        public static string Template =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            "<root>\n" +
            "  <controller id=\"1\" dpi=\"0\" type=\"G27 PS3\">\n" +
            "    <configuration id=\"1\">\n" +
            "      <trigger type=\"\" id=\"\" name=\"\" button_id=\"\" switch_back=\"no\" delay=\"0\"/>\n" +
            "      <mouse_options_list/>\n" +
            "      <intensity_list/>\n" +
            "      <button_map/>\n" +
            "      <axis_map/>\n" +
            "      <joystick_corrections_list/>\n" +
            "    </configuration>\n" +
            "  </controller>\n" +
            "</root>\n";

        public static GimxProfile CreateNew(string path)
        {
            var p = new GimxProfile();
            p.FilePath = path;
            p.Doc = new XmlDocument { PreserveWhitespace = false };
            p.Doc.LoadXml(Template);
            return p;
        }

        public static GimxProfile Load(string path)
        {
            var p = new GimxProfile();
            p.FilePath = path;
            p.Doc = new XmlDocument { PreserveWhitespace = false };
            p.Doc.Load(path);
            p.Parse();
            return p;
        }

        public static GimxProfile LoadFromString(string xml, string path)
        {
            var p = new GimxProfile();
            p.FilePath = path;
            p.Doc = new XmlDocument { PreserveWhitespace = false };
            p.Doc.LoadXml(xml);
            p.Parse();
            return p;
        }

        XmlElement Controller()
        {
            var root = Doc.DocumentElement;
            if (root == null || root.Name != "root") throw new FormatException("Not a GIMX configuration (root missing).");
            var c = root.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "controller" && e.GetAttribute("id") == "1");
            if (c == null)
            {
                c = Doc.CreateElement("controller");
                c.SetAttribute("id", "1"); c.SetAttribute("dpi", "0"); c.SetAttribute("type", ControllerType);
                root.AppendChild(c);
            }
            return c;
        }

        XmlElement Configuration()
        {
            var c = Controller();
            var cfg = c.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "configuration" && e.GetAttribute("id") == "1");
            if (cfg == null)
            {
                var tmp = new XmlDocument(); tmp.LoadXml(Template);
                cfg = (XmlElement)Doc.ImportNode(tmp.SelectSingleNode("/root/controller/configuration"), true);
                c.AppendChild(cfg);
            }
            return cfg;
        }

        XmlElement Child(XmlElement parent, string name, string before = null)
        {
            var e = parent.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == name);
            if (e != null) return e;
            e = Doc.CreateElement(name);
            var ref_ = before == null ? null : parent.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == before);
            if (ref_ != null) parent.InsertBefore(e, ref_); else parent.AppendChild(e);
            return e;
        }

        static int Int(XmlElement e, string attr, int def = 0)
        {
            int v;
            return int.TryParse(e.GetAttribute(attr), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        static double Dbl(XmlElement e, string attr, double def = 0)
        {
            double v;
            return double.TryParse(e.GetAttribute(attr), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        static XmlElement Device(XmlElement e) { return e.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == "device"); }
        static XmlElement Event(XmlElement e) { return e.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == "event"); }

        string loadedType;

        void Parse()
        {
            var c = Controller();
            ControllerType = c.GetAttribute("type");
            loadedType = ControllerType;
            var cfg = Configuration();

            var axisMap = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "axis_map");
            var corrections = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "joystick_corrections_list");

            if (axisMap != null)
            {
                foreach (var a in axisMap.ChildNodes.OfType<XmlElement>().Where(x => x.Name == "axis"))
                {
                    var map = Axes.FirstOrDefault(m => m.Target == a.GetAttribute("id"));
                    var dev = Device(a); var ev = Event(a);
                    if (map == null || dev == null || ev == null) continue;
                    if (dev.GetAttribute("type") != "joystick" || ev.GetAttribute("type") != "axis") continue;
                    map.Input = new InputRef { DeviceName = dev.GetAttribute("name"), DeviceId = Int(dev, "id"), Index = Int(ev, "id") };
                    loadedAxisInputs.Add(map.Input.Clone());
                    if (map == Wheel) map.Invert = Dbl(ev, "multiplier") < 0;
                    map.LoadedInput = map.Input.Clone();
                    map.LoadedInvert = map.Invert;
                    map.LoadedEvent = (XmlElement)ev.CloneNode(true);
                }
            }

            if (corrections != null)
            {
                foreach (var corr in corrections.ChildNodes.OfType<XmlElement>().Where(x => x.Name == "correction"))
                {
                    var dev = Device(corr); var ev = Event(corr);
                    if (dev == null || ev == null) continue;
                    foreach (var pedal in new[] { Gas, Brake, Clutch })
                    {
                        if (pedal.Input != null && pedal.Input.DeviceName == dev.GetAttribute("name")
                            && pedal.Input.DeviceId == Int(dev, "id") && pedal.Input.Index == Int(ev, "id"))
                        {
                            pedal.Calibration = PedalCalibration.FromCorrection(Int(corr, "low_value"), Int(corr, "high_value"),
                                Int(corr, "low_coef"), Int(corr, "high_coef"));
                            pedal.LoadedCalibration = pedal.Calibration;
                            pedal.LoadedCorrection = (XmlElement)corr.CloneNode(true);
                        }
                    }
                }
            }

            Buttons.Clear();
            PsCombo = null;
            var buttonMap = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "button_map");
            if (buttonMap != null)
            {
                var entries = new List<KeyValuePair<string, InputRef>>();
                foreach (var b in buttonMap.ChildNodes.OfType<XmlElement>().Where(x => x.Name == "button"))
                {
                    var dev = Device(b); var ev = Event(b);
                    if (dev == null || ev == null || dev.GetAttribute("type") != "joystick" || ev.GetAttribute("type") != "button") continue;
                    entries.Add(new KeyValuePair<string, InputRef>(b.GetAttribute("id"),
                        new InputRef { DeviceName = dev.GetAttribute("name"), DeviceId = Int(dev, "id"), Index = Int(ev, "id") }));
                }
                // a wheel button mapped to both Select and Start is the PS combo
                var wheelType = EmulatedWheel.Find(ControllerType);
                if (wheelType == null || wheelType.NeedsPsCombo)
                {
                    foreach (var sel in entries.Where(e => e.Key == EmulatedWheel.SelectId))
                    {
                        if (entries.Any(e => e.Key == EmulatedWheel.StartId && Same(e.Value, sel.Value)))
                        {
                            PsCombo = sel.Value.Clone();
                            break;
                        }
                    }
                }
                foreach (var e in entries)
                {
                    if (PsCombo != null && (e.Key == EmulatedWheel.SelectId || e.Key == EmulatedWheel.StartId) && Same(e.Value, PsCombo)) continue;
                    Buttons[e.Key] = e.Value;
                }
            }

            var ff = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "force_feedback");
            ForceFeedback = new ForceFeedbackSettings();
            if (ff != null)
            {
                var dev = Device(ff);
                if (dev != null) ForceFeedback.Device = new InputRef { DeviceName = dev.GetAttribute("name"), DeviceId = Int(dev, "id") };
                ForceFeedback.WheelRange = Int(ff, "wheel_range");
                var inv = ff.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == "inversion");
                ForceFeedback.Invert = inv != null && inv.GetAttribute("enable") == "yes";
                var gain = ff.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.Name == "gain");
                if (gain != null)
                {
                    ForceFeedback.Rumble = Int(gain, "rumble", 100); ForceFeedback.Constant = Int(gain, "constant", 100);
                    ForceFeedback.Spring = Int(gain, "spring", 100); ForceFeedback.Damper = Int(gain, "damper", 100);
                }
            }
        }

        public static bool Same(InputRef a, InputRef b)
        {
            return a != null && b != null && a.DeviceName == b.DeviceName && a.DeviceId == b.DeviceId && a.Index == b.Index;
        }

        XmlElement NewDevice(InputRef r)
        {
            var d = Doc.CreateElement("device");
            d.SetAttribute("type", "joystick");
            d.SetAttribute("id", r.DeviceId.ToString(CultureInfo.InvariantCulture));
            d.SetAttribute("name", r.DeviceName);
            return d;
        }

        static string F(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }

        /// <summary>Write the managed settings into the XML document.</summary>
        public void Apply()
        {
            var wheel = EmulatedWheel.Find(ControllerType) ?? EmulatedWheel.All[0];
            Controller().SetAttribute("type", wheel.Type);
            var cfg = Configuration();

            // --- axes ---
            var axisMap = Child(cfg, "axis_map", "joystick_corrections_list");
            var corrections = Child(cfg, "joystick_corrections_list", "force_feedback");
            foreach (var m in Axes)
            {
                foreach (var old in axisMap.ChildNodes.OfType<XmlElement>()
                         .Where(a => a.Name == "axis" && a.GetAttribute("id") == m.Target
                                && Device(a) != null && Device(a).GetAttribute("type") == "joystick").ToList())
                    axisMap.RemoveChild(old);
            }
            // remove corrections of the axes we map now or mapped before (they are rewritten below)
            foreach (var input in Axes.Where(x => x.Input != null).Select(x => x.Input).Concat(loadedAxisInputs).ToList())
            {
                foreach (var old in corrections.ChildNodes.OfType<XmlElement>().Where(c => c.Name == "correction"
                         && Device(c) != null && Device(c).GetAttribute("name") == input.DeviceName
                         && Int(Device(c), "id") == input.DeviceId && Event(c) != null && Int(Event(c), "id") == input.Index).ToList())
                    corrections.RemoveChild(old);
            }
            foreach (var m in Axes)
            {
                if (m.Input == null) continue;
                var a = Doc.CreateElement("axis");
                a.SetAttribute("id", m.Target);
                a.SetAttribute("label", m == Wheel ? "wheel" : m == Gas ? "gas" : m == Brake ? "brake" : "clutch");
                a.AppendChild(NewDevice(m.Input));
                XmlElement ev;
                if (m.InputUnchanged && m.Invert == m.LoadedInvert && m.LoadedEvent != null && wheel.Type == loadedType)
                {
                    // unchanged mapping: keep the user's own values (multiplier, dead zone, exponent...)
                    ev = (XmlElement)Doc.ImportNode(m.LoadedEvent, true);
                }
                else
                {
                    ev = Doc.CreateElement("event");
                    ev.SetAttribute("type", "axis");
                    ev.SetAttribute("id", m.Input.Index.ToString(CultureInfo.InvariantCulture));
                    ev.SetAttribute("dead_zone", "0");
                    double mult = m == Wheel ? wheel.WheelMultiplier() * (m.Invert ? -1 : 1) : wheel.PedalMultiplier();
                    ev.SetAttribute("multiplier", F(mult));
                    ev.SetAttribute("exponent", "1.00");
                    ev.SetAttribute("shape", "");
                }
                a.AppendChild(ev);
                axisMap.AppendChild(a);

                if (m != Wheel && m.Calibration != null && m.InputUnchanged && ReferenceEquals(m.Calibration, m.LoadedCalibration) && m.LoadedCorrection != null)
                {
                    corrections.AppendChild(Doc.ImportNode(m.LoadedCorrection, true)); // unchanged calibration
                }
                else if (m != Wheel && m.Calibration != null)
                {
                    int lv, hv, lc, hc;
                    m.Calibration.ToCorrection(out lv, out hv, out lc, out hc);
                    var c = Doc.CreateElement("correction");
                    c.SetAttribute("low_value", lv.ToString(CultureInfo.InvariantCulture));
                    c.SetAttribute("low_coef", lc.ToString(CultureInfo.InvariantCulture));
                    c.SetAttribute("high_value", hv.ToString(CultureInfo.InvariantCulture));
                    c.SetAttribute("high_coef", hc.ToString(CultureInfo.InvariantCulture));
                    c.AppendChild(NewDevice(m.Input));
                    var cev = Doc.CreateElement("event");
                    cev.SetAttribute("type", "axis");
                    cev.SetAttribute("id", m.Input.Index.ToString(CultureInfo.InvariantCulture));
                    c.AppendChild(cev);
                    corrections.AppendChild(c);
                }
            }

            // --- buttons: the app manages all joystick button mappings of this profile ---
            var buttonMap = Child(cfg, "button_map", "axis_map");
            foreach (var old in buttonMap.ChildNodes.OfType<XmlElement>()
                     .Where(b => b.Name == "button" && Device(b) != null && Device(b).GetAttribute("type") == "joystick"
                            && Event(b) != null && Event(b).GetAttribute("type") == "button").ToList())
                buttonMap.RemoveChild(old);
            var allButtons = Buttons.Where(k => k.Value != null).ToList();
            if (PsCombo != null && wheel.NeedsPsCombo)
            {
                allButtons.Add(new KeyValuePair<string, InputRef>(EmulatedWheel.SelectId, PsCombo));
                allButtons.Add(new KeyValuePair<string, InputRef>(EmulatedWheel.StartId, PsCombo));
            }
            foreach (var kv in allButtons.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (kv.Value == null) continue;
                var b = Doc.CreateElement("button");
                b.SetAttribute("id", kv.Key);
                b.SetAttribute("label", "");
                b.AppendChild(NewDevice(kv.Value));
                var ev = Doc.CreateElement("event");
                ev.SetAttribute("type", "button");
                ev.SetAttribute("id", kv.Value.Index.ToString(CultureInfo.InvariantCulture));
                b.AppendChild(ev);
                buttonMap.AppendChild(b);
            }

            // --- force feedback ---
            var oldFf = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "force_feedback");
            if (ForceFeedback.Device == null || string.IsNullOrEmpty(ForceFeedback.Device.DeviceName))
            {
                if (oldFf != null) cfg.RemoveChild(oldFf);
            }
            else
            {
                var ff = Doc.CreateElement("force_feedback");
                if (ForceFeedback.WheelRange > 0) ff.SetAttribute("wheel_range", ForceFeedback.WheelRange.ToString(CultureInfo.InvariantCulture));
                ff.AppendChild(NewDevice(ForceFeedback.Device));
                var inv = Doc.CreateElement("inversion");
                inv.SetAttribute("enable", ForceFeedback.Invert ? "yes" : "no");
                ff.AppendChild(inv);
                var gain = Doc.CreateElement("gain");
                gain.SetAttribute("rumble", ForceFeedback.Rumble.ToString(CultureInfo.InvariantCulture));
                gain.SetAttribute("constant", ForceFeedback.Constant.ToString(CultureInfo.InvariantCulture));
                gain.SetAttribute("spring", ForceFeedback.Spring.ToString(CultureInfo.InvariantCulture));
                gain.SetAttribute("damper", ForceFeedback.Damper.ToString(CultureInfo.InvariantCulture));
                ff.AppendChild(gain);
                // GIMX expects force_feedback after joystick_corrections_list and before macros
                if (oldFf != null) cfg.ReplaceChild(ff, oldFf);
                else
                {
                    var macros = cfg.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "macros");
                    if (macros != null) cfg.InsertBefore(ff, macros); else cfg.AppendChild(ff);
                }
            }
        }

        public string ToXml()
        {
            Apply();
            using (var sw = new Utf8StringWriter())
            {
                var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = new System.Text.UTF8Encoding(false) };
                using (var w = XmlWriter.Create(sw, settings)) Doc.Save(w);
                return sw.ToString() + "\n";
            }
        }

        /// <summary>Save, keeping a backup of the previous version (.bak).</summary>
        public void Save(string path = null)
        {
            if (path != null) FilePath = path;
            string xml = ToXml();
            if (File.Exists(FilePath))
            {
                try { File.Copy(FilePath, FilePath + ".bak", true); } catch (IOException) { }
            }
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, xml, new System.Text.UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }

        sealed class Utf8StringWriter : StringWriter
        {
            public override System.Text.Encoding Encoding { get { return new System.Text.UTF8Encoding(false); } }
        }
    }
}
