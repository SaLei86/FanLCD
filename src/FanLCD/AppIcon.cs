using System;
using System.Drawing;
using System.Windows.Forms;

namespace FanLCD
{
    /// <summary>The app's own icon (original artwork, embedded in the exe).</summary>
    internal static class AppIcon
    {
        static Icon _large, _small;

        static Icon Load(Size size)
        {
            try
            {
                using (var st = typeof(AppIcon).Assembly.GetManifestResourceStream("app.ico"))
                    if (st != null) return new Icon(st, size);
            }
            catch { }
            return SystemIcons.Application;
        }

        /// <summary>Window icon.</summary>
        public static Icon Get() => _large ?? (_large = Load(new Size(32, 32)));

        /// <summary>Tray icon, matched to the DPI's small-icon size.</summary>
        public static Icon Tray() => _small ?? (_small = Load(SystemInformation.SmallIconSize));
    }
}
