using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Finds Corsair power supplies with a USB link (all families) and says how Windows talks to each one:
    /// which driver it uses and, for the serial dongle, which COM port. Read-only: it only looks in the registry.
    /// This is the first step for reading PSUs the built-in library doesn't cover (e.g. the AXi series).
    /// </summary>
    internal static class CorsairPsuProbe
    {
        public sealed class Found
        {
            public string Pid, Family, Models, Driver, Name, ComPort;
            public List<string> Interfaces = new List<string>();   // device interface paths (\\?\USB#...#{guid}), for drivers without a COM port
            public bool Present;
            public bool LibraryReads => Family == "HXi / RMi";
            public override string ToString() =>
                $"{Models} (USB 1B1C:{Pid}, {Family}) · driver: {Driver ?? "none"}" + (ComPort != null ? $" · {ComPort}" : "") + (Present ? "" : " · not connected now");
        }

        // Corsair USB product IDs of PSUs and the PSU link dongle, grouped by how they talk.
        static readonly Dictionary<string, (string family, string models)> Known = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["1C00"] = ("AXi dongle", "AX760i / AX860i / AX1200i (Corsair Link USB dongle)"),
            ["1C02"] = ("AXi dongle", "AX1500i"),
            ["1C03"] = ("HXi / RMi", "HX550i"), ["1C04"] = ("HXi / RMi", "HX650i"), ["1C05"] = ("HXi / RMi", "HX750i"),
            ["1C06"] = ("HXi / RMi", "HX850i"), ["1C07"] = ("HXi / RMi", "HX1000i"), ["1C08"] = ("HXi / RMi", "HX1200i"),
            ["1C09"] = ("HXi / RMi", "RM550i"), ["1C0A"] = ("HXi / RMi", "RM650i"), ["1C0B"] = ("HXi / RMi", "RM750i"),
            ["1C0C"] = ("HXi / RMi", "RM850i"), ["1C0D"] = ("HXi / RMi", "RM1000i"),
            ["1C0E"] = ("newer AXi", "AX850i"), ["1C0F"] = ("newer AXi", "AX1000i"), ["1C10"] = ("newer AXi", "AX1300i"), ["1C11"] = ("newer AXi", "AX1600i"),
            ["1C1E"] = ("HXi / RMi", "HX1000i (2022)"), ["1C1F"] = ("HXi / RMi", "HX1500i"),
        };

        public static List<Found> Scan()
        {
            var list = new List<Found>();
            try
            {
                var live = LiveComPorts();
                using (var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
                {
                    if (usb == null) return list;
                    foreach (var dev in usb.GetSubKeyNames())
                    {
                        if (!dev.StartsWith("VID_1B1C&PID_", StringComparison.OrdinalIgnoreCase)) continue;
                        string pid = dev.Substring(13, 4);
                        if (dev.Length > 17 && dev[17] == '&') continue; // a composite device's interface entry, not the device
                        if (!Known.TryGetValue(pid, out var k)) continue;
                        using (var dk = usb.OpenSubKey(dev))
                            foreach (var inst in dk?.GetSubKeyNames() ?? new string[0])
                                using (var ik = dk.OpenSubKey(inst))
                                {
                                    if (ik == null) continue;
                                    string port = null;
                                    using (var dp = ik.OpenSubKey("Device Parameters")) port = dp?.GetValue("PortName") as string;
                                    var f = new Found
                                    {
                                        Pid = pid.ToUpperInvariant(), Family = k.family, Models = k.models,
                                        Driver = ik.GetValue("Service") as string,
                                        Name = Clean(ik.GetValue("FriendlyName") as string ?? ik.GetValue("DeviceDesc") as string),
                                        ComPort = port,
                                        // "Control" exists only while the device is plugged in and started
                                        Present = port != null ? live.Contains(port) : ik.OpenSubKey("Control") != null,
                                    };
                                    f.Interfaces = InterfacePaths(dev + "#" + inst, out bool linked);
                                    if (linked) f.Present = true;   // an active device interface means it's plugged in
                                    list.Add(f);
                                }
                    }
                }
            }
            catch (Exception e) { Log.Info("Corsair PSU probe: " + e.Message); }
            // present ones first, one line per PID unless several are connected
            return list.OrderByDescending(f => f.Present).GroupBy(f => f.Pid).SelectMany(g => g.Any(f => f.Present) ? g.Where(f => f.Present) : g.Take(1)).ToList();
        }

        /// <summary>Device interface paths registered for a device, e.g. by the SiUSBXpress driver; linked = currently active.</summary>
        static List<string> InterfacePaths(string devInst, out bool linked)
        {
            linked = false;
            var paths = new List<string>();
            try
            {
                using (var dc = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceClasses"))
                    foreach (var guid in dc?.GetSubKeyNames() ?? new string[0])
                        using (var gk = dc.OpenSubKey(guid))
                            foreach (var name in gk?.GetSubKeyNames() ?? new string[0])
                            {
                                // "##?#USB#VID_1B1C&PID_1C00#<instance>#{guid}"
                                if (name.IndexOf("USB#" + devInst, StringComparison.OrdinalIgnoreCase) < 0) continue;
                                bool on = false;
                                using (var ctl = gk.OpenSubKey(name + @"\#\Control")) on = ctl?.GetValue("Linked") is int l && l != 0;
                                if (on) linked = true;
                                paths.Add((on ? "" : "(inactive) ") + @"\\?\" + name.Substring(4));
                            }
            }
            catch { }
            return paths;
        }

        static HashSet<string> LiveComPorts()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM"))
                    foreach (var n in k?.GetValueNames() ?? new string[0])
                        if (k.GetValue(n) is string p) set.Add(p);
            }
            catch { }
            return set;
        }

        // "@oem12.inf,%dev%;Corsair Link USB Dongle" -> "Corsair Link USB Dongle"
        static string Clean(string s) => s == null ? null : (s.LastIndexOf(';') is int i && i >= 0 ? s.Substring(i + 1) : s);

        public static void LogAll()
        {
            var all = Scan();
            if (all.Count == 0) { Log.Info("Corsair PSU probe: no Corsair PSU with a USB link found"); return; }
            foreach (var f in all)
            {
                Log.Info($"Corsair PSU probe: {f} · name: {f.Name}");
                foreach (var i in f.Interfaces) Log.Info($"Corsair PSU probe:   interface {i}");
            }
        }
    }
}
