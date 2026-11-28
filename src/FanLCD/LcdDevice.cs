using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using FanLCD.Native;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// TL V2 / SL V3 wireless-fan LCD (VID 1CBE, PID 0006 / 0005) over WinUSB.
    /// Every command is a 512-byte header whose first 500 bytes are DES-CBC encrypted
    /// (key = IV = "slv3tuzx", PKCS7 -> 504 bytes) with trailer [510]=0xA1 [511]=0x1A.
    /// Frames are header(cmd 0x65, JPEG size BE) + JPEG, 400x400.
    /// Ported from lian-li-linux (MIT): crypto.rs and winusb/lcd/{core,slv3}.rs.
    /// </summary>
    public sealed class LcdDevice : IDisposable
    {
        public static readonly (ushort vid, ushort pid)[] Ids = { (0x1CBE, 0x0006), (0x1CBE, 0x0005) };
        public const int Width = 400, Height = 400;
        public const int MaxJpeg = 102400 - 512;

        const byte CMD_GET_VER = 0x0A;
        const byte CMD_ROTATE = 0x0D;
        const byte CMD_BRIGHTNESS = 0x0E;
        const byte CMD_FRAME_RATE = 0x0F;
        const byte CMD_GET_H264_BLOCK = 0x11;
        const byte CMD_SET_CLOCK = 0x33;
        const byte CMD_STOP_CLOCK = 0x34;
        const byte CMD_PUSH_JPG = 0x65;
        const byte CMD_PUSH_PNG = 0x66;
        const byte CMD_QUERY_BLOCK = 0x7A;
        static readonly byte[] DesKey = { (byte)'s', (byte)'l', (byte)'v', (byte)'3', (byte)'t', (byte)'u', (byte)'z', (byte)'x' };

        readonly WinUsbDevice _usb;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        uint _lastTs;
        readonly DES _des;

        public string Serial { get; }
        public string Firmware { get; private set; }
        public ushort Pid { get; }

        LcdDevice(WinUsbDevice usb, string serial, ushort pid)
        {
            _usb = usb;
            Serial = serial;
            Pid = pid;
            _des = DES.Create();
            _des.Key = DesKey;
            _des.IV = DesKey;
            _des.Mode = CipherMode.CBC;
            _des.Padding = PaddingMode.PKCS7;
        }

        /// <summary>Serial numbers of all connected LCDs (from the PnP instance id).</summary>
        public static List<(string serial, DevicePathInfo info, ushort pid)> Enumerate()
        {
            var list = new List<(string, DevicePathInfo, ushort)>();
            foreach (var (vid, pid) in Ids)
                foreach (var info in DeviceFinder.FindWinUsb(vid, pid))
                    list.Add((info.Serial.ToUpperInvariant(), info, pid));
            return list.GroupBy(x => x.Item1).Select(g => g.First()).ToList();
        }

        public static LcdDevice Open(DevicePathInfo info, ushort pid)
        {
            var usb = WinUsbDevice.Open(info);
            var dev = new LcdDevice(usb, info.Serial.ToUpperInvariant(), pid);
            Log.Info($"LCD {dev.Serial} opened (pid {pid:X4}, pipes [{usb.PipeSummary}])");
            return dev;
        }

        uint NextTimestamp()
        {
            uint ts = (uint)_clock.ElapsedMilliseconds;
            if (ts <= _lastTs) ts = _lastTs + 1;
            _lastTs = ts;
            return ts;
        }

        byte[] Plain(int size, byte command, byte[] parameters, int maxParams)
        {
            var plain = new byte[size];
            plain[0] = command;
            plain[2] = 0x1A;
            plain[3] = 0x6D;
            uint ts = NextTimestamp();
            plain[4] = (byte)ts; plain[5] = (byte)(ts >> 8); plain[6] = (byte)(ts >> 16); plain[7] = (byte)(ts >> 24);
            if (parameters != null) Buffer.BlockCopy(parameters, 0, plain, 8, Math.Min(maxParams, parameters.Length));
            return plain;
        }

        /// <summary>
        /// Legacy header used by the wireless SL/TL LCD fans (lian-li-linux crypto.rs "build"):
        /// 504-byte plaintext, DES-CBC + PKCS7 -> exactly 512 bytes.
        /// </summary>
        byte[] Header(byte command, byte[] parameters = null)
        {
            var plain = Plain(504, command, parameters, 496);
            using (var e = _des.CreateEncryptor()) return e.TransformFinalBlock(plain, 0, 504); // 512 bytes
        }

        /// <summary>WinUSB-style header (500-byte plaintext -> 504 + trailer A1 1A). Only for the revision probe.</summary>
        byte[] HeaderWinUsb(byte command, byte[] parameters = null)
        {
            var plain = Plain(500, command, parameters, 492);
            byte[] enc;
            using (var e = _des.CreateEncryptor()) enc = e.TransformFinalBlock(plain, 0, 500);
            var header = new byte[512];
            Buffer.BlockCopy(enc, 0, header, 0, Math.Min(504, enc.Length));
            header[510] = 0xA1;
            header[511] = 0x1A;
            return header;
        }

        static byte[] Be32(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

        /// <summary>Write a packet, read the 512-byte reply, drain leftovers. Returns reply or null.</summary>
        int _traced;
        public int RepliesSeen, RepliesMissed;

        /// <summary>
        /// Write a packet and wait briefly for the panel's 512-byte reply. Replies are optional:
        /// a missing one costs only <paramref name="readTimeoutMs"/>, never the whole update.
        /// </summary>
        byte[] Exchange(byte[] packet, string label, int readTimeoutMs = 150)
        {
            var sw = Stopwatch.StartNew();
            int written = _usb.Write(packet, 2000 + packet.Length / 20);
            if (written != packet.Length) throw new InvalidOperationException($"{label}: short write {written}/{packet.Length}");
            long writeMs = sw.ElapsedMilliseconds;
            var reply = new byte[512];
            int n = _usb.Read(reply, readTimeoutMs);
            if (n > 0) RepliesSeen++; else RepliesMissed++;
            if (_traced < 12)
            {
                _traced++;
                Log.Info($"LCD {Serial} {label}: wrote {packet.Length} B in {writeMs} ms, reply {n} B after {sw.ElapsedMilliseconds - writeMs} ms" +
                         (n > 0 ? $": {Log.Hex(reply, 0, Math.Min(n, 16))}" : ""));
            }
            if (n <= 0) return null;
            _usb.Flush();
            if (n < reply.Length) Array.Resize(ref reply, n);
            return reply;
        }

        /// <summary>Vendor init sequence for wireless LCD fans (lian-li-linux slv3_lcd.rs send_init).</summary>
        public void Initialize(byte[] blackJpeg, byte[] clearPng)
        {
            _usb.Flush();
            // CheckNewLcd: revision probe, the vendor only waits 10 ms for it.
            Exchange(HeaderWinUsb(0x80), "Revision", 10);
            Exchange(Header(CMD_FRAME_RATE, new byte[] { 120 }), "FrameRate", 1000);
            var ver = Exchange(Header(CMD_GET_VER), "GetVer", 1000);
            if (ver != null && ver.Length > 8 && ver[0] == CMD_GET_VER)
            {
                int end = 8;
                while (end < Math.Min(40, ver.Length) && ver[end] != 0) end++;
                Firmware = System.Text.Encoding.ASCII.GetString(ver, 8, end - 8).Trim();
                Log.Info($"LCD {Serial} firmware '{Firmware}'");
            }
            if (blackJpeg != null) ShowJpeg(blackJpeg);
        }

        /// <summary>Brightness 0-100 % through the firmware's lookup curve (0,25,50,75,100 -> 0,10,30,40,100).</summary>
        public void SetBrightness(int percent)
        {
            int v = Math.Max(0, Math.Min(100, percent));
            int[] inA = { 0, 25, 50, 75, 100 }, outA = { 0, 10, 30, 40, 100 };
            int mapped = 100;
            for (int i = 1; i < inA.Length; i++)
                if (v <= inA[i])
                {
                    int span = inA[i] - inA[i - 1];
                    mapped = outA[i - 1] + ((v - inA[i - 1]) * (outA[i] - outA[i - 1]) + span / 2) / span;
                    break;
                }
            Exchange(Header(CMD_BRIGHTNESS, new[] { (byte)mapped }), "Brightness", 1000);
        }

        /// <summary>Hardware rotation 0..3 (x90°). Not used by default; rendering rotates instead.</summary>
        public void SetRotation(int quarterTurns) =>
            Exchange(Header(CMD_ROTATE, new[] { (byte)(quarterTurns & 3) }), "Rotate");

        public const int FramePacket = 102400;

        /// <summary>
        /// Show one JPEG frame (400x400). The panel always receives a fixed 102,400-byte packet:
        /// 512-byte header (cmd 0x65 + JPEG size) + JPEG + zero padding, then it acknowledges.
        /// </summary>
        public void ShowJpeg(byte[] jpeg)
        {
            if (jpeg.Length > MaxJpeg) throw new ArgumentException($"JPEG too large ({jpeg.Length} > {MaxJpeg})");
            var packet = new byte[FramePacket];
            Buffer.BlockCopy(Header(CMD_PUSH_JPG, Be32(jpeg.Length)), 0, packet, 0, 512);
            Buffer.BlockCopy(jpeg, 0, packet, 512, jpeg.Length);
            Exchange(packet, "Frame", 1000);
        }

        public void Dispose()
        {
            _usb.Dispose();
            _des.Dispose();
        }
    }
}
