using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Loads the bundled libraries (LibreHardwareMonitor and friends) that are embedded in FanLCD.exe,
    /// so the download is a single file. Installed copies have them next to the exe.
    /// </summary>
    internal static class Deps
    {
        static readonly object Sync = new object();

        public static void Init() => AppDomain.CurrentDomain.AssemblyResolve += Resolve;

        static Assembly Resolve(object sender, ResolveEventArgs e)
        {
            string file = new AssemblyName(e.Name).Name + ".dll";
            try
            {
                string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, file);
                if (File.Exists(local)) return Assembly.LoadFrom(local);
                lock (Sync)
                {
                    using (var st = typeof(Deps).Assembly.GetManifestResourceStream("lib/" + file))
                    {
                        if (st == null) return null;
                        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                                                  AppInfo.Folder, "lib", AppInfo.Version);
                        Directory.CreateDirectory(dir);
                        string path = Path.Combine(dir, file);
                        if (!File.Exists(path) || new FileInfo(path).Length != st.Length)
                            using (var fs = File.Create(path)) st.CopyTo(fs);
                        return Assembly.LoadFrom(path);
                    }
                }
            }
            catch { return null; }
        }

        /// <summary>Writes all bundled libraries into a folder (used by the installer).</summary>
        public static void ExtractAll(string dir)
        {
            var asm = typeof(Deps).Assembly;
            foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith("lib/", StringComparison.Ordinal)))
                using (var st = asm.GetManifestResourceStream(name))
                using (var fs = File.Create(Path.Combine(dir, name.Substring(4))))
                    st.CopyTo(fs);
            using (var st = asm.GetManifestResourceStream("app.config"))
                if (st != null)
                    using (var fs = File.Create(Path.Combine(dir, "FanLCD.exe.config")))
                        st.CopyTo(fs);
        }
    }

    /// <summary>
    /// Install / update / uninstall. Installing copies FanLCD to Program Files, adds a Start menu shortcut,
    /// an "Apps &amp; features" entry and the "start with Windows" task. Settings stay in %ProgramData%\FanLCD.
    /// </summary>
    internal static class Installer
    {
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FanLCD";
        public const string ExitEventName = @"Global\FanLCD-exit";

        public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppInfo.Name);
        public static string InstalledExe => Path.Combine(InstallDir, "FanLCD.exe");
        static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppInfo.Name + ".lnk");
        static string PortableMarker => Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "portable.txt");

        public static bool IsInstalledCopy =>
            string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

        public static bool IsInstalled => File.Exists(InstalledExe);
        public static bool Portable => File.Exists(PortableMarker);

        static string InstalledVersion()
        {
            try { return FileVersionInfo.GetVersionInfo(InstalledExe).FileVersion; } catch { return null; }
        }

        /// <summary>
        /// Called when FanLCD runs from somewhere other than Program Files (e.g. Downloads).
        /// Returns true if this process should go on and run the app here.
        /// </summary>
        public static bool OfferInstall()
        {
            if (IsInstalledCopy || Portable) return true;
            string installed = IsInstalled ? InstalledVersion() : null;
            using (var f = new InstallForm(installed))
            {
                var r = f.ShowDialog();
                if (r == DialogResult.Yes)
                {
                    if (Install()) StartInstalled();
                    return false;
                }
                if (r == DialogResult.No)
                {
                    try { File.WriteAllText(PortableMarker, "FanLCD runs from this folder without installing. Delete this file to be offered the installer again.\r\n"); } catch { }
                    return true;
                }
                return false;
            }
        }

        public static void StartInstalled(string args = "")
        {
            try { Process.Start(new ProcessStartInfo(InstalledExe, args) { UseShellExecute = true, WorkingDirectory = InstallDir }); }
            catch (Exception e) { MessageBox.Show("Installed, but could not start FanLCD: " + e.Message, AppInfo.Name); }
        }

        /// <summary>Asks a running FanLCD to exit (and closes it if it doesn't).</summary>
        public static void StopRunning()
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(ExitEventName)) ev.Set();
            }
            catch { /* none running */ }
            int self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("FanLCD").Where(p => p.Id != self))
            {
                try { if (!p.WaitForExit(10000)) { p.Kill(); p.WaitForExit(3000); } } catch { }
            }
        }

        public static bool Install()
        {
            try
            {
                Log.Info($"Installing {AppInfo.Version} to {InstallDir}");
                StopRunning();
                Directory.CreateDirectory(InstallDir);
                CopyWithRetry(Application.ExecutablePath, InstalledExe);
                Deps.ExtractAll(InstallDir);
                CreateShortcut();
                WriteUninstallEntry();
                Program.InstallStartup(true, InstalledExe);
                Log.Info("Install done");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Install failed: " + e);
                MessageBox.Show("Installation failed: " + e.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        static void CopyWithRetry(string from, string to)
        {
            for (int i = 0; ; i++)
            {
                try { File.Copy(from, to, true); return; }
                catch (IOException) when (i < 20) { Thread.Sleep(500); }
            }
        }

        static void CreateShortcut()
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { ShortcutPath });
                var lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { InstalledExe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { InstallDir });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { AppInfo.Tagline });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { InstalledExe + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch (Exception e) { Log.Warn("Shortcut: " + e.Message); }
        }

        static void WriteUninstallEntry()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", AppInfo.Name);
                k.SetValue("DisplayVersion", AppInfo.Version);
                k.SetValue("Publisher", "FanLCD (community project)");
                k.SetValue("DisplayIcon", InstalledExe + ",0");
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("URLInfoAbout", AppInfo.Website);
                k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                long kb = new DirectoryInfo(InstallDir).GetFiles().Sum(f => f.Length) / 1024;
                k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
            }
        }

        public static void Uninstall(bool askFirst = true)
        {
            if (askFirst && MessageBox.Show("Uninstall FanLCD?\n\nThe screens keep their last picture until the fans lose power or another program takes over.",
                                            AppInfo.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            bool keepSettings = MessageBox.Show("Keep your settings and themes (C:\\ProgramData\\FanLCD) in case you install FanLCD again?",
                                                AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            StopRunning();
            Program.InstallStartup(false);
            try { File.Delete(ShortcutPath); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false); } catch { }
            string data = Log.DataDirectory;
            // The running exe can't delete itself: a short-lived cmd removes the folder once we've exited.
            string cmd = $"/c timeout /t 3 /nobreak >nul & rmdir /s /q \"{InstallDir}\"" + (keepSettings ? "" : $" & rmdir /s /q \"{data}\"");
            try { Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden }); }
            catch (Exception e) { Log.Warn("Cleanup: " + e.Message); }
            MessageBox.Show("FanLCD has been uninstalled.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>First-run dialog: install, run without installing, or cancel.</summary>
    internal sealed class InstallForm : Form
    {
        public InstallForm(string installedVersion)
        {
            Text = AppInfo.Name + " " + AppInfo.Version;
            Icon = AppIcon.Get();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(560, 300);

            bool update = installedVersion != null;
            var pic = new PictureBox { Image = AppIcon.Get().ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Left = 20, Top = 20, Width = 48, Height = 48 };
            var title = new Label { Text = update ? $"Update FanLCD {installedVersion} → {AppInfo.Version}" : "Install FanLCD", Font = new Font("Segoe UI", 14f, FontStyle.Bold), Left = 84, Top = 22, AutoSize = true };
            var text = new Label
            {
                Left = 84, Top = 62, Width = 450, Height = 150,
                Text = (update
                        ? "The running FanLCD is closed, updated and started again. Your settings and themes are kept.\n\n"
                        : "FanLCD will be installed to " + Installer.InstallDir + ", get a Start menu entry, and start " +
                          "automatically when you log in. Uninstall it any time from the tray menu or Windows Settings → Apps.\n\n") +
                       "FanLCD is an independent, AI-generated tool and is not affiliated with Lian Li. It talks to the fan " +
                       "screens over USB using a reverse-engineered protocol. Use it at your own risk."
            };
            var install = new Button { Text = update ? "Update" : "Install", DialogResult = DialogResult.Yes, Width = 120, Height = 32, Left = 84, Top = 240 };
            var portable = new Button { Text = "Run without installing", DialogResult = DialogResult.No, Width = 170, Height = 32, Left = 212, Top = 240 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 100, Height = 32, Left = 390, Top = 240 };
            Controls.AddRange(new Control[] { pic, title, text, install, portable, cancel });
            AcceptButton = install;
            CancelButton = cancel;
        }
    }
}
