using System;
using System.IO;
using System.Linq;
using System.Text;

namespace FanLCD.Util
{
    /// <summary>Tiny thread-safe file logger (rotates at 2 MB). Also echoes to an optional sink.</summary>
    public static class Log
    {
        static readonly object Sync = new object();
        static string _file;
        public static bool Verbose { get; set; } = true;
        public static Action<string> Echo { get; set; }

        /// <summary>Folder name under %ProgramData% (set before Init).</summary>
        public static string AppFolder { get; set; } = "FanLCD";

        public static string DataDirectory
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppFolder);
                if (!Directory.Exists(dir))
                {
                    try { Directory.CreateDirectory(dir); } catch { }
                    try { GrantUsersModify(dir); } catch { /* not available on every runtime */ }
                }
                return dir;
            }
        }

        // Kept in its own method: on .NET (Core) builds of FanControl this API does not exist, and the
        // resulting MissingMethodException must be thrown (and caught) at this call, not when JIT-ing the caller.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void GrantUsersModify(string dir)
        {
            // FanControl may run as a service (SYSTEM); let normal users edit the settings file.
            var sec = Directory.GetAccessControl(dir);
            sec.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null),
                System.Security.AccessControl.FileSystemRights.Modify,
                System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                System.Security.AccessControl.PropagationFlags.None,
                System.Security.AccessControl.AccessControlType.Allow));
            Directory.SetAccessControl(dir, sec);
        }

        public static void Init(string fileName)
        {
            lock (Sync) { _file = Path.Combine(DataDirectory, fileName); }
        }

        public static void Info(string msg) => Write("INFO ", msg);
        public static void Warn(string msg) => Write("WARN ", msg);
        public static void Error(string msg) => Write("ERROR", msg);
        public static void Debug(string msg) { if (Verbose) Write("DEBUG", msg); }

        static void Write(string level, string msg)
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {msg}";
            try { Echo?.Invoke(line); } catch { }
            lock (Sync)
            {
                if (_file == null) return;
                try
                {
                    var fi = new FileInfo(_file);
                    if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                    {
                        string old = _file + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(_file, old);
                    }
                    File.AppendAllText(_file, line + Environment.NewLine, Encoding.UTF8);
                }
                catch { /* logging must never break fan control */ }
            }
        }

        /// <summary>Names of running L-Connect processes (they must not run alongside the plugin).</summary>
        public static string[] RunningLConnect()
        {
            try
            {
                return System.Diagnostics.Process.GetProcesses()
                    .Select(p => { try { return p.ProcessName; } catch { return ""; } })
                    .Where(n => n.StartsWith("L-Connect", StringComparison.OrdinalIgnoreCase) ||
                                n.StartsWith("LConnect", StringComparison.OrdinalIgnoreCase))
                    .Distinct().ToArray();
            }
            catch { return new string[0]; }
        }

        public static string Hex(byte[] data, int offset, int count)
        {
            var sb = new StringBuilder(count * 3);
            for (int i = 0; i < count && offset + i < data.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[offset + i].ToString("x2"));
            }
            return sb.ToString();
        }
    }
}
