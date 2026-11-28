using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>One HWiNFO reading from the shared-memory snapshot.</summary>
    public sealed class HwReading
    {
        public int Type;          // 1 temp, 2 volt, 3 fan, 4 current, 5 power, 6 clock, 7 usage, 8 other
        public uint SensorId, SensorInst, ReadingId;
        public string Sensor;     // original sensor name, e.g. "CPU [#0]: AMD Ryzen 9 7950X3D: Enhanced"
        public string Label;      // original label, e.g. "CPU (Tctl/Tdie)"
        public string UserLabel;  // label as renamed in HWiNFO (shown in lists)
        public string Unit;
        public double Value;
        public string Key => "hwinfo:" + Sensor + "|" + Label;

        public static string TypeName(int t)
        {
            switch (t)
            {
                case 1: return "Temperature";
                case 2: return "Voltage";
                case 3: return "Fan";
                case 4: return "Current";
                case 5: return "Power";
                case 6: return "Clock";
                case 7: return "Usage";
                default: return "Other";
            }
        }
    }

    /// <summary>
    /// Reads HWiNFO's sensor shared memory ("Global\HWiNFO_SENS_SM2").
    /// HWiNFO must be running with Settings → "Shared Memory Support" enabled.
    /// (The free version switches shared memory off after 12 hours; it has to be re-enabled.)
    /// </summary>
    public sealed class HwInfoReader : IDisposable
    {
        const uint SigAlive = 0x53695748; // "HWiS"
        const uint SigDead = 0x44414544;  // "DEAD"
        static readonly string[] Names = { @"Global\HWiNFO_SENS_SM2", "HWiNFO_SENS_SM2" };
        static readonly Encoding Ansi = Encoding.Default;

        MemoryMappedFile _mmf;
        MemoryMappedViewAccessor _view;
        DateTime _nextOpenAttempt = DateTime.MinValue;
        byte[] _buf = new byte[0];
        string _lastState = "";

        public List<HwReading> Readings { get; private set; } = new List<HwReading>();
        /// <summary>Changes whenever the reading layout changes (HWiNFO restarted, sensors added).</summary>
        public int Generation { get; private set; }
        public bool Available => Readings.Count > 0;
        public string State { get; private set; } = "not checked yet";

        bool Open()
        {
            if (_view != null) return true;
            if (DateTime.UtcNow < _nextOpenAttempt) return false;
            _nextOpenAttempt = DateTime.UtcNow.AddSeconds(5);
            string other = null;
            foreach (var n in Names)
            {
                try
                {
                    _mmf = MemoryMappedFile.OpenExisting(n, MemoryMappedFileRights.Read);
                    _view = _mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                    return true;
                }
                catch (System.IO.FileNotFoundException) { Close(); }
                catch (Exception e) { Close(); other = $"{n}: {e.GetType().Name}: {e.Message}"; }
            }
            SetState(other != null ? "could not open shared memory (" + other + ")"
                                   : "not found — start HWiNFO and tick Settings → Shared Memory Support");
            return false;
        }

        void Close()
        {
            try { _view?.Dispose(); } catch { }
            try { _mmf?.Dispose(); } catch { }
            _view = null; _mmf = null;
        }

        void SetState(string s)
        {
            State = s;
            // Log only real changes (connected / lost / error), not the reading count shifting by one or two.
            string kind = s.StartsWith("connected") ? "connected" : s;
            if (kind != _lastState) { Log.Info("HWiNFO: " + s); _lastState = kind; }
        }

        void Lost(string why)
        {
            Close();
            if (Readings.Count > 0) { Readings = new List<HwReading>(); Generation++; }
            SetState(why);
        }

        /// <summary>Takes a fresh snapshot. Cheap (a memory copy), safe to call every update.</summary>
        public void Update()
        {
            if (!Open()) { if (Readings.Count > 0) Lost(State); return; }
            try
            {
                long cap = _view.Capacity;
                if (cap < 48) { Lost("shared memory too small"); return; }
                uint sig = _view.ReadUInt32(0);
                if (sig == SigDead) { Lost("shared memory switched off (free version: 12-hour limit; re-enable it in HWiNFO settings)"); return; }
                if (sig != SigAlive) { Lost($"unknown signature 0x{sig:X8}"); return; }

                uint sensOff = _view.ReadUInt32(20), sensSize = _view.ReadUInt32(24), sensNum = _view.ReadUInt32(28);
                uint readOff = _view.ReadUInt32(32), readSize = _view.ReadUInt32(36), readNum = _view.ReadUInt32(40);
                if (sensSize < 264 || readSize < 316 || sensNum > 4096 || readNum > 65536) { Lost("unexpected layout"); return; }
                long end = Math.Max(sensOff + (long)sensSize * sensNum, readOff + (long)readSize * readNum);
                if (end > cap) { Lost("layout exceeds mapping"); return; }

                if (_buf.Length < end) _buf = new byte[end];
                _view.ReadArray(0, _buf, 0, (int)end);

                var sensors = new string[sensNum];
                var ids = new (uint id, uint inst)[sensNum];
                for (int i = 0; i < sensNum; i++)
                {
                    int o = (int)(sensOff + sensSize * i);
                    ids[i] = (BitConverter.ToUInt32(_buf, o), BitConverter.ToUInt32(_buf, o + 4));
                    sensors[i] = Str(o + 8, 128);
                }

                bool sameLayout = Readings.Count == readNum;
                var list = sameLayout ? Readings : new List<HwReading>((int)readNum);
                for (int i = 0; i < readNum; i++)
                {
                    int o = (int)(readOff + readSize * i);
                    if (sameLayout)
                    {
                        var r = list[i];
                        uint rid = BitConverter.ToUInt32(_buf, o + 8);
                        if (rid != r.ReadingId) { sameLayout = false; break; }
                        r.Value = BitConverter.ToDouble(_buf, o + 284);
                        continue;
                    }
                    uint si = BitConverter.ToUInt32(_buf, o + 4);
                    list.Add(new HwReading
                    {
                        Type = BitConverter.ToInt32(_buf, o),
                        SensorId = si < sensNum ? ids[si].id : 0,
                        SensorInst = si < sensNum ? ids[si].inst : 0,
                        ReadingId = BitConverter.ToUInt32(_buf, o + 8),
                        Sensor = si < sensNum ? sensors[si] : "?",
                        Label = Str(o + 12, 128),
                        UserLabel = Str(o + 140, 128),
                        Unit = Str(o + 268, 16),
                        Value = BitConverter.ToDouble(_buf, o + 284),
                    });
                }
                if (!sameLayout && list == Readings) { Readings = new List<HwReading>(); Update(); return; }
                if (list != Readings)
                {
                    Readings = list;
                    Generation++;
                }
                SetState($"connected, {sensNum} sensors / {readNum} readings");
            }
            catch (Exception e) { Lost("read failed: " + e.Message); }
        }

        string Str(int offset, int max)
        {
            int n = 0;
            while (n < max && _buf[offset + n] != 0) n++;
            return Ansi.GetString(_buf, offset, n).Trim();
        }

        public void Dispose() => Close();
    }
}
