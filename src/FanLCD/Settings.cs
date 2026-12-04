using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>Minimal INI reader: [section] + key = value, # or ; comments.</summary>
    public sealed class IniFile
    {
        public readonly Dictionary<string, Dictionary<string, string>> Sections =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public static IniFile Load(string path)
        {
            var ini = new IniFile();
            var cur = ini.Section("");
            foreach (var raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                if (line[0] == '[' && line.EndsWith("]")) { cur = ini.Section(line.Substring(1, line.Length - 2).Trim()); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string val = line.Substring(eq + 1).Trim();
                int hash = val.IndexOf(" #", StringComparison.Ordinal);
                if (hash >= 0) val = val.Substring(0, hash).TrimEnd();
                if (val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"') val = val.Substring(1, val.Length - 2);
                cur[line.Substring(0, eq).Trim()] = val;
            }
            return ini;
        }

        public Dictionary<string, string> Section(string name)
        {
            if (!Sections.TryGetValue(name, out var d))
                Sections[name] = d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return d;
        }
    }

    public enum ScreenMode { Gauge, Clock, Image, Gif, Test, Off }

    public sealed class ScreenSettings
    {
        public string Name = "screen";
        public string Serial = "";
        public ScreenMode Mode = ScreenMode.Gauge;
        public string Sensor = "cpu.temp";
        public string Label = "CPU";
        public string Unit = "°C";
        public int Decimals = 0;
        public double Min = 20, Max = 95, Warn = 75, Crit = 85;
        public string Ring2Sensor = "";                 // second (inner) ring, e.g. fan RPM next to a temperature
        public double Ring2Min = 0, Ring2Max = 2000;
        public Color Ring2Color = Color.FromArgb(0x4F, 0xC3, 0xF7);
        public string Ring3Sensor = "";                 // outer ring, along the screen edge
        public double Ring3Min = 0, Ring3Max = 2000;
        public Color Ring3Color = Color.FromArgb(0xFF, 0xB7, 0x4D);
        // Extra rings get the same styling as the main ring: warn/crit colours, rainbow, blocks, flat ends, glow.
        public bool Ring2Levels, Ring3Levels;                 // colour by warn/crit levels
        public double Ring2Warn = 1500, Ring2Crit = 1800, Ring3Warn = 1500, Ring3Crit = 1800;
        public Color Ring2WarnColor = Color.FromArgb(0xFF, 0xB0, 0x20), Ring2CritColor = Color.FromArgb(0xFF, 0x40, 0x40);
        public Color Ring3WarnColor = Color.FromArgb(0xFF, 0xB0, 0x20), Ring3CritColor = Color.FromArgb(0xFF, 0x40, 0x40);
        public bool Ring2Rainbow, Ring3Rainbow, Ring2Flat, Ring3Flat, Ring2Glow, Ring3Glow;
        public int Ring2Segments, Ring3Segments;
        // Units: filled in from the sensor unless "custom" is ticked.
        public bool UnitCustom, Unit2Custom, Unit3Custom, Unit4Custom;
        public string Sensor2 = "";
        public string Label2 = "";
        public string Unit2 = "";
        public int Decimals2 = 0;
        public string Sensor3 = "";
        public string Label3 = "";
        public string Unit3 = "";
        public int Decimals3 = 0;
        public string Sensor4 = "";
        public string Label4 = "";
        public string Unit4 = "";
        public int Decimals4 = 0;
        public bool LinesBold = false; // values of the extra lines in bold
        public bool TitleBold = false, UnitBold = false;                       // main title / main unit in bold
        public bool LabelBold2, LabelBold3, LabelBold4, UnitBold2, UnitBold3, UnitBold4; // per extra line
        public int LineShift2, LineShift3, LineShift4;                          // per extra line, px (+ = down), on top of LinesShift
        public int LineScale = 100;   // % size of the extra lines (they also size themselves by count)
        // Per-element sizes (%) and vertical shifts (px, + = down)
        public int TitleSize = 100, ValueSize = 100, UnitSize = 100, NumbersSize = 100;
        public int TitleShift = 0, ValueShift = 0, LinesShift = 0;
        public string Position = "";
        public bool ShowTitle = true; // hiding the title gives the value more room  // your name for where the screen sits, e.g. "Top fan"
        public string Image = "";
        public int BackgroundDim = 55;
        public int Rotate = 0;
        public int Brightness = 80;
        public Color Accent = Color.FromArgb(0x3D, 0xDC, 0x84);
        public Color WarnColor = Color.FromArgb(0xFF, 0xB0, 0x20);
        public Color CritColor = Color.FromArgb(0xFF, 0x40, 0x40);
        public Color Text = Color.White;
        public Color Track = Color.FromArgb(0x2A, 0x2A, 0x2A);
        public bool Fixed24h = true;
        public string Theme = "";
        public Color Bg1 = Color.Black, Bg2 = Color.Black;
        public float Thickness = 28;
        public bool Glow, Rainbow;
        public int Segments = 0;      // 0 = smooth ring, otherwise number of blocks
        public bool Ticks = false;    // scale marks inside the ring + min/max numbers
        public bool FlatEnds = false; // square ring ends instead of round

        public ScreenSettings Clone() => (ScreenSettings)MemberwiseClone();

        /// <summary>The look of extra ring 2 (inner) or 3 (outer) as a ScreenSettings, so it is drawn by the same code as the main ring.</summary>
        public ScreenSettings ForRing(int n, float thickness)
        {
            var r = Clone();
            bool two = n == 2;
            r.Thickness = thickness;
            r.Min = two ? Ring2Min : Ring3Min; r.Max = two ? Ring2Max : Ring3Max;
            r.Accent = two ? Ring2Color : Ring3Color;
            bool levels = two ? Ring2Levels : Ring3Levels;
            r.Warn = levels ? (two ? Ring2Warn : Ring3Warn) : double.MaxValue / 4;
            r.Crit = levels ? (two ? Ring2Crit : Ring3Crit) : double.MaxValue / 2;
            r.WarnColor = two ? Ring2WarnColor : Ring3WarnColor; r.CritColor = two ? Ring2CritColor : Ring3CritColor;
            r.Rainbow = two ? Ring2Rainbow : Ring3Rainbow;
            r.Segments = two ? Ring2Segments : Ring3Segments;
            r.FlatEnds = two ? Ring2Flat : Ring3Flat;
            r.Glow = two ? Ring2Glow : Ring3Glow;
            r.Track = Color.FromArgb(110, Track);
            return r;
        }

        /// <summary>A copy with the units of non-custom readings filled in from the sensors.</summary>
        public ScreenSettings WithUnits(Func<string, string> unitOf)
        {
            if (unitOf == null) return this;
            var r = Clone();
            string U(string sensor, string own, bool custom) => custom || string.IsNullOrEmpty(sensor) ? own : (unitOf(sensor) ?? own);
            r.Unit = U(Sensor, Unit, UnitCustom);
            r.Unit2 = U(Sensor2, Unit2, Unit2Custom);
            r.Unit3 = U(Sensor3, Unit3, Unit3Custom);
            r.Unit4 = U(Sensor4, Unit4, Unit4Custom);
            return r;
        }

        /// <summary>Copies everything about the look (theme, colours, ring style, brightness) but not
        /// what the screen shows (mode, sensors, titles, ranges, picture) or how it is mounted (rotation).</summary>
        public void CopyLookFrom(ScreenSettings o)
        {
            Theme = o.Theme;
            Ring2Color = o.Ring2Color; Ring3Color = o.Ring3Color;
            Ring2Levels = o.Ring2Levels; Ring3Levels = o.Ring3Levels; Ring2WarnColor = o.Ring2WarnColor; Ring2CritColor = o.Ring2CritColor;
            Ring3WarnColor = o.Ring3WarnColor; Ring3CritColor = o.Ring3CritColor; Ring2Rainbow = o.Ring2Rainbow; Ring3Rainbow = o.Ring3Rainbow;
            Ring2Flat = o.Ring2Flat; Ring3Flat = o.Ring3Flat; Ring2Glow = o.Ring2Glow; Ring3Glow = o.Ring3Glow;
            Ring2Segments = o.Ring2Segments; Ring3Segments = o.Ring3Segments; Accent = o.Accent; WarnColor = o.WarnColor; CritColor = o.CritColor; Text = o.Text; Track = o.Track;
            Bg1 = o.Bg1; Bg2 = o.Bg2; Thickness = o.Thickness; Glow = o.Glow; Rainbow = o.Rainbow;
            Segments = o.Segments; Ticks = o.Ticks; FlatEnds = o.FlatEnds; LineScale = o.LineScale; LinesBold = o.LinesBold;
            TitleBold = o.TitleBold; UnitBold = o.UnitBold;
            LabelBold2 = o.LabelBold2; LabelBold3 = o.LabelBold3; LabelBold4 = o.LabelBold4;
            UnitBold2 = o.UnitBold2; UnitBold3 = o.UnitBold3; UnitBold4 = o.UnitBold4;
            LineShift2 = o.LineShift2; LineShift3 = o.LineShift3; LineShift4 = o.LineShift4;
            TitleSize = o.TitleSize; ValueSize = o.ValueSize; UnitSize = o.UnitSize; NumbersSize = o.NumbersSize;
            TitleShift = o.TitleShift; ValueShift = o.ValueShift; LinesShift = o.LinesShift; ShowTitle = o.ShowTitle;
            BackgroundDim = o.BackgroundDim; Brightness = o.Brightness; Fixed24h = o.Fixed24h;
        }
    }

    public sealed class AppSettings
    {
        public int UpdateMs = 1000;
        public int JpegQuality = 90;
        public string GpuHint = "";
        public bool Motherboard = false;           // built-in library: motherboard chips (fan headers, VRM, …)
        public bool UseHwInfo = true;              // read HWiNFO's shared memory
        public bool UseLibrary = true;             // built-in library (LibreHardwareMonitor)
        public bool PreferLibrary = false;         // both on: try the library first (else HWiNFO first)
        public bool LibCpu = true, LibGpu = true, LibMemory = true, LibStorage = false, LibPsu = false, LibControllers = false;

        /// <summary>Summary of the selection (kept for the system check and older code).</summary>
        public SensorSource Source => UseHwInfo && UseLibrary ? SensorSource.Auto : UseHwInfo ? SensorSource.HwInfo : SensorSource.Lhm;

        /// <summary>Anything that needs the sensor readers rebuilt when it changes.</summary>
        public string SensorKey => string.Join(",", GpuHint, Motherboard, UseHwInfo, UseLibrary, PreferLibrary, LibCpu, LibGpu, LibMemory, LibStorage, LibPsu, LibControllers);
        public bool Verbose = false;
        public List<ScreenSettings> Screens = new List<ScreenSettings>();
        public string FilePath;

        public static string DefaultPath => Path.Combine(Log.DataDirectory, "FanLCD.ini");

        public static AppSettings Load(string path = null)
        {
            Themes.Reload();
            path = path ?? DefaultPath;
            if (!File.Exists(path)) File.WriteAllText(path, DefaultText);
            var ini = IniFile.Load(path);
            var s = new AppSettings { FilePath = path };
            var g = ini.Section("general");
            s.UpdateMs = Int(g, "update_ms", 1000, 250, 10000);
            s.JpegQuality = Int(g, "jpeg_quality", 90, 50, 100);
            s.GpuHint = Str(g, "gpu", "");
            s.Motherboard = Bool(g, "motherboard_sensors", false);
            // Older files have one "sensor_source" choice; newer ones say which sources are on.
            string legacy = Str(g, "sensor_source", "auto").ToLowerInvariant();
            s.UseHwInfo = Bool(g, "sensors_hwinfo", legacy != "lhm" && legacy != "librehardwaremonitor");
            s.UseLibrary = Bool(g, "sensors_library", legacy != "hwinfo");
            if (!s.UseHwInfo && !s.UseLibrary) s.UseLibrary = true;
            s.PreferLibrary = Bool(g, "prefer_library", false);
            s.LibCpu = Bool(g, "library_cpu", true);
            s.LibGpu = Bool(g, "library_gpu", true);
            s.LibMemory = Bool(g, "library_memory", true);
            s.LibStorage = Bool(g, "library_storage", false);
            s.LibPsu = Bool(g, "library_psu", false);
            s.LibControllers = Bool(g, "library_controllers", false);
            s.Verbose = Bool(g, "debug_log", false);

            foreach (var kv in ini.Sections.Where(k => k.Key.StartsWith("screen", StringComparison.OrdinalIgnoreCase)).OrderBy(k => k.Key))
            {
                var d = kv.Value;
                var sc = new ScreenSettings { Name = kv.Key };
                sc.Serial = Str(d, "serial", "").ToUpperInvariant();
                var theme = FanLCD.Themes.Find(Str(d, "theme", ""));
                if (theme != null) FanLCD.Themes.Apply(sc, theme);
                sc.Mode = Enum.TryParse(Str(d, "mode", "gauge"), true, out ScreenMode m) ? m : ScreenMode.Gauge;
                sc.Sensor = Str(d, "sensor", sc.Sensor);
                sc.Label = Str(d, "label", sc.Label);
                sc.Unit = Str(d, "unit", sc.Unit);
                sc.Decimals = Int(d, "decimals", 0, 0, 2);
                sc.Min = Dbl(d, "min", sc.Min);
                sc.Max = Dbl(d, "max", sc.Max);
                sc.Warn = Dbl(d, "warn", sc.Warn);
                sc.Crit = Dbl(d, "crit", sc.Crit);
                sc.Ring2Sensor = Str(d, "ring2_sensor", "");
                sc.Ring2Min = Dbl(d, "ring2_min", 0);
                sc.Ring2Max = Dbl(d, "ring2_max", 2000);
                sc.Ring2Color = Col(d, "ring2_color", sc.Ring2Color);
                sc.Ring3Sensor = Str(d, "ring3_sensor", "");
                sc.Ring3Min = Dbl(d, "ring3_min", 0);
                sc.Ring3Max = Dbl(d, "ring3_max", 2000);
                sc.Ring3Color = Col(d, "ring3_color", sc.Ring3Color);
                foreach (int rn in new[] { 2, 3 })
                {
                    string k = "ring" + rn + "_";
                    bool lv = Bool(d, k + "levels", false); double w = Dbl(d, k + "warn", 1500), c = Dbl(d, k + "crit", 1800);
                    Color wc = Col(d, k + "warn_color", sc.Ring2WarnColor), cc = Col(d, k + "crit_color", sc.Ring2CritColor);
                    bool rb = Bool(d, k + "rainbow", false), fl = Bool(d, k + "flat_ends", false), gl = Bool(d, k + "glow", false);
                    int sg = (int)Dbl(d, k + "segments", 0);
                    if (rn == 2) { sc.Ring2Levels = lv; sc.Ring2Warn = w; sc.Ring2Crit = c; sc.Ring2WarnColor = wc; sc.Ring2CritColor = cc; sc.Ring2Rainbow = rb; sc.Ring2Flat = fl; sc.Ring2Glow = gl; sc.Ring2Segments = sg; }
                    else { sc.Ring3Levels = lv; sc.Ring3Warn = w; sc.Ring3Crit = c; sc.Ring3WarnColor = wc; sc.Ring3CritColor = cc; sc.Ring3Rainbow = rb; sc.Ring3Flat = fl; sc.Ring3Glow = gl; sc.Ring3Segments = sg; }
                }
                sc.UnitCustom = Bool(d, "unit_custom", false);
                sc.Unit2Custom = Bool(d, "unit2_custom", false);
                sc.Unit3Custom = Bool(d, "unit3_custom", false);
                sc.Unit4Custom = Bool(d, "unit4_custom", false);
                sc.Sensor2 = Str(d, "sensor2", "");
                sc.Label2 = Str(d, "label2", "");
                sc.Unit2 = Str(d, "unit2", "");
                sc.Decimals2 = Int(d, "decimals2", 0, 0, 2);
                sc.Sensor3 = Str(d, "sensor3", "");
                sc.Label3 = Str(d, "label3", "");
                sc.Unit3 = Str(d, "unit3", "");
                sc.Decimals3 = Int(d, "decimals3", 0, 0, 2);
                sc.Sensor4 = Str(d, "sensor4", "");
                sc.Label4 = Str(d, "label4", "");
                sc.Unit4 = Str(d, "unit4", "");
                sc.Decimals4 = Int(d, "decimals4", 0, 0, 2);
                sc.LineScale = Int(d, "line_size", 100, 50, 150);
                sc.LinesBold = Bool(d, "lines_bold", false);
                sc.TitleBold = Bool(d, "title_bold", false);
                sc.UnitBold = Bool(d, "unit_bold", false);
                sc.LabelBold2 = Bool(d, "label2_bold", false); sc.UnitBold2 = Bool(d, "unit2_bold", false);
                sc.LabelBold3 = Bool(d, "label3_bold", false); sc.UnitBold3 = Bool(d, "unit3_bold", false);
                sc.LabelBold4 = Bool(d, "label4_bold", false); sc.UnitBold4 = Bool(d, "unit4_bold", false);
                sc.LineShift2 = Int(d, "line2_shift", 0, -200, 200);
                sc.LineShift3 = Int(d, "line3_shift", 0, -200, 200);
                sc.LineShift4 = Int(d, "line4_shift", 0, -200, 200);
                sc.TitleSize = Int(d, "title_size", 100, 50, 200);
                sc.ValueSize = Int(d, "value_size", 100, 50, 200);
                sc.UnitSize = Int(d, "unit_size", 100, 50, 200);
                sc.NumbersSize = Int(d, "numbers_size", 100, 50, 200);
                sc.TitleShift = Int(d, "title_shift", 0, -80, 80);
                sc.ValueShift = Int(d, "value_shift", 0, -80, 80);
                sc.LinesShift = Int(d, "lines_shift", 0, -80, 80);
                sc.Position = Str(d, "position", "");
                sc.ShowTitle = Bool(d, "show_title", true);
                sc.Image = Environment.ExpandEnvironmentVariables(Str(d, "image", ""));
                sc.BackgroundDim = Int(d, "background_dim", 55, 0, 100);
                sc.Rotate = Int(d, "rotate", 0, 0, 270) / 90 * 90;
                sc.Brightness = Int(d, "brightness", 80, 0, 100);
                sc.Accent = Col(d, "color", sc.Accent);
                sc.WarnColor = Col(d, "warn_color", sc.WarnColor);
                sc.CritColor = Col(d, "crit_color", sc.CritColor);
                sc.Text = Col(d, "text_color", sc.Text);
                sc.Track = Col(d, "track_color", sc.Track);
                sc.Fixed24h = Bool(d, "clock_24h", true);
                sc.Bg1 = Col(d, "bg_color", sc.Bg1);
                sc.Bg2 = Col(d, "bg_color2", sc.Bg2);
                sc.Thickness = (float)Math.Max(6, Math.Min(60, Dbl(d, "thickness", sc.Thickness)));
                sc.Glow = Bool(d, "glow", sc.Glow);
                sc.Rainbow = Bool(d, "rainbow", sc.Rainbow);
                sc.Segments = Int(d, "segments", 0, 0, 60);
                sc.Ticks = Bool(d, "ticks", false);
                sc.FlatEnds = Bool(d, "flat_ends", false);
                s.Screens.Add(sc);
            }
            return s;
        }

        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>Writes the settings back to the INI file (used by the settings window).</summary>
        public void Save(string path = null)
        {
            path = path ?? FilePath ?? DefaultPath;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# FanLCD settings (written by the settings window; hand edits are fine too).");
            sb.AppendLine("# Sensors: " + string.Join(" ", SensorHub.Aliases) + ", hwinfo:<sensor>|<label> or /identifiers from List sensors.");
            sb.AppendLine("# sensors_hwinfo / sensors_library: which sensor sources to use (both = HWiNFO first, then built-in; prefer_library flips it).");
            sb.AppendLine("# library_*: which hardware the built-in library (LibreHardwareMonitor) reads. motherboard_sensors = its motherboard group.");
            sb.AppendLine("# Modes: gauge clock image gif test off. Colors: #RRGGBB");
            sb.AppendLine();
            sb.AppendLine("[general]");
            sb.AppendLine($"update_ms = {UpdateMs}");
            sb.AppendLine($"jpeg_quality = {JpegQuality}");
            sb.AppendLine($"gpu = {GpuHint}");
            sb.AppendLine($"motherboard_sensors = {(Motherboard ? "true" : "false")}");
            string B(bool v) => v ? "true" : "false";
            sb.AppendLine($"sensors_hwinfo = {B(UseHwInfo)}");
            sb.AppendLine($"sensors_library = {B(UseLibrary)}");
            sb.AppendLine($"prefer_library = {B(PreferLibrary)}");
            sb.AppendLine($"library_cpu = {B(LibCpu)}");
            sb.AppendLine($"library_gpu = {B(LibGpu)}");
            sb.AppendLine($"library_memory = {B(LibMemory)}");
            sb.AppendLine($"library_storage = {B(LibStorage)}");
            sb.AppendLine($"library_psu = {B(LibPsu)}");
            sb.AppendLine($"library_controllers = {B(LibControllers)}");
            sb.AppendLine($"debug_log = {(Verbose ? "true" : "false")}");
            int n = 1;
            foreach (var sc in Screens)
            {
                sb.AppendLine();
                sb.AppendLine($"[screen{n++}]");
                sb.AppendLine($"serial = {sc.Serial}");
                sb.AppendLine($"mode = {sc.Mode.ToString().ToLowerInvariant()}");
                sb.AppendLine($"theme = {sc.Theme}");
                sb.AppendLine($"sensor = {sc.Sensor}");
                sb.AppendLine($"label = {sc.Label}");
                sb.AppendLine($"unit = {sc.Unit}");
                sb.AppendLine($"decimals = {sc.Decimals}");
                sb.AppendLine($"min = {Num(sc.Min)}");
                sb.AppendLine($"max = {Num(sc.Max)}");
                sb.AppendLine($"warn = {Num(sc.Warn)}");
                sb.AppendLine($"crit = {Num(sc.Crit)}");
                sb.AppendLine($"ring2_sensor = {sc.Ring2Sensor}");
                sb.AppendLine($"ring2_min = {sc.Ring2Min.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"ring2_max = {sc.Ring2Max.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"ring2_color = {Hex(sc.Ring2Color)}");
                sb.AppendLine($"ring3_sensor = {sc.Ring3Sensor}");
                sb.AppendLine($"ring3_min = {sc.Ring3Min.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"ring3_max = {sc.Ring3Max.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"ring3_color = {Hex(sc.Ring3Color)}");
                foreach (int rn in new[] { 2, 3 })
                {
                    bool two = rn == 2; string k = "ring" + rn + "_";
                    sb.AppendLine($"{k}levels = {((two ? sc.Ring2Levels : sc.Ring3Levels) ? "true" : "false")}");
                    sb.AppendLine($"{k}warn = {(two ? sc.Ring2Warn : sc.Ring3Warn).ToString(CultureInfo.InvariantCulture)}");
                    sb.AppendLine($"{k}crit = {(two ? sc.Ring2Crit : sc.Ring3Crit).ToString(CultureInfo.InvariantCulture)}");
                    sb.AppendLine($"{k}warn_color = {Hex(two ? sc.Ring2WarnColor : sc.Ring3WarnColor)}");
                    sb.AppendLine($"{k}crit_color = {Hex(two ? sc.Ring2CritColor : sc.Ring3CritColor)}");
                    sb.AppendLine($"{k}rainbow = {((two ? sc.Ring2Rainbow : sc.Ring3Rainbow) ? "true" : "false")}");
                    sb.AppendLine($"{k}segments = {(two ? sc.Ring2Segments : sc.Ring3Segments)}");
                    sb.AppendLine($"{k}flat_ends = {((two ? sc.Ring2Flat : sc.Ring3Flat) ? "true" : "false")}");
                    sb.AppendLine($"{k}glow = {((two ? sc.Ring2Glow : sc.Ring3Glow) ? "true" : "false")}");
                }
                sb.AppendLine($"unit_custom = {(sc.UnitCustom ? "true" : "false")}");
                sb.AppendLine($"unit2_custom = {(sc.Unit2Custom ? "true" : "false")}");
                sb.AppendLine($"unit3_custom = {(sc.Unit3Custom ? "true" : "false")}");
                sb.AppendLine($"unit4_custom = {(sc.Unit4Custom ? "true" : "false")}");
                sb.AppendLine($"sensor2 = {sc.Sensor2}");
                sb.AppendLine($"label2 = {sc.Label2}");
                sb.AppendLine($"unit2 = {sc.Unit2}");
                sb.AppendLine($"decimals2 = {sc.Decimals2}");
                sb.AppendLine($"sensor3 = {sc.Sensor3}");
                sb.AppendLine($"label3 = {sc.Label3}");
                sb.AppendLine($"unit3 = {sc.Unit3}");
                sb.AppendLine($"decimals3 = {sc.Decimals3}");
                sb.AppendLine($"sensor4 = {sc.Sensor4}");
                sb.AppendLine($"label4 = {sc.Label4}");
                sb.AppendLine($"unit4 = {sc.Unit4}");
                sb.AppendLine($"decimals4 = {sc.Decimals4}");
                sb.AppendLine($"line_size = {sc.LineScale}");
                sb.AppendLine($"lines_bold = {(sc.LinesBold ? "true" : "false")}");
                string TF(bool b) => b ? "true" : "false";
                sb.AppendLine($"title_bold = {TF(sc.TitleBold)}");
                sb.AppendLine($"unit_bold = {TF(sc.UnitBold)}");
                sb.AppendLine($"label2_bold = {TF(sc.LabelBold2)}");
                sb.AppendLine($"unit2_bold = {TF(sc.UnitBold2)}");
                sb.AppendLine($"label3_bold = {TF(sc.LabelBold3)}");
                sb.AppendLine($"unit3_bold = {TF(sc.UnitBold3)}");
                sb.AppendLine($"label4_bold = {TF(sc.LabelBold4)}");
                sb.AppendLine($"unit4_bold = {TF(sc.UnitBold4)}");
                sb.AppendLine($"line2_shift = {sc.LineShift2}");
                sb.AppendLine($"line3_shift = {sc.LineShift3}");
                sb.AppendLine($"line4_shift = {sc.LineShift4}");
                sb.AppendLine($"title_size = {sc.TitleSize}");
                sb.AppendLine($"value_size = {sc.ValueSize}");
                sb.AppendLine($"unit_size = {sc.UnitSize}");
                sb.AppendLine($"numbers_size = {sc.NumbersSize}");
                sb.AppendLine($"title_shift = {sc.TitleShift}");
                sb.AppendLine($"value_shift = {sc.ValueShift}");
                sb.AppendLine($"lines_shift = {sc.LinesShift}");
                sb.AppendLine($"position = {sc.Position}");
                sb.AppendLine($"show_title = {(sc.ShowTitle ? "true" : "false")}");
                sb.AppendLine($"image = {sc.Image}");
                sb.AppendLine($"background_dim = {sc.BackgroundDim}");
                sb.AppendLine($"rotate = {sc.Rotate}");
                sb.AppendLine($"brightness = {sc.Brightness}");
                sb.AppendLine($"color = {Hex(sc.Accent)}");
                sb.AppendLine($"warn_color = {Hex(sc.WarnColor)}");
                sb.AppendLine($"crit_color = {Hex(sc.CritColor)}");
                sb.AppendLine($"text_color = {Hex(sc.Text)}");
                sb.AppendLine($"track_color = {Hex(sc.Track)}");
                sb.AppendLine($"clock_24h = {(sc.Fixed24h ? "true" : "false")}");
                sb.AppendLine($"bg_color = {Hex(sc.Bg1)}");
                sb.AppendLine($"bg_color2 = {Hex(sc.Bg2)}");
                sb.AppendLine($"thickness = {Num(sc.Thickness)}");
                sb.AppendLine($"glow = {(sc.Glow ? "true" : "false")}");
                sb.AppendLine($"rainbow = {(sc.Rainbow ? "true" : "false")}");
                sb.AppendLine($"segments = {sc.Segments}");
                sb.AppendLine($"ticks = {(sc.Ticks ? "true" : "false")}");
                sb.AppendLine($"flat_ends = {(sc.FlatEnds ? "true" : "false")}");
            }
            File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(true));
        }

        static string Str(Dictionary<string, string> d, string k, string def) => d.TryGetValue(k, out var v) ? v : def;
        static int Int(Dictionary<string, string> d, string k, int def, int min, int max) =>
            d.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Math.Max(min, Math.Min(max, n)) : def;
        static double Dbl(Dictionary<string, string> d, string k, double def) =>
            d.TryGetValue(k, out var v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : def;
        static bool Bool(Dictionary<string, string> d, string k, bool def)
        {
            if (!d.TryGetValue(k, out var v)) return def;
            v = v.ToLowerInvariant();
            return v == "true" || v == "1" || v == "yes" || v == "on" ? true : v == "false" || v == "0" || v == "no" || v == "off" ? false : def;
        }
        static Color Col(Dictionary<string, string> d, string k, Color def)
        {
            if (!d.TryGetValue(k, out var v)) return def;
            v = v.Trim().TrimStart('#');
            if (v.Length == 6 && int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
                return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            try { return ColorTranslator.FromHtml(v); } catch { return def; }
        }

        public const string DefaultText =
@"# FanLCD settings. Changes are picked up automatically (or use the tray icon -> Reload).
# Sensors: cpu.temp cpu.ccd1 cpu.ccd2 cpu.load cpu.power cpu.clock
#          gpu.temp gpu.hotspot gpu.memtemp gpu.load gpu.power gpu.clock gpu.fan gpu.vram
#          ram.load ram.used   - or any identifier from sensors.txt (tray -> List sensors), e.g. /amdcpu/0/temperature/2
# Modes:   gauge (ring gauge, optional image background), clock, image (still picture), gif (animation), test, off
# Colors:  #RRGGBB
# Themes:  Classic Green, Arctic White, Ice Blue, Ember, Neon, Matrix, Mono, Rainbow, Purple Haze, Gold
#          (theme sets colours/background/ring; any colour key below it overrides the theme)

[general]
update_ms = 1000
jpeg_quality = 90
# Part of the GPU name to prefer (empty = discrete card over the CPU's integrated graphics)
gpu =
motherboard_sensors = false
debug_log = false

# Screen serials are matched to the physical fans. Run 'test' mode once to see which is which.
[screen1]
serial = 2BC93C12681E0DA6
mode = gauge
theme = Arctic White
sensor = cpu.temp
label = CPU
unit = °C
min = 30
max = 90
warn = 75
crit = 85
sensor2 = cpu.load
label2 = load
unit2 = %
rotate = 0
brightness = 80
# image = C:\Pictures\background.jpg   (drawn behind the gauge, dimmed by background_dim %)
background_dim = 55

[screen2]
serial = 7642B713481E0CA6
mode = gauge
theme = Ice Blue
sensor = gpu.temp
label = GPU
unit = °C
min = 25
max = 90
warn = 75
crit = 85
sensor2 = gpu.load
label2 = load
unit2 = %
rotate = 0
brightness = 80

[screen3]
serial = 09C29510681E0DA6
mode = gauge
theme = Purple Haze
sensor = cpu.load
label = CPU LOAD
unit = %
min = 0
max = 100
warn = 80
crit = 95
sensor2 = cpu.power
label2 = power
unit2 = W
rotate = 0
brightness = 80

# Examples:
# [screen3]
# serial = 09C29510681E0DA6
# mode = gif
# image = C:\Pictures\anim.gif
#
# mode = image  + image = C:\Pictures\logo.png
# mode = clock
";
    }
}
