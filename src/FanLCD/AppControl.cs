using System;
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
    /// Talking to an already running FanLCD (used by a second start and by the setup program),
    /// and the setup program's uninstaller.
    /// </summary>
    internal static class AppControl
    {
        public const string ExitEventName = @"Global\FanLCD-exit";
        public const string ShowEventName = @"Global\FanLCD-show";

        static string ExeDir => Path.GetDirectoryName(Application.ExecutablePath);

        /// <summary>Inno Setup's uninstaller next to the exe, if FanLCD was installed with the setup program.</summary>
        public static string Uninstaller =>
            Directory.Exists(ExeDir) ? Directory.GetFiles(ExeDir, "unins*.exe").OrderBy(f => f).FirstOrDefault() : null;

        static bool Signal(string name)
        {
            try { using (var ev = EventWaitHandle.OpenExisting(name)) { ev.Set(); return true; } }
            catch { return false; }
        }

        /// <summary>A second start: ask the running copy to open its settings window.</summary>
        public static bool ShowRunning() => Signal(ShowEventName);

        /// <summary>"FanLCD.exe --exit": ask a running copy to close and wait until it has (used by setup / uninstall).</summary>
        public static int ExitRunning()
        {
            bool signalled = Signal(ExitEventName);
            int self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("FanLCD").Where(p => p.Id != self))
                try { p.WaitForExit(signalled ? 10000 : 2000); } catch { }
            return 0;
        }
    }

    /// <summary>Shown when FanLCD starts and finds no fan screens.</summary>
    internal sealed class NoScreensForm : Form
    {
        public enum Choice { Close, Retry, CheckLianLi }
        public Choice Result { get; private set; } = Choice.Close;

        public NoScreensForm()
        {
            var p = Palette.Current();
            Text = AppInfo.Name + " — no fan screens found";
            Icon = AppIcon.Get();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = p.Window; ForeColor = p.Text;
            ClientSize = new Size(600, 420);
            TopMost = true;
            HandleCreated += (s, e) => Ui.TitleBar(this, p.Dark);

            var title = new Label { Text = "No fan screens found", Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(24, 18) };
            var text = new Label
            {
                Location = new Point(24, 58), Size = new Size(552, 260), Tag = "muted",
                Text =
                    "FanLCD looks for Lian Li TL / SL Wireless LCD fan screens on USB and didn't find any. Common reasons:\n\n" +
                    "•  L-Connect or a Lian Li service is running and holds the screens.\n" +
                    "    → Click \"Check for Lian Li software\".\n\n" +
                    "•  The fans' wireless receiver / Lian Li USB hub isn't connected, or the fans have no power.\n" +
                    "    → Check the USB cable to the motherboard header and the fan power.\n\n" +
                    "•  The screens are still starting up after boot or after unplugging.\n" +
                    "    → Wait a few seconds and click \"Try again\".\n\n" +
                    "•  Your fans are a model FanLCD doesn't support yet (only TL / SL Wireless LCD).\n\n" +
                    "FanLCD keeps running in the tray and checks again every 10 seconds, so screens that appear later are picked up automatically.",
            };
            var check = new PrimaryButton("Check for Lian Li software", p) { Location = new Point(24, 362) };
            var retry = new Button { Text = "Try again", AutoSize = true, Location = new Point(240, 364) };
            var log = new Button { Text = "Open log folder", AutoSize = true, Location = new Point(340, 364) };
            var close = new Button { Text = "Close", AutoSize = true, Location = new Point(480, 364), DialogResult = DialogResult.Cancel };
            check.Click += (s, e) => { Result = Choice.CheckLianLi; DialogResult = DialogResult.OK; };
            retry.Click += (s, e) => { Result = Choice.Retry; DialogResult = DialogResult.OK; };
            log.Click += (s, e) => { try { Process.Start("explorer.exe", Log.DataDirectory); } catch { } };
            Controls.AddRange(new Control[] { title, text, check, retry, log, close });
            CancelButton = close;
            Ui.Style(this, p);
        }
    }
}
