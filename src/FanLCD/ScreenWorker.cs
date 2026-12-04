using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using FanLCD.Native;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Drives one LCD on its own thread. Settings can be swapped at any time with <see cref="Apply"/>;
    /// colours/sensors change on the next frame, mode/picture changes restart only the drawing loop.
    /// The USB handle stays open, so nothing is re-initialised.
    /// </summary>
    public sealed class ScreenWorker : IDisposable
    {
        volatile ScreenSettings _s;
        volatile AppSettings _app;
        readonly SensorHub _sensors;
        readonly int _index;
        readonly DevicePathInfo _path;
        readonly ushort _pid;
        Thread _thread;
        volatile bool _stop, _restartLoop, _brightnessPending = true;
        readonly AutoResetEvent _wake = new AutoResetEvent(false);
        LcdDevice _dev;

        public string Status { get; private set; } = "starting";
        public ScreenSettings Settings => _s;
        public string Serial { get; }

        public ScreenWorker(ScreenSettings s, AppSettings app, SensorHub sensors, int index, DevicePathInfo path, ushort pid)
        {
            _s = s; _app = app; _sensors = sensors; _index = index; _path = path; _pid = pid;
            Serial = path.Serial.ToUpperInvariant();
        }

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "LCD " + Serial };
            _thread.Start();
        }

        /// <summary>Swap in new settings without touching the USB connection.</summary>
        public void Apply(ScreenSettings s, AppSettings app)
        {
            var old = _s;
            _app = app;
            _s = s;
            if (old.Mode != s.Mode || old.Image != s.Image || old.Rotate != s.Rotate ||
                (s.Mode == ScreenMode.Test && old.Name != s.Name))
                _restartLoop = true;
            if (old.Brightness != s.Brightness || old.Mode == ScreenMode.Off || s.Mode == ScreenMode.Off)
                _brightnessPending = true;
            _wake.Set(); // redraw now
        }

        static Image LoadImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (!File.Exists(path)) { Log.Warn($"Image not found: {path}"); return null; }
            using (var ms = new MemoryStream(File.ReadAllBytes(path)))
            using (var img = Image.FromStream(ms))
                return new Bitmap(img); // detached copy: no file lock
        }

        bool Interrupted => _stop || _restartLoop;

        void Run()
        {
            int failures = 0;
            try
            {
                while (!_stop)
                {
                    try
                    {
                        if (_dev == null)
                        {
                            Status = "opening";
                            _dev = LcdDevice.Open(_path, _pid);
                            _dev.Initialize(Renderer.BlackJpeg(), Renderer.TransparentPng());
                            _brightnessPending = true;
                        }
                        failures = 0;
                        _restartLoop = false;
                        switch (_s.Mode)
                        {
                            case ScreenMode.Gauge: RunGauge(); break;
                            case ScreenMode.Clock: RunClock(); break;
                            case ScreenMode.Image: RunImage(); break;
                            case ScreenMode.Gif: RunGif(); break;
                            case ScreenMode.Test: RunTest(); break;
                            default: RunOff(); break;
                        }
                    }
                    catch (Exception e)
                    {
                        if (_stop) break;
                        failures++;
                        Status = "error: " + e.Message;
                        if (failures == 1 || failures % 20 == 0) Log.Warn($"{_s.Name} ({Serial}): {e.Message}");
                        _dev?.Dispose();
                        _dev = null;
                        Wait(Math.Min(30000, 2000 * failures));
                    }
                }
            }
            finally
            {
                _dev?.Dispose(); // only this thread ever touches the device
                _dev = null;
            }
        }

        /// <summary>Sleeps, but wakes early on stop, settings change or <see cref="Apply"/>.</summary>
        void Wait(int ms)
        {
            if (ms > 0 && !_stop) _wake.WaitOne(ms);
        }

        void ApplyBrightness()
        {
            if (!_brightnessPending) return;
            _brightnessPending = false;
            _dev.SetBrightness(_s.Mode == ScreenMode.Off ? 0 : _s.Brightness);
        }

        void RunGauge()
        {
            using (var bg = LoadImage(_s.Image))
            {
                var sw = new Stopwatch();
                int frames = 0;
                var rate = Stopwatch.StartNew();
                while (!Interrupted)
                {
                    sw.Restart();
                    ApplyBrightness();
                    var s = _s;
                    _sensors.Update();
                    var v = _sensors.Value(s.Sensor);
                    var v2 = string.IsNullOrEmpty(s.Sensor2) ? null : _sensors.Value(s.Sensor2);
                    var v3 = string.IsNullOrEmpty(s.Sensor3) ? null : _sensors.Value(s.Sensor3);
                    var v4 = string.IsNullOrEmpty(s.Sensor4) ? null : _sensors.Value(s.Sensor4);
                    var r2 = string.IsNullOrEmpty(s.Ring2Sensor) ? null : _sensors.Value(s.Ring2Sensor);
                    var r3 = string.IsNullOrEmpty(s.Ring3Sensor) ? null : _sensors.Value(s.Ring3Sensor);
                    _dev.ShowJpeg(Renderer.Gauge(s.WithUnits(_sensors.Unit), v, new[] { v2, v3, v4, r2, r3 }, bg, _app.JpegQuality));
                    frames++;
                    if (rate.ElapsedMilliseconds >= 10000)
                    {
                        Status = $"gauge {s.Sensor} ({frames * 1000.0 / rate.ElapsedMilliseconds:0.0} fps)";
                        if (frames < 5) Log.Info($"{s.Name}: only {frames} frames in {rate.ElapsedMilliseconds} ms (last frame {sw.ElapsedMilliseconds} ms)");
                        frames = 0; rate.Restart();
                    }
                    Wait(_app.UpdateMs - (int)sw.ElapsedMilliseconds);
                }
            }
        }

        void RunClock()
        {
            using (var bg = LoadImage(_s.Image))
            {
                Status = "clock";
                while (!Interrupted)
                {
                    ApplyBrightness();
                    _dev.ShowJpeg(Renderer.Clock(_s, bg, _app.JpegQuality));
                    Wait(1000 - DateTime.Now.Millisecond + 5);
                }
            }
        }

        void RunImage()
        {
            byte[] frame;
            using (var img = LoadImage(_s.Image))
                frame = img != null ? Renderer.Picture(img, _s.Rotate, _app.JpegQuality) : Renderer.BlackJpeg();
            Status = "image";
            while (!Interrupted)
            {
                ApplyBrightness();
                _dev.ShowJpeg(frame);
                Wait(30000); // refresh now and then in case the panel was reset
            }
        }

        void RunGif()
        {
            Status = "loading gif";
            List<(byte[] jpeg, int delayMs)> frames;
            try { frames = Renderer.GifFrames(_s.Image, _s.Rotate, _app.JpegQuality); }
            catch (Exception e) { Log.Warn($"{_s.Name}: cannot load GIF {_s.Image}: {e.Message}"); frames = new List<(byte[], int)>(); }
            if (frames.Count == 0) { RunImage(); return; }
            Log.Info($"{_s.Name}: GIF {frames.Count} frames");
            Status = $"gif ({frames.Count} frames)";
            var sw = Stopwatch.StartNew();
            long due = 0;
            while (!Interrupted)
            {
                foreach (var (jpeg, delay) in frames)
                {
                    if (Interrupted) return;
                    ApplyBrightness();
                    _dev.ShowJpeg(jpeg);
                    due += delay;
                    long wait = due - sw.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep((int)wait);
                    else if (wait < -1000) due = sw.ElapsedMilliseconds; // fell behind: resync
                }
            }
        }

        void RunTest()
        {
            Status = "test pattern";
            while (!Interrupted)
            {
                ApplyBrightness();
                _dev.ShowJpeg(Renderer.Test(_s, _index, _app.JpegQuality));
                Wait(2000);
            }
        }

        void RunOff()
        {
            Status = "off";
            ApplyBrightness();
            _dev.ShowJpeg(Renderer.BlackJpeg());
            while (!Interrupted) Wait(1000);
        }

        public void Stop()
        {
            _stop = true;
            _wake.Set();
            if (_thread != null && !_thread.Join(10000))
                Log.Warn($"{_s.Name}: worker did not stop within 10 s");
        }

        public void Dispose() => Stop();
    }
}
