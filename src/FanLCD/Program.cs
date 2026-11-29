using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// FanLCD: tray app that drives the LCD screens of Lian Li TL / SL wireless fans without L-Connect.
    /// Settings: %ProgramData%\FanLCD\FanLCD.ini   Log: FanLCD.log in the same folder.
    /// </summary>
    internal static class Program
    {
        const string TaskName = AppInfo.Name;


        [STAThread]
        static int Main(string[] args)
        {
            return Run(args);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            Log.AppFolder = AppInfo.Folder;
            Log.Init("FanLCD.log");
            AppInfo.MigrateOldSettings();
            string cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (cmd == "--install-startup") return InstallStartup(true) ? 0 : 1;
            if (cmd == "--uninstall-startup") return InstallStartup(false) ? 0 : 1;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (cmd == "--exit") return AppControl.ExitRunning();
            Log.Info($"{AppInfo.Name} {AppInfo.Version} starting from {Application.ExecutablePath}");

            bool firstRun = !File.Exists(AppSettings.DefaultPath);

            using (var mutex = new Mutex(true, @"Global\FanLCD", out bool first))
            {
                if (!first)
                {
                    // Already running: bring up its settings window instead of starting twice.
                    Log.Info("Already running; asking it to show its settings");
                    if (!AppControl.ShowRunning())
                        MessageBox.Show(AppInfo.Name + " is already running (see the tray icon next to the clock).", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                MigrateStartupTask();
                // L-Connect / Lian Li services hold the screens: offer to close them before opening the screens.
                try { LianLiCheck.CheckAtStart(); } catch (Exception e) { Log.Warn("Lian Li check: " + e.Message); }
                Application.ThreadException += (s, e) => Log.Error("UI: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("Unhandled: " + e.ExceptionObject);
                using (var app = new TrayApp(cmd == "--list-sensors", firstRun))
                    Application.Run(app);
            }
            return 0;
        }

        /// <summary>Startup tasks of the earlier names point at exes that no longer exist; move them to FanLCD.</summary>
        static void MigrateStartupTask()
        {
            try
            {
                bool had = false;
                foreach (var old in AppInfo.OldTaskNames)
                    if (StartupInstalled(old)) { had = true; Schtasks($"/Delete /TN \"{old}\" /F", "delete old " + old); }
                if (had && !StartupInstalled()) InstallStartup(true);
            }
            catch (Exception e) { Log.Warn("Startup task migration: " + e.Message); }
        }

        internal static bool StartupInstalled(string name = TaskName)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{name}\"")
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                p.WaitForExit(5000);
                return p.ExitCode == 0;
            }
            catch { return false; }
        }

        internal static bool InstallStartup(bool install, string exe = null)
        {
            exe = exe ?? Application.ExecutablePath;
            string args = install
                ? $"/Create /TN \"{TaskName}\" /TR \"\\\"{exe}\\\"\" /SC ONLOGON /RL HIGHEST /DELAY 0000:20 /F"
                : $"/Delete /TN \"{TaskName}\" /F";
            return Schtasks(args, install ? "create" : "delete");
        }

        static bool Schtasks(string args, string what)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                Log.Info($"schtasks {what}: exit {p.ExitCode} {output.Trim()}");
                return p.ExitCode == 0;
            }
            catch (Exception e)
            {
                Log.Error("schtasks failed: " + e.Message);
                return false;
            }
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        readonly NotifyIcon _icon;
        readonly ContextMenuStrip _menu;
        readonly System.Windows.Forms.Timer _watch;
        readonly List<ScreenWorker> _workers = new List<ScreenWorker>();
        AppSettings _settings;
        SensorHub _sensors;
        DateTime _iniStamp;
        DateTime? _identifyUntil;

        readonly EventWaitHandle _exitEvent;
        readonly RegisteredWaitHandle _exitWait;
        readonly EventWaitHandle _showEvent;
        readonly RegisteredWaitHandle _showWait;
        bool _noScreensShown, _quietScan;
        DateTime _lastScan = DateTime.UtcNow;

        public TrayApp(bool listSensors, bool firstRun = false)
        {
            // The installer / uninstaller asks a running copy to exit through this event.
            try
            {
                _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppControl.ExitEventName);
                var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
                _exitWait = ThreadPool.RegisterWaitForSingleObject(_exitEvent, (o, t) => ui.Post(_ => { Log.Info("Asked to exit (setup/uninstall)"); ExitThread(); }, null), null, -1, true);
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppControl.ShowEventName);
                _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (o, t) => ui.Post(_ => OpenSettings(), null), null, -1, false);
            }
            catch (Exception e) { Log.Warn("Exit event: " + e.Message); }

            _menu = new ContextMenuStrip();
            _icon = new NotifyIcon { Icon = AppIcon.Tray(), Text = AppInfo.Name, Visible = true, ContextMenuStrip = _menu };
            _menu.Opening += (s, e) => BuildMenu();
            _icon.DoubleClick += (s, e) => OpenSettings();

            try
            {
                StartAll(false);
                if (listSensors) ListSensors();
            }
            catch (Exception e)
            {
                Log.Error("Start failed: " + e);
                _icon.ShowBalloonTip(8000, AppInfo.Name, "Start failed: " + e.Message, ToolTipIcon.Error);
            }

            if (firstRun)
            {
                _icon.ShowBalloonTip(8000, AppInfo.Name, "FanLCD runs in the tray. Set up your screens in the window that opens; double-click the tray icon to come back.", ToolTipIcon.Info);
                var once = new System.Windows.Forms.Timer { Interval = 1500 };
                once.Tick += (s, e) => { once.Stop(); once.Dispose(); OpenSettings(); };
                once.Start();
            }

            // Heads-up about HWiNFO / FanControl, after a grace period so programs that start at logon have time to come up.
            _icon.BalloonTipClicked += (s, e) => { var a = _balloonClick ?? OpenSystemCheck; _balloonClick = null; a(); };
            _icon.BalloonTipClosed += (s, e) => _balloonClick = null;

            // A single, friendly Ko-fi note after a week of use. Never repeated.
            var kofi = new System.Windows.Forms.Timer { Interval = 10 * 60 * 1000 };
            kofi.Tick += (s, e) => { kofi.Stop(); kofi.Dispose(); MaybeAskForSupport(); };
            kofi.Start();
            // Update check: a minute after start, then about once a day (only if turned on).
            var upd = new System.Windows.Forms.Timer { Interval = 60 * 1000 };
            upd.Tick += (s, e) => { upd.Interval = 60 * 60 * 1000; if (Updater.DueForAutoCheck()) CheckForUpdates(false); };
            upd.Start();
            var heads = new System.Windows.Forms.Timer { Interval = 45000 };
            heads.Tick += (s, e) => { heads.Stop(); heads.Dispose(); StartupHeadsUp(); };
            heads.Start();

            _watch = new System.Windows.Forms.Timer { Interval = 2000 };
            _watch.Tick += (s, e) => OnTimer();
            _watch.Start();
        }

        /// <summary>
        /// (Re)applies settings. Screens that are already running only get new settings (instant);
        /// new screens are opened, vanished ones stopped. Nothing is re-initialised needlessly.
        /// </summary>
        void StartAll(bool identify)
        {
            var newSettings = AppSettings.Load();
            Log.Verbose = newSettings.Verbose;
            _iniStamp = File.GetLastWriteTimeUtc(newSettings.FilePath);
            if (_sensors == null || _settings == null || _settings.GpuHint != newSettings.GpuHint || _settings.Motherboard != newSettings.Motherboard || _settings.Source != newSettings.Source)
            {
                StopWorkers(); // they hold the old sensor hub
                _sensors?.Dispose();
                _sensors = new SensorHub(newSettings.GpuHint, newSettings.Motherboard, newSettings.Source);
            }
            _settings = newSettings;

            var devices = LcdDevice.Enumerate();
            if (_workers.Count == 0 || devices.Count != _workers.Count)
                Log.Info($"==== {devices.Count} LCD(s) found: {string.Join(", ", devices.Select(d => d.serial))} ====");
            _lastScan = DateTime.UtcNow;
            if (devices.Count == 0 && !_quietScan)
            {
                if (!_noScreensShown)
                {
                    _noScreensShown = true; // once per start; after that the tray keeps rescanning quietly
                    var t = new System.Windows.Forms.Timer { Interval = 500 };
                    t.Tick += (s, e) => { t.Stop(); t.Dispose(); ShowNoScreens(); };
                    t.Start();
                }
                else
                    _icon.ShowBalloonTip(6000, AppInfo.Name, "No fan screens found. Right-click the tray icon → Check for Lian Li software.", ToolTipIcon.Warning);
            }

            foreach (var gone in _workers.Where(w => devices.All(d => d.serial != w.Serial)).ToList())
            {
                gone.Stop();
                _workers.Remove(gone);
            }

            int index = 0;
            foreach (var (serial, info, pid) in devices)
            {
                var s = _settings.Screens.FirstOrDefault(x => x.Serial == serial);
                if (s == null)
                {
                    s = new ScreenSettings { Name = "unconfigured", Serial = serial, Mode = ScreenMode.Clock };
                    Log.Info($"LCD {serial} has no [screen] section; showing the clock. Add serial = {serial} to a section.");
                }
                if (identify)
                {
                    s = s.Clone();
                    s.Mode = ScreenMode.Test;
                }
                var existing = _workers.FirstOrDefault(w => w.Serial == serial);
                if (existing != null) existing.Apply(s, _settings);
                else
                {
                    var w = new ScreenWorker(s, _settings, _sensors, index, info, pid);
                    _workers.Add(w);
                    w.Start();
                }
                index++;
            }
            foreach (var s in _settings.Screens.Where(x => devices.All(d => d.serial != x.Serial)))
                Log.Warn($"[{s.Name}] serial {s.Serial} not connected");
        }

        void StopWorkers()
        {
            foreach (var w in _workers) w.Stop();
            _workers.Clear();
        }

        void OnTimer()
        {
            try
            {
                if (_identifyUntil.HasValue && DateTime.UtcNow > _identifyUntil.Value)
                {
                    _identifyUntil = null;
                    StartAll(false);
                    return;
                }
                if (_settings != null && File.Exists(_settings.FilePath) && File.GetLastWriteTimeUtc(_settings.FilePath) != _iniStamp && !_identifyUntil.HasValue)
                {
                    Log.Info("Settings file changed, applying");
                    Thread.Sleep(300); // let the editor finish writing
                    StartAll(false);
                }
                // No screens yet: look again every 10 s (receiver plugged in later, L-Connect closed, ...)
                if (_workers.Count == 0 && DateTime.UtcNow - _lastScan > TimeSpan.FromSeconds(10))
                {
                    _quietScan = true;
                    try { StartAll(false); } finally { _quietScan = false; }
                    if (_workers.Count > 0) _icon.ShowBalloonTip(4000, AppInfo.Name, $"{_workers.Count} fan screen(s) found.", ToolTipIcon.Info);
                }
                _icon.Text = Truncate(AppInfo.Name + " - " + (_workers.Count == 0 ? "no fan screens found" : string.Join(" | ", _workers.Select(w => w.Status))), 63);
            }
            catch (Exception e) { Log.Error("Timer: " + e.Message); }
        }

        static string Truncate(string s, int n) => s.Length <= n ? s : s.Substring(0, n);

        void BuildMenu()
        {
            _menu.Items.Clear();
            foreach (var w in _workers)
                _menu.Items.Add(new ToolStripMenuItem($"{w.Settings.Name}: {w.Status}") { Enabled = false });
            if (_workers.Count == 0) _menu.Items.Add(new ToolStripMenuItem("No screens") { Enabled = false });
            _menu.Items.Add(new ToolStripSeparator());
            if (Updater.Available != null)
                _menu.Items.Add(new ToolStripMenuItem($"Update to {Updater.Available.Version.ToString(3)} available…", null, (s, e) => ShowUpdate(Updater.Available)) { Font = new Font(_menu.Font, FontStyle.Bold) });
            _menu.Items.Add("System check…", null, (s, e) => OpenSystemCheck());
            _menu.Items.Add("Identify screens (20 s)", null, (s, e) => { _identifyUntil = DateTime.UtcNow.AddSeconds(20); StartAll(true); });
            _menu.Items.Add(new ToolStripMenuItem("Settings…", null, (s, e) => OpenSettings()) { Font = new Font(_menu.Font, FontStyle.Bold) });
            _menu.Items.Add("Edit settings file (advanced)…", null, (s, e) => EditSettings());
            _menu.Items.Add("Reload settings", null, (s, e) => StartAll(false));
            _menu.Items.Add("List sensors…", null, (s, e) => ListSensors());
            _menu.Items.Add("Check for Lian Li software…", null, (s, e) => { if (LianLiCheck.CheckNow()) StartAll(false); });
            _menu.Items.Add("Open log folder", null, (s, e) => Process.Start("explorer.exe", Log.DataDirectory));
            var startup = new ToolStripMenuItem("Start with Windows") { Checked = Program.StartupInstalled() };
            startup.Click += (s, e) =>
            {
                bool ok = Program.InstallStartup(!startup.Checked);
                if (!ok) MessageBox.Show("Could not change the startup task; see the log.", AppInfo.Name);
            };
            _menu.Items.Add(startup);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add($"About {AppInfo.Name} {AppInfo.Version}…", null, (s, e) => About());
            _menu.Items.Add("Check for updates…", null, (s, e) => CheckForUpdates(true));
            var auto = new ToolStripMenuItem("Check for updates automatically") { Checked = Updater.AutoCheck };
            auto.Click += (s, e) => Updater.AutoCheck = !Updater.AutoCheck;
            _menu.Items.Add(auto);
            _menu.Items.Add("Support FanLCD (Ko-fi)…", null, (s, e) => OpenUrl(AppInfo.SupportUrl));
            var uninstaller = AppControl.Uninstaller;
            if (uninstaller != null) _menu.Items.Add("Uninstall FanLCD…", null, (s, e) => { try { Process.Start(new ProcessStartInfo(uninstaller) { UseShellExecute = true }); } catch (Exception ex) { Log.Error("Uninstall: " + ex.Message); } });
            _menu.Items.Add("Exit", null, (s, e) => ExitThread());
        }

        Action _balloonClick;
        UpdateForm _updateForm;

        /// <summary>Asks GitHub for a newer release. manual = from the menu: always report the result.</summary>
        void CheckForUpdates(bool manual)
        {
            Updater.CheckAsync((r, err) =>
            {
                if (err != null) { if (manual) MessageBox.Show("Could not check for updates:\n" + Updater.Describe(err) + "\n\nIf a firewall or antivirus (e.g. Bitdefender) asks about FanLCD, allow it to reach github.com.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (r == null) { if (manual) MessageBox.Show($"You have the latest version ({AppInfo.Version}).", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                if (manual) { ShowUpdate(r); return; }
                if (Updater.IsSkipped(r)) return;
                _balloonClick = () => ShowUpdate(r);
                _icon.ShowBalloonTip(15000, $"{AppInfo.Name} {r.Version.ToString(3)} is available", "Click here to see what's new and update.", ToolTipIcon.Info);
            });
        }

        void ShowUpdate(Updater.Release r)
        {
            if (_updateForm != null && !_updateForm.IsDisposed) { _updateForm.Activate(); return; }
            _updateForm = new UpdateForm(r);
            _updateForm.Show();
        }

        void MaybeAskForSupport()
        {
            try
            {
                string dir = Log.DataDirectory;
                string since = Path.Combine(dir, "first-run.txt"), asked = Path.Combine(dir, "support-note-shown.txt");
                if (File.Exists(asked)) return;
                if (!File.Exists(since)) { File.WriteAllText(since, DateTime.UtcNow.ToString("o")); return; }
                if (DateTime.UtcNow - File.GetCreationTimeUtc(since) < TimeSpan.FromDays(7)) return;
                if (_workers.Count == 0) return; // only when it's actually working for them
                File.WriteAllText(asked, DateTime.UtcNow.ToString("o"));
                _balloonClick = () => OpenUrl(AppInfo.SupportUrl);
                _icon.ShowBalloonTip(15000, "Enjoying FanLCD?",
                    "FanLCD is free and made in spare time. If it works well for you, a coffee on Ko-fi is a great way to say thanks. " +
                    "Click here (this note won't show again).", ToolTipIcon.Info);
            }
            catch (Exception e) { Log.Debug("Support note: " + e.Message); }
        }

        SystemCheckForm _check;

        void OpenSystemCheck()
        {
            if (_check != null && !_check.IsDisposed) { _check.Activate(); return; }
            _check = new SystemCheckForm(() => SystemCheck.Run(_sensors, _workers.Count, () => StartAll(false)));
            _check.Show();
        }

        void StartupHeadsUp()
        {
            try
            {
                string w = SystemCheck.StartupWarnings(_sensors);
                if (string.IsNullOrEmpty(w)) return;
                Log.Info("Startup check: " + w);
                _icon.ShowBalloonTip(10000, AppInfo.Name, w + " Click for the system check.", ToolTipIcon.Warning);
            }
            catch (Exception e) { Log.Warn("Startup check: " + e.Message); }
        }

        void ShowNoScreens()
        {
            using (var f = new NoScreensForm())
            {
                f.ShowDialog();
                if (f.Result == NoScreensForm.Choice.CheckLianLi) { LianLiCheck.CheckNow(); StartAll(false); }
                else if (f.Result == NoScreensForm.Choice.Retry) { _noScreensShown = false; StartAll(false); }
            }
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception e) { Log.Warn("Open " + url + ": " + e.Message); }
        }

        void About()
        {
            var r = MessageBox.Show(
                $"{AppInfo.Name} {AppInfo.Version}\n{AppInfo.Tagline}\n\n" +
                "Independent community tool, not affiliated with or endorsed by Lian Li.\n" +
                "The code was written with AI assistance and uses a reverse-engineered USB protocol. " +
                "It has been tested on one PC only. Use at your own risk; no warranty.\n\n" +
                $"Project page: {AppInfo.Website}\nSupport the project: {AppInfo.SupportUrl}\n\n" +
                "Open the project page?",
                AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes) try { Process.Start(new ProcessStartInfo(AppInfo.Website) { UseShellExecute = true }); } catch { }
        }

        SettingsForm _form;

        void OpenSettings()
        {
            if (_form != null && !_form.IsDisposed) { _form.Activate(); return; }
            try
            {
                var copy = AppSettings.Load(); // edit a fresh copy; saving rewrites the file and triggers a reload
                var serials = LcdDevice.Enumerate().Select(d => d.serial).ToList();
                _form = new SettingsForm(copy, _sensors, serials,
                    () => { _identifyUntil = DateTime.UtcNow.AddSeconds(20); StartAll(true); },
                    () => { _identifyUntil = null; StartAll(false); },
                    OpenSystemCheck);
                _form.Show();
            }
            catch (Exception e)
            {
                Log.Error("Settings window: " + e);
                MessageBox.Show("Could not open settings: " + e.Message, AppInfo.Name);
            }
        }

        void EditSettings()
        {
            try { Process.Start("notepad.exe", $"\"{AppSettings.DefaultPath}\""); }
            catch (Exception e) { Log.Error(e.Message); }
        }

        void ListSensors()
        {
            try
            {
                string path = Path.Combine(Log.DataDirectory, "sensors.txt");
                File.WriteAllText(path, _sensors?.Dump() ?? "Sensors not available");
                Process.Start("notepad.exe", $"\"{path}\"");
            }
            catch (Exception e) { Log.Error("List sensors: " + e.Message); }
        }

        protected override void ExitThreadCore()
        {
            _watch?.Stop();
            StopWorkers();
            _sensors?.Dispose();
            _icon.Visible = false;
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _icon.Dispose(); _menu.Dispose(); _watch?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
