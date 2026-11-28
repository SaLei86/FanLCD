using System;
using System.IO;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>Product name and data locations. FanLCD is an independent tool; it is not made by or
    /// affiliated with Lian Li. Brand names are only used to say which hardware it works with.</summary>
    internal static class AppInfo
    {
        public const string Name = "FanLCD";
        public const string Tagline = "Gauges for Lian Li TL / SL wireless LCD fan screens";
        public const string Folder = "FanLCD";
        public const string Website = "https://github.com/SaLei86/FanLCD";
        public const string SupportUrl = "https://ko-fi.com/salei18509";
        public static string Version => typeof(AppInfo).Assembly.GetName().Version.ToString(3);            // %ProgramData%\FanLCD
        public static readonly string[] OldTaskNames = { "LianLiLcd", "FanDial" };

        /// <summary>First start: copies settings and themes from the earlier names (FanDial, LianLiLcd).</summary>
        public static void MigrateOldSettings()
        {
            try
            {
                string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string newIni = Path.Combine(Log.DataDirectory, "FanLCD.ini");
                if (!File.Exists(newIni))
                {
                    foreach (var old in new[] { Path.Combine(pd, "FanDial", "FanDial.ini"), Path.Combine(pd, "LianLiWireless", "LianLiLcd.ini") })
                        if (File.Exists(old)) { File.Copy(old, newIni); Log.Info($"Copied settings from {old}"); break; }
                    // FanDial themes: copied once; Themes.Reload moves them into free slots.
                    string oldThemes = Path.Combine(pd, "FanDial", "themes");
                    if (Directory.Exists(oldThemes))
                        foreach (var f in Directory.GetFiles(oldThemes, "*.fdtheme"))
                            File.Copy(f, Path.Combine(Themes.Folder, "imported-" + Path.GetFileName(f)), true);
                }
            }
            catch (Exception e) { Log.Warn("Settings migration: " + e.Message); }
        }
    }
}
