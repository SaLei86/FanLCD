using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LibreHardwareMonitor.Hardware;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Reads CPU / GPU / RAM sensors with LibreHardwareMonitor (the library FanControl uses).
    /// Sensors are referenced by friendly aliases (cpu.temp, gpu.load ...) or by raw
    /// LHM identifiers such as "/amdcpu/0/temperature/2" (see --list-sensors).
    /// </summary>
    public enum SensorSource { Auto, Lhm, HwInfo }

    public sealed class SensorHub : IDisposable
    {
        readonly Computer _computer;          // null when source = HwInfo only
        readonly HwInfoReader _hw;            // null when source = Lhm only
        public readonly SensorSource Source;
        readonly Dictionary<string, (int index, double scale)> _hwResolved = new Dictionary<string, (int, double)>(StringComparer.OrdinalIgnoreCase);
        int _hwGeneration = -1;
        readonly object _sync = new object();
        readonly string _gpuHint;
        readonly Dictionary<string, ISensor> _resolved = new Dictionary<string, ISensor>(StringComparer.OrdinalIgnoreCase);
        DateTime _lastUpdate = DateTime.MinValue;

        public static readonly string[] Aliases =
        {
            "cpu.temp", "cpu.ccd1", "cpu.ccd2", "cpu.load", "cpu.power", "cpu.clock",
            "gpu.temp", "gpu.hotspot", "gpu.memtemp", "gpu.load", "gpu.power", "gpu.clock", "gpu.fan", "gpu.vram",
            "ram.load", "ram.used", "mb.vrm", "psu.power", "psu.in", "psu.eff"
        };

        /// <summary>What each shortcut means, for the sensor pickers.</summary>
        public static readonly Dictionary<string, string> AliasText = new Dictionary<string, string>
        {
            ["cpu.temp"] = "CPU temperature", ["cpu.ccd1"] = "CPU CCD1 temperature", ["cpu.ccd2"] = "CPU CCD2 temperature",
            ["cpu.load"] = "CPU load %", ["cpu.power"] = "CPU power W", ["cpu.clock"] = "CPU clock MHz",
            ["gpu.temp"] = "GPU temperature", ["gpu.hotspot"] = "GPU hotspot temperature", ["gpu.memtemp"] = "GPU memory temperature",
            ["gpu.load"] = "GPU load %", ["gpu.power"] = "GPU power W", ["gpu.clock"] = "GPU clock MHz", ["gpu.fan"] = "GPU fan RPM",
            ["gpu.vram"] = "GPU memory used", ["ram.load"] = "RAM load %", ["ram.used"] = "RAM used",
            ["mb.vrm"] = "motherboard VRM temperature", ["psu.power"] = "PSU power out W", ["psu.in"] = "PSU power in W", ["psu.eff"] = "PSU efficiency %",
        };

        /// <summary>What the built-in library found, per group, e.g. "CPU: AMD Ryzen 9 7950X3D · PSU: none found".</summary>
        public string LibraryFound()
        {
            if (_computer == null) return null;
            lock (_sync)
            {
                string Names(params HardwareType[] t)
                {
                    var n = _computer.Hardware.Where(h => t.Contains(h.HardwareType)).Select(h => h.Name).Distinct().ToList();
                    return n.Count == 0 ? "none found" : string.Join(", ", n);
                }
                var parts = new List<string>();
                if (_computer.IsCpuEnabled) parts.Add("CPU: " + Names(HardwareType.Cpu));
                if (_computer.IsGpuEnabled) parts.Add("GPU: " + Names(HardwareType.GpuAmd, HardwareType.GpuNvidia, HardwareType.GpuIntel));
                if (_computer.IsMotherboardEnabled) parts.Add("Motherboard: " + Names(HardwareType.Motherboard));
                if (_computer.IsStorageEnabled) parts.Add("Drives: " + _computer.Hardware.Count(h => h.HardwareType == HardwareType.Storage));
                if (_computer.IsPsuEnabled)
                {
                    string psu = Names(HardwareType.Psu);
                    if (_clink != null) psu = (psu == "none found" ? "" : psu + ", ") + (_clink.Model ?? "Corsair Link dongle") + (_clink.Status == "connected" ? "" : $" ({_clink.Status})");
                    parts.Add("PSU: " + psu);
                }
                if (_computer.IsControllerEnabled) parts.Add("Controllers: " + Names(HardwareType.Cooler, HardwareType.EmbeddedController));
                return string.Join("  ·  ", parts);
            }
        }

        public string HwInfoState => _hw == null ? "off" : _hw.State;

        readonly bool _preferLibrary;
        readonly CorsairLinkPsu _clink;

        public SensorHub(AppSettings s)
        {
            _gpuHint = s.GpuHint;
            Source = s.Source;
            _preferLibrary = s.UseHwInfo && s.UseLibrary && s.PreferLibrary;
            if (s.UseHwInfo) _hw = new HwInfoReader();
            if (s.UseLibrary)
            {
                _computer = new Computer
                {
                    IsCpuEnabled = s.LibCpu,
                    IsGpuEnabled = s.LibGpu,
                    IsMemoryEnabled = s.LibMemory,
                    IsMotherboardEnabled = s.Motherboard,
                    IsStorageEnabled = s.LibStorage,
                    IsPsuEnabled = s.LibPsu,
                    IsControllerEnabled = s.LibControllers,
                };
                _computer.Open();
                if (s.LibPsu) _clink = CorsairLinkPsu.TryOpen();   // Corsair AXi PSUs on the Corsair Link dongle
                Log.Info("Built-in library groups: " + string.Join(", ", new[] {
                    s.LibCpu ? "CPU" : null, s.LibGpu ? "GPU" : null, s.LibMemory ? "memory" : null, s.Motherboard ? "motherboard" : null,
                    s.LibStorage ? "storage" : null, s.LibPsu ? "PSU" : null, s.LibControllers ? "controllers" : null }.Where(x => x != null)));
            }
            Update(true);
            Log.Info($"Sensor sources: {(_hw != null ? "HWiNFO" : "")}{(_hw != null && _computer != null ? " + " : "")}{(_computer != null ? "built-in library" : "")}{(_preferLibrary ? " (library first)" : "")}; HWiNFO {HwInfoState}");
            foreach (var a in Aliases) Log.Info($"Sensor {a,-12} -> {Describe(a)}");
        }

        static string Fmt(float? v) => v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) : "-";

        IEnumerable<IHardware> AllHardware()
        {
            if (_computer == null) yield break;
            foreach (var h in _computer.Hardware)
            {
                yield return h;
                foreach (var sub in h.SubHardware) yield return sub;
            }
        }

        public void Update(bool force = false)
        {
            lock (_sync)
            {
                if (!force && DateTime.UtcNow - _lastUpdate < TimeSpan.FromMilliseconds(200)) return;
                try { _hw?.Update(); } catch (Exception e) { Log.Debug("HWiNFO update: " + e.Message); }
                if (_computer != null)
                foreach (var h in _computer.Hardware)
                {
                    try
                    {
                        h.Update();
                        foreach (var sub in h.SubHardware) sub.Update();
                    }
                    catch (Exception e) { Log.Debug($"Update {h.Name}: {e.Message}"); }
                }
                _lastUpdate = DateTime.UtcNow;
            }
        }

        public float? Value(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            key = key.Trim();
            lock (_sync)
            {
                bool isHw = key.StartsWith("hwinfo:", StringComparison.OrdinalIgnoreCase);
                bool isLhm = key.StartsWith("/");
                // Explicit keys go to their source; aliases try both, in the chosen order.
                if (isHw) return HwValue(key);
                if (isLhm) return LibValue(key);
                if (_preferLibrary) return LibValue(key) ?? HwValue(key);
                return HwValue(key) ?? LibValue(key);
            }
        }

        float? HwValue(string key)
        {
            if (_hw == null) return null;
            var r = HwLookup(key, out double scale);
            return r == null ? (float?)null : (float)(r.Value * scale);
        }

        float? LibValue(string key)
        {
            if (_computer == null) return null;
            if (ClinkKey(key) is string cid) return _clink?.Get(cid);
            var s = LibSensor(key);
            if (s?.Value == null) return null;
            // Newer library versions report memory sizes in bytes: show those as GB.
            if (s.SensorType == SensorType.Data && s.Value > 1e5f) return s.Value / 1e9f;
            return s.Value;
        }

        ISensor LibSensor(string key)
        {
            if (!_resolved.TryGetValue(key, out var s) || s == null)
            {
                s = Resolve(key);
                _resolved[key] = s;
            }
            return s;
        }

        /// <summary>Unit of a reading, from whichever source supplies it ("°C", "%", "W", "RPM"…), or null if unknown.</summary>
        public string Unit(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            key = key.Trim();
            lock (_sync)
            {
                bool isHw = key.StartsWith("hwinfo:", StringComparison.OrdinalIgnoreCase), isLhm = key.StartsWith("/");
                string Hw()
                {
                    if (_hw == null || isLhm) return null;
                    var rd = HwLookup(key, out double scale);
                    return rd == null ? null : scale != 1 ? "GB" : rd.Unit;
                }
                string Lib()
                {
                    if (_computer == null || isHw) return null;
                    if (ClinkKey(key) is string cid)
                        return _clink == null ? null : CorsairLinkPsu.Sensors.FirstOrDefault(x => x.id == cid).unit;
                    var sn = LibSensor(key);
                    if (sn == null) return null;
                    switch (sn.SensorType)
                    {
                        case SensorType.Temperature: return "°C";
                        case SensorType.Load: case SensorType.Control: case SensorType.Level: case SensorType.Humidity: return "%";
                        case SensorType.Power: return "W";
                        case SensorType.Voltage: return "V";
                        case SensorType.Current: return "A";
                        case SensorType.Clock: return "MHz";
                        case SensorType.Frequency: return "Hz";
                        case SensorType.Fan: return "RPM";
                        case SensorType.Flow: return "L/h";
                        case SensorType.Data: return "GB";
                        case SensorType.Throughput: return "B/s";
                        case SensorType.Noise: return "dBA";
                        default: return null;
                    }
                }
                // same source order as Value()
                if (isHw) return Hw();
                if (isLhm) return Lib();
                bool libFirst = _preferLibrary;
                if (libFirst) return LibValue(key) != null ? Lib() : Hw();
                return HwValue(key) != null ? Hw() : Lib();
            }
        }

        // ---------------- HWiNFO ----------------

        HwReading HwLookup(string key, out double scale)
        {
            scale = 1;
            if (_hw == null || !_hw.Available) return null;
            if (_hwGeneration != _hw.Generation) { _hwResolved.Clear(); _hwGeneration = _hw.Generation; }
            if (!_hwResolved.TryGetValue(key, out var hit))
            {
                hit = HwResolve(key);
                _hwResolved[key] = hit;
            }
            if (hit.index < 0 || hit.index >= _hw.Readings.Count) return null;
            scale = hit.scale;
            return _hw.Readings[hit.index];
        }

        (int, double) HwResolve(string key)
        {
            var rs = _hw.Readings;
            if (key.StartsWith("hwinfo:", StringComparison.OrdinalIgnoreCase))
            {
                string body = key.Substring(7);
                int bar = body.LastIndexOf('|');
                string sensor = bar >= 0 ? body.Substring(0, bar) : "";
                string label = bar >= 0 ? body.Substring(bar + 1) : body;
                int i = rs.FindIndex(r => r.Label.Equals(label, StringComparison.OrdinalIgnoreCase) &&
                                          (sensor == "" || r.Sensor.Equals(sensor, StringComparison.OrdinalIgnoreCase)));
                if (i < 0) // renamed in HWiNFO?
                    i = rs.FindIndex(r => r.UserLabel.Equals(label, StringComparison.OrdinalIgnoreCase) &&
                                          (sensor == "" || r.Sensor.Equals(sensor, StringComparison.OrdinalIgnoreCase)));
                return (i, 1);
            }

            Func<HwReading, bool> cpu = r => r.Sensor.StartsWith("CPU [", StringComparison.OrdinalIgnoreCase);
            string gpuName = HwPreferredGpu();
            Func<HwReading, bool> gpu = r => gpuName != null && r.Sensor == gpuName;
            Func<HwReading, bool> any = r => true;
            Func<HwReading, bool> psu = r => r.Sensor.IndexOf("Corsair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             r.Sensor.IndexOf("PSU", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             r.Sensor.IndexOf("AX1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             r.Sensor.IndexOf("HX1", StringComparison.OrdinalIgnoreCase) >= 0;
            switch (key.ToLowerInvariant())
            {
                case "cpu.temp": return (HwFind(cpu, 1, "CPU (Tctl/Tdie)", "CPU Package", "CPU (Tctl)", "Core Max", "CPU"), 1);
                case "cpu.ccd1": return (HwFind(cpu, 1, "CPU CCD1 (Tdie)", "CCD1"), 1);
                case "cpu.ccd2": return (HwFind(cpu, 1, "CPU CCD2 (Tdie)", "CCD2"), 1);
                case "cpu.load": return (HwFind(cpu, 7, "Total CPU Usage", "Total CPU Utility"), 1);
                case "cpu.power": return (HwFind(cpu, 5, "CPU Package Power", "CPU PPT", "Package Power"), 1);
                case "cpu.clock": return (HwFind(cpu, 6, "Core Clocks (avg)", "Average Effective Clock", "Core 0 Clock"), 1);
                case "gpu.temp": return (HwFind(gpu, 1, "GPU Temperature", "GPU Edge Temperature"), 1);
                case "gpu.hotspot": return (HwFind(gpu, 1, "GPU Hot Spot Temperature", "GPU Hotspot Temperature", "Hot Spot"), 1);
                case "gpu.memtemp": return (HwFind(gpu, 1, "GPU Memory Junction Temperature", "GPU Memory Temperature", "Memory"), 1);
                case "gpu.load": return (HwFind(gpu, 7, "GPU Utilization", "GPU D3D Usage", "GPU Core Load"), 1);
                case "gpu.power": return (HwFind(gpu, 5, "Total Board Power", "GPU ASIC Power", "GPU Power", "GPU PPT", "GPU Core Power"), 1);
                case "gpu.clock": return (HwFind(gpu, 6, "GPU Clock", "GPU Core Clock", "GPU Effective Clock"), 1);
                case "gpu.fan": return (HwFind(gpu, 3, "GPU Fan", "GPU Fan1", "Fan"), 1);
                case "gpu.vram": return MbToGb(HwFind(gpu, 8, "GPU Memory Allocated", "GPU D3D Memory Dedicated", "GPU Memory Usage", "Dedicated"));
                case "ram.load": return (HwFind(any, 7, "Physical Memory Load", "Memory Load"), 1);
                case "ram.used": return MbToGb(HwFind(any, 8, "Physical Memory Used", "Memory Used"));
                case "psu.power": return (First(HwFind(psu, 5, "PSU Power Out", "Total Power Output", "Power Out", "Output Power", "Total Power"),
                                                HwFind(any, 5, "PSU Power Out", "PSU Output Power", "Total Power Output")), 1);
                case "psu.in": return (First(HwFind(psu, 5, "PSU Power In", "Power In", "Input Power", "Power Input"),
                                             HwFind(any, 5, "PSU Power In", "PSU Input Power")), 1);
                case "psu.eff": return (First(HwFind(psu, 7, "PSU Efficiency", "Efficiency"), HwFind(psu, 8, "PSU Efficiency", "Efficiency"),
                                              HwFind(any, 7, "PSU Efficiency"), HwFind(any, 8, "PSU Efficiency")), 1);
                case "mb.vrm": return (HwFind(any, 1, "MOS", "VRM MOS", "VRM", "VR MOS", "CPU VRM"), 1);
                default: return (-1, 1);
            }
        }

        static int First(params int[] found)
        {
            foreach (var i in found) if (i >= 0) return i;
            return -1;
        }

        (int, double) MbToGb(int i)
        {
            if (i < 0) return (i, 1);
            return (i, _hw.Readings[i].Unit.Equals("MB", StringComparison.OrdinalIgnoreCase) ? 1.0 / 1024 : 1);
        }

        int HwFind(Func<HwReading, bool> where, int type, params string[] labels)
        {
            var rs = _hw.Readings;
            foreach (var l in labels)
            {
                int i = rs.FindIndex(r => (type == 8 || r.Type == type) && where(r) && r.Label.Equals(l, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) return i;
            }
            foreach (var l in labels)
            {
                int i = rs.FindIndex(r => (type == 8 || r.Type == type) && where(r) && r.Label.IndexOf(l, StringComparison.OrdinalIgnoreCase) >= 0);
                if (i >= 0) return i;
            }
            return -1;
        }

        string HwPreferredGpu()
        {
            var gpus = _hw.Readings.Select(r => r.Sensor)
                          .Where(n => n.StartsWith("GPU [", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            if (gpus.Count == 0) return null;
            if (!string.IsNullOrEmpty(_gpuHint))
            {
                var h = gpus.FirstOrDefault(g => g.IndexOf(_gpuHint, StringComparison.OrdinalIgnoreCase) >= 0);
                if (h != null) return h;
            }
            // Skip the CPU's integrated "Radeon(TM) Graphics" and pick the card with the most readings.
            return gpus.OrderBy(g => g.IndexOf("(TM) Graphics", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0)
                       .ThenByDescending(g => _hw.Readings.Count(r => r.Sensor == g)).First();
        }

        static string Fmt(double v, string unit) => v.ToString("0.0", CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(unit) ? "" : " " + unit);

        IEnumerable<IHardware> Gpus()
        {
            if (_computer == null) return Enumerable.Empty<IHardware>();
            var gpus = _computer.Hardware.Where(h =>
                h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuIntel).ToList();
            if (!string.IsNullOrEmpty(_gpuHint))
                return gpus.OrderByDescending(g => g.Name.IndexOf(_gpuHint, StringComparison.OrdinalIgnoreCase) >= 0);
            // Prefer a discrete card over the CPU's integrated "Radeon(TM) Graphics".
            return gpus.OrderBy(g => g.Name.IndexOf("(TM) Graphics", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     g.Name.EndsWith(" Graphics", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
        }

        ISensor Find(IEnumerable<IHardware> hw, SensorType type, params string[] names)
        {
            var sensors = hw.SelectMany(h => h.Sensors.Concat(h.SubHardware.SelectMany(s => s.Sensors)))
                            .Where(s => s.SensorType == type).ToList();
            foreach (var n in names)
            {
                var s = sensors.FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase));
                if (s != null) return s;
            }
            foreach (var n in names)
            {
                var s = sensors.FirstOrDefault(x => x.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                if (s != null) return s;
            }
            return null;
        }

        ISensor Resolve(string key)
        {
            if (key.StartsWith("/"))
                return AllHardware().SelectMany(h => h.Sensors).FirstOrDefault(s => s.Identifier.ToString() == key);

            if (_computer == null) return null;
            var cpu = _computer.Hardware.Where(h => h.HardwareType == HardwareType.Cpu).ToList();
            var gpu = Gpus().Take(1).ToList();
            var mem = _computer.Hardware.Where(h => h.HardwareType == HardwareType.Memory)
                               .OrderBy(h => h.Name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0).Take(1).ToList();
            switch (key.ToLowerInvariant())
            {
                case "cpu.temp": return Find(cpu, SensorType.Temperature, "Core (Tctl/Tdie)", "CPU Package", "Core Max", "Tctl", "Package");
                case "cpu.ccd1": return Find(cpu, SensorType.Temperature, "CCD1 (Tdie)", "CCD1");
                case "cpu.ccd2": return Find(cpu, SensorType.Temperature, "CCD2 (Tdie)", "CCD2");
                case "cpu.load": return Find(cpu, SensorType.Load, "CPU Total");
                case "cpu.power": return Find(cpu, SensorType.Power, "Package", "CPU Package");
                case "cpu.clock": return Find(cpu, SensorType.Clock, "Cores (Average)", "Core #1");
                case "gpu.temp": return Find(gpu, SensorType.Temperature, "GPU Core");
                case "gpu.hotspot": return Find(gpu, SensorType.Temperature, "GPU Hot Spot", "Hot Spot");
                case "gpu.memtemp": return Find(gpu, SensorType.Temperature, "GPU Memory", "Memory Junction");
                case "gpu.load": return Find(gpu, SensorType.Load, "GPU Core");
                case "gpu.power": return Find(gpu, SensorType.Power, "GPU Package", "GPU Power", "GPU Core");
                case "gpu.clock": return Find(gpu, SensorType.Clock, "GPU Core");
                case "gpu.fan": return Find(gpu, SensorType.Fan, "GPU Fan", "Fan");
                case "gpu.vram": return Find(gpu, SensorType.Data, "GPU Memory Used", "D3D Dedicated Memory Used");
                case "ram.load": return Find(mem, SensorType.Load, "Memory");
                case "ram.used": return Find(mem, SensorType.Data, "Memory Used", "Used Memory");
                case "mb.vrm": return Find(AllHardware().Where(h => h.HardwareType == HardwareType.Motherboard || h.HardwareType == HardwareType.SuperIO), SensorType.Temperature, "VRM MOS", "MOS", "VRM");
                case "psu.power": return Find(_computer.Hardware.Where(h => h.HardwareType == HardwareType.Psu), SensorType.Power, "Total Output", "Power Out", "Total");
                case "psu.in": return Find(_computer.Hardware.Where(h => h.HardwareType == HardwareType.Psu), SensorType.Power, "Power In", "Input", "Total Input");
                default: return null;
            }
        }

        /// <summary>Corsair Link PSU reading for "/corsairlink/&lt;id&gt;" and the psu.* shortcuts, else null.</summary>
        string ClinkKey(string key)
        {
            if (key.StartsWith("/corsairlink/", StringComparison.OrdinalIgnoreCase)) return key.Substring(13);
            if (_clink == null) return null;
            switch (key.ToLowerInvariant())
            {
                case "psu.in": return "power-in";
                case "psu.power": return "power-out";
                case "psu.eff": return "efficiency";
                default: return null;
            }
        }

        /// <summary>All sensors as (identifier, readable label) for pickers. HWiNFO first.</summary>
        public List<(string id, string label)> ListAll()
        {
            lock (_sync)
            {
                var list = new List<(string, string)>();
                if (_hw != null)
                    foreach (var r in _hw.Readings)
                        list.Add((r.Key, $"HWiNFO / {r.Sensor} / {r.UserLabel} = {Fmt(r.Value, r.Unit)}"));
                foreach (var h in AllHardware())
                    foreach (var s in h.Sensors.OrderBy(x => x.SensorType).ThenBy(x => x.Index))
                        list.Add((s.Identifier.ToString(), $"Built-in / {h.Name} / {s.SensorType} / {s.Name} = {Fmt(s.Value)}"));
                if (_clink != null)
                    foreach (var c in CorsairLinkPsu.Sensors)
                        list.Add(("/corsairlink/" + c.id, $"Built-in / {_clink.Model ?? "Corsair PSU (connecting…)"} / {c.label} = {Fmt(_clink.Get(c.id))} {c.unit}"));
                return list;
            }
        }

        public string Describe(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "not set";
            key = key.Trim();
            lock (_sync)
            {
                bool isLhm = key.StartsWith("/"), isHw = key.StartsWith("hwinfo:", StringComparison.OrdinalIgnoreCase);
                string Hw()
                {
                    if (_hw == null || isLhm) return null;
                    var r = HwLookup(key, out double scale);
                    return r == null ? null : $"HWiNFO: {r.Sensor} / {r.UserLabel} = {Fmt(r.Value * scale, scale != 1 ? "GB" : r.Unit)}";
                }
                string Lib()
                {
                    if (_computer == null || isHw) return null;
                    if (ClinkKey(key) is string cid)
                        return _clink == null ? null : $"Built-in: {_clink.Model ?? "Corsair PSU"} / {cid} = {Fmt(_clink.Get(cid))}" + (_clink.Status == "connected" ? "" : $" ({_clink.Status})");
                    var s = Resolve(key);
                    return s == null ? null : $"Built-in: {s.Hardware.Name} / {s.Name} = {Fmt(s.Value)}";
                }
                var found = _preferLibrary ? (Lib() ?? Hw()) : (Hw() ?? Lib());
                if (found != null) return found;
                if (isHw && _hw == null) return "HWiNFO is switched off in App settings → Sensors";
                if (isLhm && _computer == null) return "the built-in library is switched off in App settings → Sensors";
                return _hw != null ? $"not found (HWiNFO: {HwInfoState})" : "not found";
            }
        }

        /// <summary>Text listing of every sensor (for picking identifiers).</summary>
        public string Dump()
        {
            Update(true);
            var sb = new StringBuilder();
            sb.AppendLine($"Sensor sources: HWiNFO {(_hw != null ? "on" : "off")}, built-in library {(_computer != null ? "on" : "off")}{(_preferLibrary ? ", library first" : "")}   (App settings → Sensors)");
            sb.AppendLine($"HWiNFO: {HwInfoState}");
            sb.AppendLine();
            sb.AppendLine("Aliases:");
            foreach (var a in Aliases) sb.AppendLine($"  {a,-12} -> {Describe(a)}");
            lock (_sync)
            {
                if (_hw != null && _hw.Available)
                {
                    sb.AppendLine();
                    sb.AppendLine("HWiNFO readings (use the hwinfo:... key as sensor = in the settings):");
                    foreach (var g in _hw.Readings.GroupBy(r => r.Sensor))
                    {
                        sb.AppendLine(g.Key);
                        foreach (var r in g)
                            sb.AppendLine($"  {HwReading.TypeName(r.Type),-12} {r.UserLabel,-40} {Fmt(r.Value, r.Unit),14}  [{r.Key}]");
                    }
                }
                if (_computer != null)
                {
                    sb.AppendLine();
                    sb.AppendLine("LibreHardwareMonitor sensors (use the [identifier] as sensor = /... in the settings):");
                    foreach (var h in AllHardware())
                    {
                        sb.AppendLine($"{h.Name} ({h.HardwareType})");
                        foreach (var s in h.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
                            sb.AppendLine($"  {s.SensorType,-12} {s.Name,-32} {Fmt(s.Value),8}  [{s.Identifier}]");
                    }
                }
            }
            return sb.ToString();
        }

        public void Dispose()
        {
            try { _clink?.Dispose(); } catch { }
            try { _computer?.Close(); } catch { }
            try { _hw?.Dispose(); } catch { }
        }
    }
}
