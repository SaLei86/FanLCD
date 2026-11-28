using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Windows.Forms;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Finds Lian Li software (L-Connect and its services) that would hold the fan screens,
    /// and offers to close it. Nothing is stopped or changed without the user clicking a button.
    /// </summary>
    internal static class LianLiCheck
    {
        static readonly string[] Patterns = { "l-connect", "lconnect", "lianli", "lian li", "lian-li", "lian_li" };
        static string DismissFile => Path.Combine(Log.DataDirectory, "lianli-warning-off.txt");

        public sealed class Found
        {
            public List<Process> Processes = new List<Process>();
            public List<ServiceController> Services = new List<ServiceController>(); // running or set to start automatically
            public bool Any => Processes.Count > 0 || Services.Count > 0;
        }

        static bool Matches(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.ToLowerInvariant();
            return Patterns.Any(p => s.Contains(p));
        }

        public static Found Detect()
        {
            var f = new Found();
            int self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                try { if (p.Id != self && Matches(p.ProcessName)) f.Processes.Add(p); }
                catch { }
            }
            try
            {
                foreach (var s in ServiceController.GetServices())
                {
                    try
                    {
                        if (!(Matches(s.ServiceName) || Matches(s.DisplayName))) continue;
                        if (s.Status != ServiceControllerStatus.Stopped || StartMode(s) == ServiceStartMode.Automatic) f.Services.Add(s);
                    }
                    catch { }
                }
            }
            catch (Exception e) { Log.Warn("Service check: " + e.Message); }
            return f;
        }

        public static bool Dismissed => File.Exists(DismissFile);

        /// <summary>Start type of a service, or null if it can't be read (kept separate so a missing API can't break callers).</summary>
        public static ServiceStartMode? StartMode(ServiceController s)
        {
            try { return ReadStartType(s); } catch { return null; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static ServiceStartMode ReadStartType(ServiceController s) => s.StartType;

        /// <summary>Checks at start; shows the warning if something is found. Returns true if anything was closed.</summary>
        public static bool CheckAtStart()
        {
            if (Dismissed) return false;
            var f = Detect();
            if (!f.Any) return false;
            Log.Info("Lian Li software found: " + Describe(f));
            using (var w = new LianLiWarningForm(f, showDontAsk: true))
                return w.ShowDialog() == DialogResult.OK;
        }

        /// <summary>From the tray menu: always shows the result.</summary>
        public static bool CheckNow()
        {
            var f = Detect();
            if (!f.Any)
            {
                MessageBox.Show("No Lian Li software or services are running. FanLCD can use the screens.", AppInfo.Name,
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            using (var w = new LianLiWarningForm(f, showDontAsk: false))
                return w.ShowDialog() == DialogResult.OK;
        }

        public static string Describe(Found f) =>
            string.Join(", ", f.Processes.Select(p => SafeName(p) + ".exe").Distinct()
                                .Concat(f.Services.Select(s => "service " + s.DisplayName)));

        static string SafeName(Process p) { try { return p.ProcessName; } catch { return "?"; } }

        public static void SetDismissed(bool off)
        {
            try
            {
                if (off) File.WriteAllText(DismissFile, "Delete this file to get the Lian Li software warning back.\r\n");
                else if (File.Exists(DismissFile)) File.Delete(DismissFile);
            }
            catch { }
        }

        /// <summary>Stops the services and closes the programs; optionally sets the services to "Manual" so they don't start with Windows.</summary>
        public static string Close(Found f, bool stopAutostart)
        {
            var report = new List<string>();
            // Watcher services restart the main service, so they go first.
            var ordered = f.Services.OrderBy(sv => (sv.ServiceName + sv.DisplayName).IndexOf("watch", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : 1).ToList();
            foreach (var s in ordered)
            {
                try
                {
                    if (stopAutostart)
                    {
                        RunSc($"config \"{s.ServiceName}\" start= demand");
                        report.Add($"Service \"{s.DisplayName}\" set to Manual (won't start with Windows).");
                    }
                    s.Refresh();
                    if (s.Status != ServiceControllerStatus.Stopped && s.Status != ServiceControllerStatus.StopPending)
                    {
                        s.Stop();
                        s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                    }
                    report.Add($"Service \"{s.DisplayName}\" stopped.");
                }
                catch (Exception e) { report.Add($"Service \"{s.DisplayName}\": {e.Message}"); }
            }
            foreach (var p in f.Processes)
            {
                string name = SafeName(p);
                try
                {
                    if (!p.HasExited) { p.CloseMainWindow(); if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(5000); } }
                    report.Add($"{name}.exe closed.");
                }
                catch (Exception e) { report.Add($"{name}.exe: {e.Message}"); }
            }
            Log.Info("Lian Li software closed: " + string.Join(" | ", report));
            return string.Join("\n", report);
        }

        static void RunSc(string args)
        {
            var p = Process.Start(new ProcessStartInfo("sc.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            p.WaitForExit(10000);
            if (p.ExitCode != 0) throw new InvalidOperationException("sc.exe " + args + " failed: " + p.StandardOutput.ReadToEnd().Trim());
        }
    }

    internal sealed class LianLiWarningForm : Form
    {
        public LianLiWarningForm(LianLiCheck.Found f, bool showDontAsk)
        {
            var p = Palette.Current();
            Text = AppInfo.Name + " — Lian Li software is running";
            Icon = AppIcon.Get();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = p.Window; ForeColor = p.Text;
            ClientSize = new Size(620, 430);
            TopMost = true;
            HandleCreated += (s, e) => Ui.TitleBar(this, p.Dark);

            var title = new Label { Text = "Lian Li software is running", Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(24, 18) };
            var text = new Label
            {
                Location = new Point(24, 58), Size = new Size(572, 92), Tag = "muted",
                Text = "L-Connect and its background service talk to the same USB screens as FanLCD. While they run, FanLCD usually " +
                       "can't open the screens (\"No LCD screens found\"), or the two fight over them.\n\n" +
                       "FanLCD can close them for you. Fan speeds and lighting then stay as they are, or are handled by FanControl " +
                       "with a Lian Li plugin. You can start L-Connect again at any time.",
            };
            var list = new ListBox { Location = new Point(24, 156), Size = new Size(572, 92), IntegralHeight = false };
            foreach (var pr in f.Processes) { try { list.Items.Add($"Program: {pr.ProcessName}.exe"); } catch { } }
            foreach (var s in f.Services)
            {
                var mode = LianLiCheck.StartMode(s);
                string state; try { state = $"{s.Status}, starts {(mode == ServiceStartMode.Automatic ? "with Windows" : mode?.ToString().ToLowerInvariant() ?? "?")}"; } catch { state = "?"; }
                list.Items.Add($"Service: {s.DisplayName} ({state})");
            }
            var autostart = new CheckBox
            {
                Text = "Also stop the services from starting with Windows (sets them to Manual; undo in the Windows Services app)",
                Location = new Point(24, 258), Size = new Size(572, 40), Checked = true, Visible = f.Services.Count > 0,
            };
            var dontAsk = new CheckBox { Text = "Don't warn me again", Location = new Point(24, 302), AutoSize = true, Visible = showDontAsk };
            var close = new PrimaryButton("Close them now", p) { Location = new Point(24, 360) };
            var ignore = new Button { Text = "Continue without closing", AutoSize = true, Location = new Point(190, 362), DialogResult = DialogResult.Cancel };
            close.Click += (s, e) =>
            {
                Cursor = Cursors.WaitCursor;
                string r = LianLiCheck.Close(f, autostart.Checked);
                Cursor = Cursors.Default;
                if (dontAsk.Checked) LianLiCheck.SetDismissed(true);
                MessageBox.Show(this, r + "\n\nIf L-Connect is also set to start with Windows by itself, turn that off in L-Connect's settings " +
                                      "or in Task Manager → Startup apps.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            };
            FormClosing += (s, e) => { if (DialogResult != DialogResult.OK && dontAsk.Checked) LianLiCheck.SetDismissed(true); };
            Controls.AddRange(new Control[] { title, text, list, autostart, dontAsk, close, ignore });
            CancelButton = ignore;
            Ui.Style(this, p);
            list.BackColor = p.Card;
        }
    }
}
