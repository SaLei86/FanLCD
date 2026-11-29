using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>A named look: colours, background, ring width, effects and ring style.</summary>
    public sealed class Theme
    {
        public string Name;
        public Color Accent, Warn, Crit, Text, Track, Bg1, Bg2;
        public float Thickness = 28;
        public bool Glow, Rainbow;
        public int? Segments;          // null (only in old/hand-made files) = leave the screen's ring style alone
        public bool? Ticks, FlatEnds;
        public bool? LinesBold;
        public int? LineSize, TitleSize, ValueSize, UnitSize, NumbersSize, TitleShift, ValueShift, LinesShift; // null = leave as is
        public bool IsBuiltIn;         // one of the shipped themes (possibly with your saved changes)
        public bool IsModified;        // built-in theme with your saved changes
        public int Slot = -1;          // 0-based custom slot, -1 for built-in
        public bool IsUser => Slot >= 0;
        public string BaseName;        // in builtin-*.fanlcdtheme files: which built-in theme this changes
        public Theme Copy() => (Theme)MemberwiseClone();
    }

    /// <summary>
    /// Built-in themes (which you can change and restore) plus custom theme slots.
    /// Files in %ProgramData%\FanLCD\themes: slot1..slotN.fanlcdtheme and builtin-&lt;name&gt;.fanlcdtheme (your changes to a built-in).
    /// </summary>
    public static class Themes
    {
        public const string Extension = ".fanlcdtheme";
        public const int SlotCount = 8;
        static Color C(string hex) => ColorTranslator.FromHtml(hex);

        static readonly List<Theme> Defaults = new List<Theme>
        {
            new Theme { Name = "Classic Green", Accent = C("#3DDC84"), Warn = C("#FFB020"), Crit = C("#FF4040"), Text = C("#FFFFFF"), Track = C("#2A2A2A"), Bg1 = C("#000000"), Bg2 = C("#000000"), Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Arctic White", Accent = C("#EAF2FF"), Warn = C("#FFC857"), Crit = C("#FF5A5F"), Text = C("#FFFFFF"), Track = C("#3A3F47"), Bg1 = C("#232B36"), Bg2 = C("#05070A"), Glow = true, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Arctic Dial", Accent = C("#EAF2FF"), Warn = C("#FFC857"), Crit = C("#FF5A5F"), Text = C("#FFFFFF"), Track = C("#3A3F47"), Bg1 = C("#232B36"), Bg2 = C("#05070A"), Glow = true, Segments = 30, Ticks = true, FlatEnds = false },
            new Theme { Name = "Ice Blue", Accent = C("#4FC3F7"), Warn = C("#FFD166"), Crit = C("#FF4D6D"), Text = C("#E6F7FF"), Track = C("#16293A"), Bg1 = C("#0B2338"), Bg2 = C("#000000"), Glow = true, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Ember", Accent = C("#FF8A3D"), Warn = C("#FF5E3A"), Crit = C("#FF2D55"), Text = C("#FFF1E6"), Track = C("#2E1A12"), Bg1 = C("#2A0E05"), Bg2 = C("#000000"), Glow = true, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Neon", Accent = C("#FF3CAC"), Warn = C("#FFD166"), Crit = C("#FF4D6D"), Text = C("#F5E8FF"), Track = C("#2B1035"), Bg1 = C("#1A0533"), Bg2 = C("#000000"), Glow = true, Thickness = 22, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Matrix", Accent = C("#00FF66"), Warn = C("#C6FF00"), Crit = C("#FF3B30"), Text = C("#B8FFD0"), Track = C("#0B2414"), Bg1 = C("#001A0A"), Bg2 = C("#000000"), Thickness = 18, Segments = 40, Ticks = false, FlatEnds = false },
            new Theme { Name = "Mono", Accent = C("#FFFFFF"), Warn = C("#C8C8C8"), Crit = C("#FFFFFF"), Text = C("#FFFFFF"), Track = C("#303030"), Bg1 = C("#000000"), Bg2 = C("#000000"), Thickness = 14, Segments = 0, Ticks = true, FlatEnds = true },
            new Theme { Name = "Rainbow", Accent = C("#FF0000"), Warn = C("#FFB020"), Crit = C("#FF4040"), Text = C("#FFFFFF"), Track = C("#222222"), Bg1 = C("#111111"), Bg2 = C("#000000"), Rainbow = true, Glow = true, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Purple Haze", Accent = C("#C17BFF"), Warn = C("#FFB020"), Crit = C("#FF4D6D"), Text = C("#F3E8FF"), Track = C("#24163A"), Bg1 = C("#1C0F2E"), Bg2 = C("#000000"), Glow = true, Segments = 0, Ticks = false, FlatEnds = false },
            new Theme { Name = "Gold", Accent = C("#F5C451"), Warn = C("#FF9F1C"), Crit = C("#FF3B30"), Text = C("#FFF8E1"), Track = C("#2B2412"), Bg1 = C("#221A06"), Bg2 = C("#000000"), Thickness = 24, Segments = 24, Ticks = true, FlatEnds = false },
        };

        static readonly Dictionary<string, Theme> _overrides = new Dictionary<string, Theme>(StringComparer.OrdinalIgnoreCase);
        static Theme[] _slots = new Theme[SlotCount];

        /// <summary>Built-in themes as they currently are (with your saved changes, if any).</summary>
        public static List<Theme> BuiltIn => Defaults.Select(d => _overrides.TryGetValue(d.Name, out var o) ? o : Mark(d)).ToList();
        static Theme Mark(Theme d) { d.IsBuiltIn = true; return d; }

        /// <summary>Custom slots; null = empty.</summary>
        public static Theme[] Slots => _slots;
        public static IEnumerable<Theme> User => _slots.Where(t => t != null);
        public static IEnumerable<Theme> All => BuiltIn.Concat(User);

        public static string Folder
        {
            get
            {
                string dir = Path.Combine(Log.DataDirectory, "themes");
                try { Directory.CreateDirectory(dir); } catch { }
                return dir;
            }
        }

        static string SlotPath(int i) => Path.Combine(Folder, $"slot{i + 1}{Extension}");
        static string OverridePath(string name) => Path.Combine(Folder, "builtin-" + Safe(name) + Extension);
        static string Safe(string name)
        {
            var s = new string(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()).Trim();
            return s.Length == 0 ? "theme" : s;
        }

        public static void Reload()
        {
            _overrides.Clear();
            _slots = new Theme[SlotCount];
            var loose = new List<string>();
            try
            {
                foreach (var f in Directory.GetFiles(Folder).OrderBy(x => x))
                {
                    string file = Path.GetFileName(f), ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != Extension && ext != ".fdtheme") continue;
                    try
                    {
                        var t = LoadFile(f);
                        if (file.StartsWith("builtin-", StringComparison.OrdinalIgnoreCase))
                        {
                            var d = Defaults.FirstOrDefault(x => x.Name.Equals(t.BaseName ?? t.Name, StringComparison.OrdinalIgnoreCase));
                            if (d == null) continue;
                            t.Name = d.Name; t.IsBuiltIn = true; t.IsModified = true;
                            if (!t.Segments.HasValue) t.Segments = d.Segments;
                            if (!t.Ticks.HasValue) t.Ticks = d.Ticks;
                            if (!t.FlatEnds.HasValue) t.FlatEnds = d.FlatEnds;
                            _overrides[d.Name] = t;
                        }
                        else if (file.StartsWith("slot", StringComparison.OrdinalIgnoreCase) &&
                                 int.TryParse(Path.GetFileNameWithoutExtension(file).Substring(4), out int n) && n >= 1 && n <= SlotCount && ext == Extension)
                        {
                            t.Slot = n - 1; _slots[n - 1] = t;
                        }
                        else loose.Add(f);
                    }
                    catch (Exception e) { Log.Warn($"Theme {f}: {e.Message}"); }
                }
                // Older themes saved by name (or copied in by hand) move into free slots.
                foreach (var f in loose)
                {
                    int free = Array.IndexOf(_slots, null);
                    if (free < 0) { Log.Warn($"No free theme slot for {f}"); break; }
                    var t = LoadFile(f);
                    t.Name = UniqueName(t.Name, -1);
                    t.Slot = free;
                    SaveFile(t, SlotPath(free));
                    _slots[free] = t;
                    try { File.Delete(f); } catch { }
                }
            }
            catch (Exception e) { Log.Warn("Themes folder: " + e.Message); }
        }

        public static Theme Find(string name) =>
            All.FirstOrDefault(t => string.Equals(t.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

        public static Theme Default(string builtInName) =>
            Defaults.FirstOrDefault(t => t.Name.Equals(builtInName, StringComparison.OrdinalIgnoreCase));

        /// <summary>Name not used by any built-in theme or another slot.</summary>
        public static string UniqueName(string name, int exceptSlot)
        {
            name = string.IsNullOrWhiteSpace(name) ? "My theme" : name.Trim();
            bool Taken(string n) => Defaults.Any(d => d.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) ||
                                    _slots.Any(t => t != null && t.Slot != exceptSlot && t.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
            if (!Taken(name)) return name;
            for (int i = 2; ; i++) if (!Taken($"{name} ({i})")) return $"{name} ({i})";
        }

        public static bool NameTaken(string name, int exceptSlot) => UniqueName(name, exceptSlot) != name.Trim();

        public static void Apply(ScreenSettings s, Theme t)
        {
            if (t == null) return;
            s.Theme = t.Name;
            s.Accent = t.Accent; s.WarnColor = t.Warn; s.CritColor = t.Crit; s.Text = t.Text; s.Track = t.Track;
            s.Bg1 = t.Bg1; s.Bg2 = t.Bg2; s.Thickness = t.Thickness; s.Glow = t.Glow; s.Rainbow = t.Rainbow;
            if (t.Segments.HasValue) s.Segments = t.Segments.Value;
            if (t.Ticks.HasValue) s.Ticks = t.Ticks.Value;
            if (t.FlatEnds.HasValue) s.FlatEnds = t.FlatEnds.Value;
            if (t.LineSize.HasValue) s.LineScale = t.LineSize.Value;
            if (t.LinesBold.HasValue) s.LinesBold = t.LinesBold.Value;
            if (t.TitleSize.HasValue) s.TitleSize = t.TitleSize.Value;
            if (t.ValueSize.HasValue) s.ValueSize = t.ValueSize.Value;
            if (t.UnitSize.HasValue) s.UnitSize = t.UnitSize.Value;
            if (t.NumbersSize.HasValue) s.NumbersSize = t.NumbersSize.Value;
            if (t.TitleShift.HasValue) s.TitleShift = t.TitleShift.Value;
            if (t.ValueShift.HasValue) s.ValueShift = t.ValueShift.Value;
            if (t.LinesShift.HasValue) s.LinesShift = t.LinesShift.Value;
        }

        /// <summary>Makes a theme from a screen's current look.</summary>
        public static Theme FromScreen(string name, ScreenSettings s) => new Theme
        {
            Name = name, Accent = s.Accent, Warn = s.WarnColor, Crit = s.CritColor, Text = s.Text, Track = s.Track,
            Bg1 = s.Bg1, Bg2 = s.Bg2, Thickness = s.Thickness, Glow = s.Glow, Rainbow = s.Rainbow,
            Segments = s.Segments, Ticks = s.Ticks, FlatEnds = s.FlatEnds,
            LineSize = s.LineScale, LinesBold = s.LinesBold, TitleSize = s.TitleSize, ValueSize = s.ValueSize, UnitSize = s.UnitSize, NumbersSize = s.NumbersSize,
            TitleShift = s.TitleShift, ValueShift = s.ValueShift, LinesShift = s.LinesShift,
        };

        // ---- changing themes ----

        /// <summary>Saves a look into a built-in theme (kept as your change, restorable) or a slot.</summary>
        public static Theme SaveInto(Theme target, ScreenSettings look)
        {
            var t = FromScreen(target.Name, look);
            if (target.IsUser) { t.Slot = target.Slot; SaveFile(t, SlotPath(t.Slot)); _slots[t.Slot] = t; return t; }
            t.IsBuiltIn = true; t.IsModified = true;
            SaveFile(t, OverridePath(t.Name), t.Name);
            _overrides[t.Name] = t;
            return t;
        }

        public static Theme SaveSlot(int slot, string name, ScreenSettings look)
        {
            var t = FromScreen(UniqueName(name, slot), look);
            t.Slot = slot;
            SaveFile(t, SlotPath(slot));
            _slots[slot] = t;
            return t;
        }

        public static Theme ImportIntoSlot(int slot, string file)
        {
            var t = LoadFile(file);
            t.Name = UniqueName(t.Name, slot);
            t.Slot = slot; t.IsBuiltIn = false; t.IsModified = false; t.BaseName = null;
            SaveFile(t, SlotPath(slot));
            _slots[slot] = t;
            return t;
        }

        public static void RenameSlot(int slot, string newName)
        {
            var t = _slots[slot];
            if (t == null) return;
            t.Name = newName.Trim();
            SaveFile(t, SlotPath(slot));
        }

        public static void ClearSlot(int slot)
        {
            try { File.Delete(SlotPath(slot)); } catch { }
            _slots[slot] = null;
        }

        /// <summary>Removes your changes to a built-in theme and returns the original.</summary>
        public static Theme RestoreBuiltIn(string name)
        {
            try { File.Delete(OverridePath(name)); } catch { }
            _overrides.Remove(name);
            return BuiltIn.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        // ---- files ----

        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        static string B(bool v) => v ? "true" : "false";

        public static void SaveFile(Theme t, string path, string baseName = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# FanLCD theme. Import it from the settings window (Theme -> Import).");
            sb.AppendLine("[theme]");
            sb.AppendLine($"name = {t.Name}");
            if (baseName != null) sb.AppendLine($"base = {baseName}");
            sb.AppendLine($"accent = {Hex(t.Accent)}");
            sb.AppendLine($"warn = {Hex(t.Warn)}");
            sb.AppendLine($"crit = {Hex(t.Crit)}");
            sb.AppendLine($"text = {Hex(t.Text)}");
            sb.AppendLine($"track = {Hex(t.Track)}");
            sb.AppendLine($"bg1 = {Hex(t.Bg1)}");
            sb.AppendLine($"bg2 = {Hex(t.Bg2)}");
            sb.AppendLine($"thickness = {t.Thickness.ToString("0.##", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"glow = {B(t.Glow)}");
            sb.AppendLine($"rainbow = {B(t.Rainbow)}");
            if (t.Segments.HasValue) sb.AppendLine($"segments = {t.Segments.Value}");
            if (t.Ticks.HasValue) sb.AppendLine($"ticks = {B(t.Ticks.Value)}");
            if (t.FlatEnds.HasValue) sb.AppendLine($"flat_ends = {B(t.FlatEnds.Value)}");
            if (t.LinesBold.HasValue) sb.AppendLine($"lines_bold = {B(t.LinesBold.Value)}");
            void I(string k, int? v) { if (v.HasValue) sb.AppendLine($"{k} = {v.Value}"); }
            I("line_size", t.LineSize); I("title_size", t.TitleSize); I("value_size", t.ValueSize); I("unit_size", t.UnitSize);
            I("numbers_size", t.NumbersSize); I("title_shift", t.TitleShift); I("value_shift", t.ValueShift); I("lines_shift", t.LinesShift);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public static Theme LoadFile(string path)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq > 0) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            if (!d.TryGetValue("name", out var name) || name.Length == 0) name = Path.GetFileNameWithoutExtension(path);
            Color Col(string k, Color def) { try { return d.TryGetValue(k, out var v) && v.Length > 0 ? ColorTranslator.FromHtml(v) : def; } catch { return def; } }
            bool? Bo(string k) => d.TryGetValue(k, out var v) ? (bool?)(v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" || v.Equals("yes", StringComparison.OrdinalIgnoreCase)) : null;
            var t = new Theme
            {
                Name = name,
                Accent = Col("accent", Color.White), Warn = Col("warn", Color.Orange), Crit = Col("crit", Color.Red),
                Text = Col("text", Color.White), Track = Col("track", Color.FromArgb(0x2A, 0x2A, 0x2A)),
                Bg1 = Col("bg1", Color.Black), Bg2 = Col("bg2", Color.Black),
                Glow = Bo("glow") ?? false, Rainbow = Bo("rainbow") ?? false,
                Ticks = Bo("ticks"), FlatEnds = Bo("flat_ends"), LinesBold = Bo("lines_bold"),
                BaseName = d.TryGetValue("base", out var b) && b.Length > 0 ? b : null,
            };
            if (d.TryGetValue("thickness", out var th) && float.TryParse(th, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
                t.Thickness = Math.Max(6, Math.Min(60, f));
            if (d.TryGetValue("segments", out var sg) && int.TryParse(sg, out var n)) t.Segments = Math.Max(0, Math.Min(60, n));
            int? Iv(string k, int lo, int hi) => d.TryGetValue(k, out var v) && int.TryParse(v, out var x) ? (int?)Math.Max(lo, Math.Min(hi, x)) : null;
            t.LineSize = Iv("line_size", 50, 150); t.TitleSize = Iv("title_size", 50, 200); t.ValueSize = Iv("value_size", 50, 200);
            t.UnitSize = Iv("unit_size", 50, 200); t.NumbersSize = Iv("numbers_size", 50, 200);
            t.TitleShift = Iv("title_shift", -80, 80); t.ValueShift = Iv("value_shift", -80, 80); t.LinesShift = Iv("lines_shift", -80, 80);
            return t;
        }

        public static string SafeFileName(string name) => Safe(name) + Extension;
    }
}
