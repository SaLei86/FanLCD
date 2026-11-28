using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using static FanLCD.Native.NativeMethods;

namespace FanLCD.Native
{
    /// <summary>A device interface path plus the PnP instance id it belongs to.</summary>
    public sealed class DevicePathInfo
    {
        public string Path;
        public string InstanceId;

        /// <summary>Last segment of the instance id (the USB serial number for most devices).</summary>
        public string Serial
        {
            get
            {
                if (string.IsNullOrEmpty(InstanceId)) return "";
                int i = InstanceId.LastIndexOf('\\');
                return i >= 0 ? InstanceId.Substring(i + 1) : InstanceId;
            }
        }

        public override string ToString() => $"{InstanceId} -> {Path}";
    }

    /// <summary>Finds WinUSB and HID device paths via SetupAPI.</summary>
    public static class DeviceFinder
    {
        static string VidPid(ushort vid, ushort pid) => $"vid_{vid:x4}&pid_{pid:x4}";

        /// <summary>
        /// Returns openable WinUSB interface paths for the given VID/PID. Uses the
        /// DeviceInterfaceGUIDs registered by the WinUSB driver (MS OS descriptors), and
        /// falls back to the generic USB device interface.
        /// </summary>
        public static List<DevicePathInfo> FindWinUsb(ushort vid, ushort pid)
        {
            string key = VidPid(vid, pid);
            var guids = new HashSet<Guid>();
            var instances = new List<string>();

            // 1) Present USB devices with this VID/PID -> their DeviceInterfaceGUIDs.
            IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, "USB", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (set != IntPtr.Zero && set != new IntPtr(-1))
            {
                try
                {
                    var info = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                    for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
                    {
                        string inst = GetInstanceId(set, ref info);
                        if (inst == null || inst.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        instances.Add(inst);
                        foreach (var g in ReadInterfaceGuids(set, ref info)) guids.Add(g);
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
            }

            var result = new List<DevicePathInfo>();
            foreach (var g in guids)
                result.AddRange(EnumerateInterfaces(g, key));

            if (result.Count == 0)
                result.AddRange(EnumerateInterfaces(GUID_DEVINTERFACE_USB_DEVICE, key));

            // De-duplicate by path.
            return result.GroupBy(r => r.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        /// <summary>All present HID interface paths whose path mentions this VID/PID.</summary>
        public static List<DevicePathInfo> FindHid(ushort vid, ushort pid)
        {
            HidD_GetHidGuid(out Guid hidGuid);
            return EnumerateInterfaces(hidGuid, VidPid(vid, pid));
        }

        /// <summary>Lists every present USB device instance id containing the given VID (diagnostics).</summary>
        public static List<string> ListUsbInstances(params ushort[] vids)
        {
            var list = new List<string>();
            IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, "USB", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
            try
            {
                var info = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
                {
                    string inst = GetInstanceId(set, ref info);
                    if (inst == null) continue;
                    if (vids.Length == 0 || vids.Any(v => inst.IndexOf($"VID_{v:X4}", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        var g = ReadInterfaceGuids(set, ref info);
                        list.Add(g.Count > 0 ? $"{inst}  [{string.Join(", ", g)}]" : inst);
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        static string GetInstanceId(IntPtr set, ref SP_DEVINFO_DATA info)
        {
            var sb = new StringBuilder(512);
            return SetupDiGetDeviceInstanceId(set, ref info, sb, sb.Capacity, out _) ? sb.ToString() : null;
        }

        static List<Guid> ReadInterfaceGuids(IntPtr set, ref SP_DEVINFO_DATA info)
        {
            var list = new List<Guid>();
            IntPtr hKey = SetupDiOpenDevRegKey(set, ref info, DICS_FLAG_GLOBAL, 0, DIREG_DEV, KEY_READ);
            if (hKey == IntPtr.Zero || hKey == new IntPtr(-1)) return list;
            try
            {
                foreach (var name in new[] { "DeviceInterfaceGUIDs", "DeviceInterfaceGUID" })
                {
                    int size = 0;
                    if (RegQueryValueEx(hKey, name, IntPtr.Zero, out _, null, ref size) != 0 || size <= 0) continue;
                    var data = new byte[size];
                    if (RegQueryValueEx(hKey, name, IntPtr.Zero, out _, data, ref size) != 0) continue;
                    string text = Encoding.Unicode.GetString(data, 0, size);
                    foreach (var part in text.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
                        if (Guid.TryParse(part.Trim(), out Guid g)) list.Add(g);
                }
            }
            finally { RegCloseKey(hKey); }
            return list;
        }

        static List<DevicePathInfo> EnumerateInterfaces(Guid guid, string mustContain)
        {
            var list = new List<DevicePathInfo>();
            IntPtr set = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
            try
            {
                var ifData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref ifData); i++)
                {
                    var devInfo = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                    SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out int required, ref devInfo);
                    if (required <= 0) continue;
                    IntPtr detail = Marshal.AllocHGlobal(required);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 on x64, 6 on x86.
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref ifData, detail, required, out _, ref devInfo)) continue;
                        string path = Marshal.PtrToStringUni(detail + 4);
                        if (path == null || path.IndexOf(mustContain, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        list.Add(new DevicePathInfo { Path = path, InstanceId = GetInstanceId(set, ref devInfo) });
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }
    }
}
