using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Checks the programs FanLCD works with: HWiNFO (and its shared memory), FanControl, Lian Li software,
    /// and whether fan screens were found. Read-only: it never starts or stops anything by itself.
    /// </summary>
    internal static class SystemCheck
    {
        public enum Level { Ok, Info, Warn }

        public sealed class Item
        {
            public string Name, Status, Hint;
            public Level Level;
            public string ActionText;
            public Action Action;
        }

        static bool Running(params string[] names)
        {
            foreach (var n in names)
            {
                try
                {
                    var ps = Process.GetProcessesByName(n);
                    bool any = ps.Length > 0;
                    foreach (var p in ps) p.Dispose();
                    if (any) return true;
                }
                catch { }
            }
            return false;
        }

        static string FromUninstallKeys(Func<string, bool> nameMatch, string exeName)
        {
            foreach (var root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(root))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                        {
                            using (var s = k.OpenSubKey(sub))
                            {
                                var name = s?.GetValue("DisplayName") as string;
                                if (name == null || !nameMatch(name)) continue;
                                var loc = s.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrEmpty(loc))
                                {
                                    var exe = Path.Combine(loc.Trim('"'), exeName);
                                    if (File.Exists(exe)) return exe;
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        public static string HwInfoExe()
        {
            var exe = FromUninstallKeys(n => n.StartsWith("HWiNFO", StringComparison.OrdinalIgnoreCase), "HWiNFO64.exe");
            if (exe != null) return exe;
            foreach (var p in new[] { @"%ProgramFiles%\HWiNFO64\HWiNFO64.exe", @"%ProgramFiles(x86)%\HWiNFO64\HWiNFO64.exe", @"%ProgramFiles%\HWiNFO\HWiNFO64.exe" })
            {
                var f = Environment.ExpandEnvironmentVariables(p);
                if (File.Exists(f)) return f;
            }
            return null;
        }

        public static string FanControlExe()
        {
            var exe = FromUninstallKeys(n => n.StartsWith("FanControl", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Fan Control", StringComparison.OrdinalIgnoreCase), "FanControl.exe");
            if (exe != null) return exe;
            foreach (var p in new[] { @"%ProgramFiles(x86)%\FanControl\FanControl.exe", @"%ProgramFiles%\FanControl\FanControl.exe" })
            {
                var f = Environment.ExpandEnvironmentVariables(p);
                if (File.Exists(f)) return f;
            }
            return null;
        }

        public static bool HwInfoRunning => Running("HWiNFO64", "HWiNFO32", "HWiNFO");
        public static bool FanControlRunning => Running("FanControl");

        static void Start(string exe)
        {
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); }
            catch (Exception e) { MessageBox.Show("Could not start " + Path.GetFileName(exe) + ": " + e.Message, AppInfo.Name); }
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        /// <summary>One line for the settings header.</summary>
        public static string Summary(SensorHub sensors)
        {
            string hw = !HwInfoRunning ? "not running" : (sensors?.HwInfoState?.StartsWith("connected") == true ? "connected" : "shared memory off");
            return $"HWiNFO: {hw}   ·   FanControl: {(FanControlRunning ? "running" : "not running")}";
        }

        public static List<Item> Run(SensorHub sensors, int screens, Action recheckScreens)
        {
            var list = new List<Item>();

            // Fan screens
            list.Add(new Item
            {
                Name = "Fan screens",
                Level = screens > 0 ? Level.Ok : Level.Warn,
                Status = screens > 0 ? $"{screens} found" : "none found",
                Hint = screens > 0 ? null : "Check the receiver / USB hub and fan power, and that L-Connect isn't running.",
                ActionText = screens > 0 ? null : "Look again",
                Action = recheckScreens,
            });

            // Corsair PSU with a USB link: is it readable, and how is it connected?
            var psus = CorsairPsuProbe.Scan().Where(f => f.Present).ToList();
            if (psus.Count > 0)
            {
                var p = psus[0];
                bool lib = p.LibraryReads;
                list.Add(new Item
                {
                    Name = "Corsair PSU",
                    Level = lib ? Level.Ok : Level.Info,
                    Status = $"{p.Models} · driver {p.Driver ?? "none"}" + (p.ComPort != null ? " · " + p.ComPort : ""),
                    Hint = lib ? "Readable by the built-in library (tick PSU under App settings → Sensors)."
                         : p.Family == "AXi dongle" ? "FanLCD reads it when PSU is ticked under App settings → Sensors (test feature). It needs the dongle as a COM port or SiUSBXp.dll, and HWiNFO / iCUE must not read the PSU at the same time."
                         : "Not supported yet; read it through HWiNFO for now.",
                });
            }

            // Lian Li software
            var ll = LianLiCheck.Detect();
            list.Add(new Item
            {
                Name = "Lian Li software",
                Level = ll.Any ? Level.Warn : Level.Ok,
                Status = ll.Any ? "running: " + LianLiCheck.Describe(ll) : "not running",
                Hint = ll.Any ? "L-Connect and its services hold the fan screens." : null,
                ActionText = ll.Any ? "Close it…" : null,
                Action = () => { if (LianLiCheck.CheckNow()) recheckScreens?.Invoke(); },
            });

            // HWiNFO
            var source = sensors?.Source ?? SensorSource.Auto;
            string hwExe = HwInfoExe();
            bool hwRun = HwInfoRunning;
            bool shm = sensors?.HwInfoState?.StartsWith("connected") == true;
            var hw = new Item { Name = "HWiNFO" };
            if (source == SensorSource.Lhm)
            { hw.Level = Level.Info; hw.Status = hwRun ? "running (not used: Sensors from = built-in)" : "not used (Sensors from = built-in)"; }
            else if (shm)
            { hw.Level = Level.Ok; hw.Status = "running, shared memory connected"; }
            else if (hwRun)
            {
                hw.Level = Level.Warn; hw.Status = "running, but shared memory is off";
                hw.Hint = "HWiNFO → Sensor settings → Main Settings → tick Shared Memory Support (free version: re-enable every 12 h).";
                hw.ActionText = "How to…"; hw.Action = () => OpenUrl(AppInfo.Website + "#hwinfo-sensors-recommended");
            }
            else
            {
                hw.Level = source == SensorSource.HwInfo ? Level.Warn : Level.Info;
                hw.Status = hwExe == null ? "not installed" : "not running";
                hw.Hint = source == SensorSource.HwInfo
                    ? "Sensors from = HWiNFO only: the gauges show -- until HWiNFO runs with shared memory on."
                    : "Optional. Without it FanLCD uses its built-in sensors (no PSU / some motherboard readings).";
                if (hwExe != null) { hw.ActionText = "Start HWiNFO"; hw.Action = () => Start(hwExe); }
                else { hw.ActionText = "Get HWiNFO"; hw.Action = () => OpenUrl("https://www.hwinfo.com/download/"); }
            }
            list.Add(hw);

            // FanControl
            string fcExe = FanControlExe();
            bool fcRun = FanControlRunning;
            var fc = new Item { Name = "FanControl" };
            if (fcRun) { fc.Level = Level.Ok; fc.Status = "running"; fc.Hint = "Lian Li fans need the FanControl.LianLi plugin (github.com/lewisgibson/FanControl.LianLi)."; }
            else if (fcExe != null)
            {
                fc.Level = Level.Warn; fc.Status = "installed, not running";
                fc.Hint = "FanLCD only drives the screens. FanControl controls the fan speeds; Lian Li fans need the FanControl.LianLi plugin.";
                fc.ActionText = "Start FanControl"; fc.Action = () => Start(fcExe);
            }
            else
            {
                fc.Level = Level.Info; fc.Status = "not installed";
                fc.Hint = "Recommended for fan speeds (FanLCD only drives the screens). Lian Li fans need the FanControl.LianLi plugin.";
                fc.ActionText = "Get FanControl"; fc.Action = () => OpenUrl("https://getfancontrol.com/");
            }
            list.Add(fc);
            return list;
        }

        /// <summary>Things worth a heads-up at start (HWiNFO needed but missing, FanControl installed but not running).</summary>
        public static string StartupWarnings(SensorHub sensors)
        {
            var w = new List<string>();
            var source = sensors?.Source ?? SensorSource.Auto;
            bool shm = sensors?.HwInfoState?.StartsWith("connected") == true;
            if (source == SensorSource.HwInfo && !shm)
                w.Add(HwInfoRunning ? "HWiNFO is running but its shared memory is off." : "HWiNFO isn't running (Sensors from = HWiNFO only).");
            if (!FanControlRunning && FanControlExe() != null)
                w.Add("FanControl is installed but not running.");
            return string.Join(" ", w);
        }
    }

    /// <summary>"System check" window: one row per item with a status dot and an action button.</summary>
    internal sealed class SystemCheckForm : Form
    {
        readonly Func<List<SystemCheck.Item>> _run;
        readonly TableLayoutPanel _grid;
        readonly Palette _p;
        readonly Timer _timer = new Timer { Interval = 3000 };

        public SystemCheckForm(Func<List<SystemCheck.Item>> run)
        {
            _run = run;
            _p = Palette.Current();
            Text = AppInfo.Name + " — system check";
            Icon = AppIcon.Get();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = _p.Window; ForeColor = _p.Text;
            ClientSize = new Size(720, 420);
            HandleCreated += (s, e) => Ui.TitleBar(this, _p.Dark);

            var title = new Label { Text = "System check", Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(24, 16) };
            var sub = new Label { Text = "What FanLCD works with. Updates every few seconds; nothing is changed unless you click a button.", AutoSize = true, Location = new Point(26, 50), Tag = "muted" };
            _grid = new TableLayoutPanel { Location = new Point(24, 84), Size = new Size(672, 270), ColumnCount = 3, AutoScroll = true };
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            var close = new PrimaryButton("Close", _p) { Location = new Point(24, 368) };
            close.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { title, sub, _grid, close });
            Ui.Style(this, _p);
            Fill();
            _timer.Tick += (s, e) => Fill();
            _timer.Start();
            FormClosed += (s, e) => _timer.Dispose();
        }

        void Fill()
        {
            List<SystemCheck.Item> items;
            try { items = _run(); } catch (Exception e) { Log.Warn("System check: " + e.Message); return; }
            _grid.SuspendLayout();
            _grid.Controls.Clear();
            _grid.RowStyles.Clear();
            foreach (var it in items)
            {
                Color dot = it.Level == SystemCheck.Level.Ok ? _p.Good : it.Level == SystemCheck.Level.Warn ? Color.FromArgb(0xF5, 0xA5, 0x24) : _p.Bad;
                var name = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 10f), Margin = new Padding(0, 10, 0, 0), ForeColor = _p.Text };
                var status = new Label
                {
                    Text = it.Status + (string.IsNullOrEmpty(it.Hint) ? "" : "\n" + it.Hint),
                    AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(0, 10, 0, 6), ForeColor = _p.Muted,
                };
                Control action = new Label { Text = "", AutoSize = true };
                if (it.ActionText != null && it.Action != null)
                {
                    var b = new Button { Text = it.ActionText, AutoSize = true, Margin = new Padding(0, 6, 0, 0), FlatStyle = FlatStyle.Flat, BackColor = _p.Card, ForeColor = _p.Text, Cursor = Cursors.Hand };
                    b.FlatAppearance.BorderColor = _p.Border;
                    var a = it.Action;
                    b.Click += (s, e) => { a(); Fill(); };
                    action = b;
                }
                // coloured status dot in front of the name
                name.Text = it.Name;
                name.Margin = new Padding(4, 0, 0, 0);
                var dotBox = new PictureBox { Image = Dot(dot), Size = new Size(12, 12), Margin = new Padding(0, 4, 0, 0) };
                var cell = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
                cell.Controls.Add(dotBox);
                cell.Controls.Add(name);
                _grid.Controls.Add(cell);
                _grid.Controls.Add(status);
                _grid.Controls.Add(action);
            }
            _grid.ResumeLayout();
        }

        static Bitmap Dot(Color c)
        {
            var b = new Bitmap(12, 12);
            using (var g = Graphics.FromImage(b))
            using (var br = new SolidBrush(c))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(br, 1, 1, 10, 10);
            }
            return b;
        }
    }
}
