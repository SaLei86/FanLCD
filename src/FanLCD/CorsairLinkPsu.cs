using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Reads Corsair power supplies that talk through the Corsair Link USB dongle (AX760i, AX860i, AX1200i, AX1500i),
    /// which the built-in library doesn't cover. The dongle forwards PMBus commands to the PSU; every byte on the wire
    /// is split into two "bit-pair" coded bytes. Values are standard PMBus LINEAR11 numbers.
    ///
    /// Two ways to reach the dongle, whichever this PC has:
    ///   - a COM port (Silicon Labs USB-serial driver), or
    ///   - the SiUSBXpress driver through SiUSBXp.dll, if that DLL is installed.
    /// Read-only apart from selecting the PMBus page. Polls once a second on its own thread.
    /// Only one program can use the dongle at a time (switch the PSU off in HWiNFO / iCUE first).
    /// </summary>
    internal sealed class CorsairLinkPsu : IDisposable
    {
        public string Model { get; private set; }
        public string Status { get; private set; } = "starting";
        readonly ConcurrentDictionary<string, float> _values = new ConcurrentDictionary<string, float>();
        readonly ITransport _io;
        readonly Thread _thread;
        volatile bool _stop;

        /// <summary>Sensors offered, in display order: id, label, unit.</summary>
        public static readonly (string id, string label, string unit)[] Sensors =
        {
            ("power-in", "Power In", "W"), ("power-out", "Power Out", "W"), ("efficiency", "Efficiency", "%"),
            ("voltage-in", "Input Voltage", "V"), ("current-in", "Input Current", "A"),
            ("temperature", "Temperature", "°C"), ("fan", "Fan", "RPM"),
        };

        CorsairLinkPsu(ITransport io)
        {
            _io = io;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Corsair Link PSU" };
            _thread.Start();
        }

        /// <summary>Opens the first dongle found, or returns null (with the reason logged).</summary>
        public static CorsairLinkPsu TryOpen()
        {
            var dongles = CorsairPsuProbe.Scan().Where(f => f.Family == "AXi dongle").OrderByDescending(f => f.Present).ToList();
            if (dongles.Count == 0) return null;
            var d = dongles[0];
            try
            {
                ITransport io = null;
                if (string.Equals(d.Driver, "WINUSB", StringComparison.OrdinalIgnoreCase))
                {
                    // WinUSB in place of Corsair's driver (e.g. installed with Zadig): speak the dongle's CP210x protocol directly.
                    foreach (var path in d.Interfaces.Select(i => i.StartsWith("(inactive) ") ? i.Substring(11) : i))
                    {
                        try { io = WinUsbTransport.Open(path); break; }
                        catch (Exception e) { Log.Info("Corsair Link PSU: WinUSB " + e.Message); }
                    }
                }
                else if (d.ComPort != null) io = new SerialTransport(d.ComPort);
                else if (SiUsbTransport.Available(out string dll)) io = SiUsbTransport.Open(dll);
                else
                {
                    // No COM port and no SiUSBXp.dll: talk to the driver's device interface directly. The registry's
                    // "active" flag isn't always readable, so just try the paths, SiUSBXpress's own interface first.
                    var paths = d.Interfaces.Select(i => i.StartsWith("(inactive) ") ? i.Substring(11) : i)
                                 .OrderByDescending(i => i.IndexOf("{3c5e1462-5695-4e18-876b-f3f3d08aaf18}", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                    foreach (var path in paths)
                    {
                        try { io = DirectTransport.Open(path); break; }
                        catch (Exception e) { Log.Info("Corsair Link PSU: " + e.Message); }
                    }
                }
                if (io == null)
                {
                    Log.Info($"Corsair Link PSU: dongle found (driver {d.Driver ?? "none"}{(d.Present ? "" : ", not connected")}) but no way to talk to it: no COM port, no SiUSBXp.dll, and its device interfaces didn't open");
                    return null;
                }
                Log.Info($"Corsair Link PSU: opening the dongle via {io.Name}");
                return new CorsairLinkPsu(io);
            }
            catch (Exception e)
            {
                Log.Info($"Corsair Link PSU: can't open the dongle ({d}): {e.Message}");
                return null;
            }
        }

        public float? Get(string id) => _values.TryGetValue(id, out var v) ? v : (float?)null;

        // ---------------- polling ----------------

        void Loop()
        {
            int failures = 0;
            while (!_stop)
            {
                try
                {
                    if (Model == null) Init();
                    ReadAll();
                    if (Status != "connected") Log.Info($"Corsair Link PSU: reading {Model}");
                    Status = "connected"; failures = 0;
                }
                catch (Exception e)
                {
                    failures++;
                    Status = "error: " + e.Message;
                    if (failures == 1 || failures % 60 == 0) Log.Info($"Corsair Link PSU: {e.Message} (try {failures})");
                    if (failures >= 3) { _values.Clear(); Model = null; }  // start over: the dongle may have been reset
                    try { _io.Flush(); } catch { }
                }
                for (int i = 0; i < 10 && !_stop; i++) Thread.Sleep(100);
            }
        }

        void Init()
        {
            _io.Flush();
            Send(new byte[] { 0x11, 0x02, 0x64, 0, 0, 0, 0 });   // dongle setup
            ReadReply(0);
            byte[] name = ReadRegister(0x9A, 7);                 // PMBus MFR_MODEL
            string m = Encoding.ASCII.GetString(name).Trim('\0', ' ', '\xff');
            Model = "Corsair " + (m.Length > 0 ? m : "AXi PSU");
        }

        void ReadAll()
        {
            SetPage(0);
            float vin = Linear(ReadRegister(0x88, 2));            // READ_VIN
            float iin = Linear(ReadRegister(0x89, 2));            // READ_IIN
            float pin = Linear(ReadRegister(0x97, 2));            // READ_PIN
            float pout = Linear(ReadRegister(0xEE, 2));           // Corsair: total output power
            float temp = Linear(ReadRegister(0x8E, 2));           // READ_TEMPERATURE_2
            float fan = Linear(ReadRegister(0x90, 2));            // READ_FAN_SPEED_1
            // The PIN register alone is coarse at low load; averaging it with V×I matches the PSU's own software closely.
            float powerIn = vin > 0 && iin > 0 ? (pin + vin * iin) / 2f : pin;
            _values["voltage-in"] = vin;
            _values["current-in"] = iin;
            _values["power-in"] = powerIn;
            _values["power-out"] = pout;
            if (powerIn > 1 && pout > 0) _values["efficiency"] = Math.Min(99f, pout / powerIn * 100f);
            _values["temperature"] = temp;
            _values["fan"] = fan;
        }

        void SetPage(byte page)
        {
            WriteRegister(0x00, page);                            // PMBus PAGE
        }

        // ---------------- dongle protocol ----------------

        // Each nibble is sent as one byte: every bit becomes a bit pair, 1 -> 10, 0 -> 01.
        static byte Enc(int nibble)
        {
            int b = 0;
            for (int i = 0; i < 4; i++) b |= (((nibble >> i) & 1) != 0 ? 0b10 : 0b01) << (2 * i);
            return (byte)b;
        }

        static int Dec(byte b)
        {
            int n = 0;
            for (int i = 0; i < 4; i++)
            {
                int pair = (b >> (2 * i)) & 3;
                if (pair == 0b10) n |= 1 << i;
                else if (pair != 0b01) throw new InvalidDataException($"bad byte 0x{b:X2} from the dongle");
            }
            return n;
        }

        void Send(byte[] data)
        {
            var frame = new byte[data.Length * 2 + 2];
            frame[0] = (byte)(Enc(0) & 0xFC);                     // header: command 0 (write to dongle)
            for (int i = 0; i < data.Length; i++)
            {
                frame[1 + 2 * i] = Enc(data[i] & 0xF);
                frame[2 + 2 * i] = Enc(data[i] >> 4);
            }
            frame[frame.Length - 1] = 0;
            _io.Write(frame);
        }

        byte[] ReadReply(int dataBytes)
        {
            // A reply may be followed by a 0x00 end marker; skip any left over before the header.
            byte head = 0;
            for (int i = 0; i < 4 && head == 0; i++) head = _io.Read(1, 1500)[0];
            // reply header: command 7, coded like the request header (0xA8)
            if ((head & 0xFC) != (Enc((7 << 1) & 0xF) & 0xFC)) throw new InvalidDataException($"unexpected reply 0x{head:X2}");
            var raw = dataBytes > 0 ? _io.Read(dataBytes * 2, 1500) : new byte[0];
            var data = new byte[dataBytes];
            for (int i = 0; i < dataBytes; i++)
                data[i] = (byte)(Dec(raw[2 * i]) | Dec(raw[2 * i + 1]) << 4);
            return data;
        }

        byte[] ReadRegister(byte reg, int len)
        {
            Send(new byte[] { 0x13, 0x03, 0x06, 0x01, 0x07, (byte)len, reg });
            ReadReply(0);
            Send(new byte[] { 0x08, 0x07, (byte)len });
            return ReadReply(len);
        }

        void WriteRegister(byte reg, byte value)
        {
            Send(new byte[] { 0x13, 0x01, 0x04, 0x02, reg, value });
            ReadReply(0);
        }

        /// <summary>PMBus LINEAR11: 5-bit signed exponent, 11-bit signed mantissa.</summary>
        static float Linear(byte[] b)
        {
            int raw = b[0] | b[1] << 8;
            int exp = raw >> 11; if (exp > 15) exp -= 32;
            int man = raw & 0x7FF; if (man > 1023) man -= 2048;
            return (float)(man * Math.Pow(2, exp));
        }

        public void Dispose()
        {
            _stop = true;
            try { _thread.Join(1500); } catch { }
            try { _io.Dispose(); } catch { }
        }

        // ---------------- transports ----------------

        interface ITransport : IDisposable
        {
            string Name { get; }
            void Write(byte[] data);
            byte[] Read(int count, int timeoutMs);
            void Flush();
        }

        sealed class SerialTransport : ITransport
        {
            readonly SerialPort _p;
            public string Name => _p.PortName;
            public SerialTransport(string port)
            {
                _p = new SerialPort(port, 115200, Parity.None, 8, StopBits.One) { ReadTimeout = 100, WriteTimeout = 1000 };
                _p.Open();
            }
            public void Write(byte[] d) => _p.Write(d, 0, d.Length);
            public byte[] Read(int count, int timeoutMs)
            {
                var buf = new byte[count]; int got = 0; var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (got < count)
                {
                    try { got += _p.Read(buf, got, count - got); }
                    catch (TimeoutException) { if (DateTime.UtcNow > until) throw new TimeoutException($"dongle answered {got} of {count} bytes"); }
                }
                return buf;
            }
            public void Flush() { _p.DiscardInBuffer(); _p.DiscardOutBuffer(); }
            public void Dispose() { try { _p.Close(); } catch { } }
        }

        /// <summary>
        /// The dongle with Windows' own WinUSB driver. The dongle is a Silicon Labs CP210x-style USB-serial bridge
        /// (Linux drives it with its cp210x driver), so: enable the interface, set DTR/RTS, then bulk in/out.
        /// </summary>
        sealed class WinUsbTransport : ITransport
        {
            [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
            static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_Initialize(Microsoft.Win32.SafeHandles.SafeFileHandle dev, out IntPtr h);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_Free(IntPtr h);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_QueryInterfaceSettings(IntPtr h, byte alt, out UsbInterfaceDescriptor d);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_QueryPipe(IntPtr h, byte alt, byte index, out PipeInfo p);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_SetPipePolicy(IntPtr h, byte pipe, uint policy, uint len, ref uint value);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_ControlTransfer(IntPtr h, SetupPacket s, byte[] buf, uint len, out uint got, IntPtr ov);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_WritePipe(IntPtr h, byte pipe, byte[] buf, uint len, out uint put, IntPtr ov);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr h, byte pipe, byte[] buf, uint len, out uint got, IntPtr ov);
            [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_FlushPipe(IntPtr h, byte pipe);

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            struct UsbInterfaceDescriptor { public byte bLength, bDescriptorType, bInterfaceNumber, bAlternateSetting, bNumEndpoints, bInterfaceClass, bInterfaceSubClass, bInterfaceProtocol, iInterface; }
            [StructLayout(LayoutKind.Sequential)]
            struct PipeInfo { public int PipeType; public byte PipeId; public ushort MaximumPacketSize; public byte Interval; }
            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            struct SetupPacket { public byte RequestType, Request; public ushort Value, Index, Length; }

            Microsoft.Win32.SafeHandles.SafeFileHandle _dev;
            IntPtr _h;
            byte _in, _out, _iface;
            readonly Queue<byte> _spill = new Queue<byte>();
            public string Name { get; private set; }

            public static WinUsbTransport Open(string path)
            {
                const uint GENERIC_RW = 0xC0000000, SHARE_RW = 3, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
                var t = new WinUsbTransport();
                t._dev = CreateFile(path, GENERIC_RW, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (t._dev.IsInvalid) throw new IOException($"can't open {path} (Windows error {Marshal.GetLastWin32Error()})");
                if (!WinUsb_Initialize(t._dev, out t._h)) { int e = Marshal.GetLastWin32Error(); t._dev.Dispose(); throw new IOException($"{path} isn't a WinUSB interface (error {e})"); }
                try
                {
                    if (!WinUsb_QueryInterfaceSettings(t._h, 0, out var id)) throw new IOException("can't read the USB interface");
                    t._iface = id.bInterfaceNumber;
                    for (byte i = 0; i < id.bNumEndpoints; i++)
                        if (WinUsb_QueryPipe(t._h, 0, i, out var p) && p.PipeType == 2)   // bulk
                        {
                            if ((p.PipeId & 0x80) != 0) t._in = p.PipeId; else t._out = p.PipeId;
                        }
                    if (t._in == 0 || t._out == 0) throw new IOException("the dongle has no bulk in/out endpoints");
                    uint ms = 200;
                    WinUsb_SetPipePolicy(t._h, t._in, 0x03 /* PIPE_TRANSFER_TIMEOUT */, 4, ref ms);
                    uint wms = 1000;
                    WinUsb_SetPipePolicy(t._h, t._out, 0x03, 4, ref wms);
                    // CP210x: IFC_ENABLE, then DTR + RTS on (as the serial driver does when a port is opened)
                    t.Vendor(0x00, 0x0001);
                    t.Vendor(0x07, 0x0303);
                    t.Name = $"WinUSB {path} (in 0x{t._in:X2}, out 0x{t._out:X2})";
                    return t;
                }
                catch { t.Dispose(); throw; }
            }

            void Vendor(byte request, ushort value)
            {
                var sp = new SetupPacket { RequestType = 0x41, Request = request, Value = value, Index = _iface, Length = 0 };
                if (!WinUsb_ControlTransfer(_h, sp, null, 0, out _, IntPtr.Zero))
                    throw new IOException($"control request 0x{request:X2} failed (error {Marshal.GetLastWin32Error()})");
            }

            public void Write(byte[] d)
            {
                if (!WinUsb_WritePipe(_h, _out, d, (uint)d.Length, out uint put, IntPtr.Zero) || put != d.Length)
                    throw new IOException($"write to the dongle failed (error {Marshal.GetLastWin32Error()})");
            }

            public byte[] Read(int count, int timeoutMs)
            {
                var buf = new byte[count]; int got = 0; var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (got < count && _spill.Count > 0) buf[got++] = _spill.Dequeue();
                var tmp = new byte[64];
                while (got < count)
                {
                    if (!WinUsb_ReadPipe(_h, _in, tmp, (uint)tmp.Length, out uint n, IntPtr.Zero))
                    {
                        int e = Marshal.GetLastWin32Error();
                        if (e != 121 /* semaphore timeout */) throw new IOException($"read from the dongle failed (error {e})");
                        if (DateTime.UtcNow > until) throw new TimeoutException($"dongle answered {got} of {count} bytes");
                        continue;
                    }
                    for (int k = 0; k < n; k++)
                    {
                        if (got == 0 && tmp[k] == 0) continue;              // end marker left from the last reply
                        if (got < count) buf[got++] = tmp[k]; else _spill.Enqueue(tmp[k]);
                    }
                }
                return buf;
            }

            public void Flush() { _spill.Clear(); try { WinUsb_FlushPipe(_h, _in); } catch { } }
            public void Dispose()
            {
                if (_h != IntPtr.Zero) { try { Vendor(0x00, 0x0000); } catch { } WinUsb_Free(_h); _h = IntPtr.Zero; }
                _dev?.Dispose();
            }
        }

        /// <summary>The dongle's driver opened directly by its device interface path (what SiUSBXp.dll does underneath).
        /// The SiUSBXpress driver doesn't read or write on the device itself but on its pipes, "\PIPE00" and "\PIPE01"
        /// appended to the path (one is the device's IN endpoint, the other OUT). Both orders are tried.</summary>
        sealed class DirectTransport : ITransport
        {
            [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
            static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
            [DllImport("kernel32", SetLastError = true)] static extern bool CancelIoEx(Microsoft.Win32.SafeHandles.SafeFileHandle h, IntPtr ov);

            sealed class Pipe : IDisposable
            {
                public Microsoft.Win32.SafeHandles.SafeFileHandle H; public FileStream S; public string Path;
                public void Dispose() { try { S?.Dispose(); } catch { } try { H?.Dispose(); } catch { } }
            }

            Pipe _dev, _out, _in;
            public string Name { get; private set; }

            static Pipe OpenPath(string path)
            {
                const uint GENERIC_RW = 0xC0000000, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
                const uint SHARE_RW = 3;   // the two pipes are opened side by side
                var h = CreateFile(path, GENERIC_RW, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                int err = Marshal.GetLastWin32Error();
                if (h.IsInvalid) throw new IOException($"can't open {path} (Windows error {err}{(err == 5 ? ": another program is using the dongle, e.g. HWiNFO or a Corsair service" : "")})");
                return new Pipe { H = h, S = new FileStream(h, FileAccess.ReadWrite, 1, true), Path = path };
            }

            public static DirectTransport Open(string path)
            {
                var t = new DirectTransport();
                Exception last = null;
                foreach (var (o, i) in new[] { ("\\PIPE01", "\\PIPE00"), ("\\PIPE00", "\\PIPE01") })
                {
                    Pipe po = null, pi = null;
                    try
                    {
                        po = OpenPath(path + o);
                        pi = OpenPath(path + i);
                        // probe: ask the dongle for its version; the right OUT pipe takes the write
                        var probe = new byte[] { (byte)(Enc(0) & 0xFC), Enc(0), Enc(0), 0 };
                        var w = po.S.WriteAsync(probe, 0, probe.Length);
                        if (!w.Wait(1000)) { CancelIoEx(po.H, IntPtr.Zero); throw new TimeoutException("write timed out"); }
                        w.GetAwaiter().GetResult();
                        // swallow the version reply so it doesn't get mistaken for the next answer
                        var junk = new byte[64]; var rd = pi.S.ReadAsync(junk, 0, junk.Length);
                        if (!rd.Wait(500)) { CancelIoEx(pi.H, IntPtr.Zero); try { rd.Wait(200); } catch { } }
                        t._out = po; t._in = pi; t.Name = $"device interface {path} (out {o.TrimStart('\\')}, in {i.TrimStart('\\')})";
                        Log.Info($"Corsair Link PSU: writing to {o.TrimStart('\\')} works");
                        return t;
                    }
                    catch (Exception e)
                    {
                        last = e is AggregateException ae ? ae.InnerException : e;
                        Log.Info($"Corsair Link PSU: out {o.TrimStart('\\')} / in {i.TrimStart('\\')}: {last.Message}");
                        po?.Dispose(); pi?.Dispose();
                    }
                }
                throw new IOException("the dongle's driver accepted neither pipe: " + last?.Message);
            }

            public void Write(byte[] d)
            {
                var t = _out.S.WriteAsync(d, 0, d.Length);
                if (!t.Wait(1000)) { CancelIoEx(_out.H, IntPtr.Zero); throw new TimeoutException("the dongle didn't take the request"); }
            }

            public byte[] Read(int count, int timeoutMs)
            {
                var buf = new byte[count]; int got = 0; var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (got < count && _spill.Count > 0) buf[got++] = _spill.Dequeue();
                while (got < count)
                {
                    // bulk reads return whole packets: read into a packet-sized buffer and keep what's needed
                    var tmp = new byte[64];
                    var t = _in.S.ReadAsync(tmp, 0, tmp.Length);
                    int left = (int)Math.Max(1, (until - DateTime.UtcNow).TotalMilliseconds);
                    if (!t.Wait(left)) { CancelIoEx(_in.H, IntPtr.Zero); try { t.Wait(200); } catch { } throw new TimeoutException($"dongle answered {got} of {count} bytes"); }
                    int n = t.Result;
                    for (int k = 0; k < n; k++)
                    {
                        if (got == 0 && tmp[k] == 0) continue;              // skip an end marker left from the last reply
                        if (got < count) buf[got++] = tmp[k]; else _spill.Enqueue(tmp[k]);
                    }
                }
                return buf;
            }

            readonly Queue<byte> _spill = new Queue<byte>();
            public void Flush() { _spill.Clear(); }
            public void Dispose() { _out?.Dispose(); _in?.Dispose(); _dev?.Dispose(); }
        }

        /// <summary>Silicon Labs SiUSBXpress, used by the Corsair Link dongle's own driver. Needs SiUSBXp.dll (64-bit).</summary>
        sealed class SiUsbTransport : ITransport
        {
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetNumDevicesFn(out uint n);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetProductStringFn(uint dev, StringBuilder s, uint opt);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int OpenFn(uint dev, out IntPtr h);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CloseFn(IntPtr h);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadFn(IntPtr h, byte[] buf, uint n, out uint got, IntPtr ov);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WriteFn(IntPtr h, byte[] buf, uint n, out uint put, IntPtr ov);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetTimeoutsFn(uint read, uint write);
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FlushFn(IntPtr h, byte tx, byte rx);

            [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
            [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr mod, string name);

            static T Fn<T>(IntPtr mod, string name) where T : class
            {
                var p = GetProcAddress(mod, name);
                if (p == IntPtr.Zero) throw new MissingMethodException("SiUSBXp.dll has no " + name);
                return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
            }

            ReadFn _read; WriteFn _write; CloseFn _close; FlushFn _flush;
            IntPtr _h;
            public string Name { get; private set; }

            /// <summary>Looks for a 64-bit SiUSBXp.dll where drivers and monitoring tools usually put it.</summary>
            public static bool Available(out string dll)
            {
                var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                var candidates = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SiUSBXp.dll"),
                    Path.Combine(Environment.SystemDirectory, "SiUSBXp.dll"),
                    Path.Combine(pf, "Corsair", "CORSAIR iCUE 5 Software", "SiUSBXp.dll"),
                    Path.Combine(pf, "Corsair", "CORSAIR iCUE 4 Software", "SiUSBXp.dll"),
                    Path.Combine(pf, "Corsair", "Corsair Link 4", "SiUSBXp.dll"),
                    Path.Combine(pf, "Corsair", "CORSAIR iCUE Software", "SiUSBXp.dll"),
                    Path.Combine(pf, "HWiNFO64", "SiUSBXp.dll"),
                };
                dll = candidates.FirstOrDefault(File.Exists);
                return dll != null;
            }

            public static SiUsbTransport Open(string dll)
            {
                var mod = LoadLibrary(dll);
                if (mod == IntPtr.Zero) throw new IOException($"can't load {dll} (error {Marshal.GetLastWin32Error()})");
                var t = new SiUsbTransport
                {
                    _read = Fn<ReadFn>(mod, "SI_Read"), _write = Fn<WriteFn>(mod, "SI_Write"),
                    _close = Fn<CloseFn>(mod, "SI_Close"), _flush = Fn<FlushFn>(mod, "SI_FlushBuffers"),
                };
                var num = Fn<GetNumDevicesFn>(mod, "SI_GetNumDevices");
                var prod = Fn<GetProductStringFn>(mod, "SI_GetProductString");
                Fn<SetTimeoutsFn>(mod, "SI_SetTimeouts")(500, 1000);
                Ck(num(out uint n), "SI_GetNumDevices");
                for (uint i = 0; i < n; i++)
                {
                    var vid = new StringBuilder(16); var pid = new StringBuilder(16);
                    prod(i, vid, 3); prod(i, pid, 4);                  // options 3/4 = VID/PID
                    if (!vid.ToString().Equals("1B1C", StringComparison.OrdinalIgnoreCase)) continue;
                    Ck(Fn<OpenFn>(mod, "SI_Open")(i, out t._h), "SI_Open");
                    t.Name = $"SiUSBXpress device {i} ({vid}:{pid}, {Path.GetFileName(dll)})";
                    return t;
                }
                throw new IOException("SiUSBXpress sees no Corsair device");
            }

            static void Ck(int status, string what) { if (status != 0) throw new IOException($"{what} failed (status 0x{status:X2})"); }

            public void Write(byte[] d) { Ck(_write(_h, d, (uint)d.Length, out uint put, IntPtr.Zero), "SI_Write"); }
            public byte[] Read(int count, int timeoutMs)
            {
                var buf = new byte[count]; int got = 0; var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (got < count)
                {
                    var tmp = new byte[count - got];
                    int st = _read(_h, tmp, (uint)tmp.Length, out uint n, IntPtr.Zero);
                    if (st != 0 && st != 0x12) Ck(st, "SI_Read");      // 0x12 = read timed out: keep waiting
                    Array.Copy(tmp, 0, buf, got, (int)n); got += (int)n;
                    if (got < count && DateTime.UtcNow > until) throw new TimeoutException($"dongle answered {got} of {count} bytes");
                }
                return buf;
            }
            public void Flush() { _flush(_h, 1, 1); }
            public void Dispose() { if (_h != IntPtr.Zero) { _close(_h); _h = IntPtr.Zero; } }
        }
    }
}
