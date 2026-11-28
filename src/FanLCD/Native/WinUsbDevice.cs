using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static FanLCD.Native.NativeMethods;

namespace FanLCD.Native
{
    public class UsbException : Exception
    {
        public int Win32Error { get; }
        public UsbException(string message, int win32Error)
            : base($"{message} (Win32 error {win32Error}: {new Win32Exception(win32Error).Message})")
        {
            Win32Error = win32Error;
        }

        public bool IsTimeout => Win32Error == ERROR_SEM_TIMEOUT;
        public bool IsBusy => Win32Error == ERROR_ACCESS_DENIED || Win32Error == ERROR_SHARING_VIOLATION;
        public bool IsGone => Win32Error == ERROR_DEVICE_NOT_CONNECTED || Win32Error == ERROR_FILE_NOT_FOUND
                              || Win32Error == ERROR_GEN_FAILURE || Win32Error == ERROR_BAD_COMMAND;
    }

    /// <summary>
    /// Minimal WinUSB bulk/interrupt transport (EP 0x01 out / EP 0x81 in by default),
    /// the Windows counterpart of the rusb transport used by lian-li-linux.
    /// </summary>
    public sealed class WinUsbDevice : IDisposable
    {
        readonly object _io = new object();
        SafeFileHandle _file;
        IntPtr _usb;
        readonly Dictionary<byte, uint> _timeouts = new Dictionary<byte, uint>();

        public string Path { get; }
        public string InstanceId { get; }
        public byte EpOut { get; private set; } = 0x01;
        public byte EpIn { get; private set; } = 0x81;
        public ushort MaxPacketIn { get; private set; } = 64;
        public ushort MaxPacketOut { get; private set; } = 64;
        public string PipeSummary { get; private set; } = "";

        WinUsbDevice(DevicePathInfo info)
        {
            Path = info.Path;
            InstanceId = info.InstanceId;
        }

        /// <summary>Opens the first matching device for any of the given VID/PID pairs.</summary>
        public static WinUsbDevice OpenFirst(IEnumerable<(ushort vid, ushort pid)> ids, string serial = null)
        {
            UsbException last = null;
            foreach (var (vid, pid) in ids)
            {
                foreach (var info in DeviceFinder.FindWinUsb(vid, pid))
                {
                    if (serial != null && !string.Equals(info.Serial, serial, StringComparison.OrdinalIgnoreCase)) continue;
                    try { return Open(info); }
                    catch (UsbException e) { last = e; }
                }
            }
            if (last != null) throw last;
            return null;
        }

        public static WinUsbDevice Open(DevicePathInfo info)
        {
            var dev = new WinUsbDevice(info);
            dev._file = CreateFile(info.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (dev._file.IsInvalid)
            {
                int err = Marshal.GetLastWin32Error();
                dev._file.Dispose();
                throw new UsbException($"Cannot open {info.InstanceId}", err);
            }
            if (!WinUsb_Initialize(dev._file, out dev._usb))
            {
                int err = Marshal.GetLastWin32Error();
                dev._file.Dispose();
                throw new UsbException($"WinUsb_Initialize failed for {info.InstanceId}", err);
            }
            dev.DiscoverPipes();
            return dev;
        }

        void DiscoverPipes()
        {
            if (!WinUsb_QueryInterfaceSettings(_usb, 0, out var iface)) return;
            byte? firstIn = null, firstOut = null;
            bool hasDefaultIn = false, hasDefaultOut = false;
            var parts = new List<string>();
            for (byte i = 0; i < iface.bNumEndpoints; i++)
            {
                if (!WinUsb_QueryPipe(_usb, 0, i, out var pipe)) continue;
                parts.Add($"0x{pipe.PipeId:X2}/{pipe.PipeType}/{pipe.MaximumPacketSize}");
                bool isIn = (pipe.PipeId & 0x80) != 0;
                if (isIn)
                {
                    if (firstIn == null) firstIn = pipe.PipeId;
                    if (pipe.PipeId == 0x81) { hasDefaultIn = true; MaxPacketIn = pipe.MaximumPacketSize; }
                }
                else
                {
                    if (firstOut == null) firstOut = pipe.PipeId;
                    if (pipe.PipeId == 0x01) { hasDefaultOut = true; MaxPacketOut = pipe.MaximumPacketSize; }
                }
            }
            if (!hasDefaultIn && firstIn.HasValue) EpIn = firstIn.Value;
            if (!hasDefaultOut && firstOut.HasValue) EpOut = firstOut.Value;
            PipeSummary = string.Join(", ", parts);
        }

        void SetTimeout(byte pipe, int ms)
        {
            uint value = (uint)Math.Max(1, ms);
            if (_timeouts.TryGetValue(pipe, out uint cur) && cur == value) return;
            if (WinUsb_SetPipePolicy(_usb, pipe, PIPE_TRANSFER_TIMEOUT, 4, ref value))
                _timeouts[pipe] = value;
        }

        public int Write(byte[] data, int timeoutMs = 5000)
        {
            lock (_io)
            {
                EnsureOpen();
                SetTimeout(EpOut, timeoutMs);
                if (!WinUsb_WritePipe(_usb, EpOut, data, (uint)data.Length, out uint written, IntPtr.Zero))
                    throw new UsbException("USB write failed", Marshal.GetLastWin32Error());
                return (int)written;
            }
        }

        /// <summary>Reads one transfer. Returns 0 on timeout.</summary>
        public int Read(byte[] buffer, int timeoutMs)
        {
            lock (_io)
            {
                EnsureOpen();
                SetTimeout(EpIn, timeoutMs);
                if (WinUsb_ReadPipe(_usb, EpIn, buffer, (uint)buffer.Length, out uint read, IntPtr.Zero))
                    return (int)read;
                int err = Marshal.GetLastWin32Error();
                if (err == ERROR_SEM_TIMEOUT) return 0;
                throw new UsbException("USB read failed", err);
            }
        }

        /// <summary>Discards anything waiting on the IN pipe.</summary>
        public void Flush()
        {
            var buf = new byte[Math.Max((int)MaxPacketIn, 64) * 8];
            for (int i = 0; i < 64; i++)
            {
                try { if (Read(buf, 5) <= 0) break; }
                catch (UsbException) { break; }
            }
        }

        /// <summary>
        /// Reads 64-byte chunks until the device goes quiet (WinUsb "ReadAll" semantics):
        /// waits <paramref name="firstTimeoutMs"/> for the first chunk, then
        /// <paramref name="chunkTimeoutMs"/> for each following one.
        /// </summary>
        public int ReadUntilSilence(byte[] buffer, int firstTimeoutMs, int chunkTimeoutMs)
        {
            int total = 0;
            int timeout = firstTimeoutMs;
            var chunk = new byte[64];
            while (total < buffer.Length)
            {
                int n = Read(chunk, timeout);
                if (n <= 0) break;
                n = Math.Min(n, buffer.Length - total);
                Buffer.BlockCopy(chunk, 0, buffer, total, n);
                total += n;
                timeout = chunkTimeoutMs;
            }
            return total;
        }

        public void ResetPipes()
        {
            lock (_io)
            {
                if (_usb == IntPtr.Zero) return;
                WinUsb_ResetPipe(_usb, EpIn);
                WinUsb_ResetPipe(_usb, EpOut);
            }
        }

        void EnsureOpen()
        {
            if (_usb == IntPtr.Zero) throw new ObjectDisposedException(nameof(WinUsbDevice));
        }

        public void Dispose()
        {
            lock (_io)
            {
                if (_usb != IntPtr.Zero) { WinUsb_Free(_usb); _usb = IntPtr.Zero; }
                _file?.Dispose();
                _file = null;
            }
        }
    }
}
