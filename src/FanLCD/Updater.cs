using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>
    /// Update check against the project's GitHub releases. The only network request FanLCD makes:
    /// it asks api.github.com for the latest release (no data about you or your PC is sent),
    /// and downloads the setup only when you click "Update now". Can be turned off.
    /// </summary>
    internal static class Updater
    {
        public sealed class Release
        {
            public Version Version;
            public string Tag, PageUrl, SetupUrl, SetupName, SumsUrl;
        }

        const string Api = "https://api.github.com/repos/SaLei86/FanLCD/releases/latest";
        static string OffFile => Path.Combine(Log.DataDirectory, "update-check-off.txt");
        static string SkipFile => Path.Combine(Log.DataDirectory, "update-skip.txt");
        static string LastFile => Path.Combine(Log.DataDirectory, "update-last-check.txt");

        public static Version Current => typeof(AppInfo).Assembly.GetName().Version;

        /// <summary>Automatic check once a day (default on).</summary>
        public static bool AutoCheck
        {
            get => !File.Exists(OffFile);
            set
            {
                try
                {
                    if (value) { if (File.Exists(OffFile)) File.Delete(OffFile); }
                    else File.WriteAllText(OffFile, "Delete this file to turn the daily update check back on.");
                }
                catch (Exception e) { Log.Warn("Update setting: " + e.Message); }
            }
        }

        /// <summary>The newer release found by the last check, if any.</summary>
        public static Release Available { get; private set; }

        public static bool DueForAutoCheck()
        {
            if (!AutoCheck) return false;
            try { return !File.Exists(LastFile) || DateTime.UtcNow - File.GetLastWriteTimeUtc(LastFile) > TimeSpan.FromHours(23); }
            catch { return true; }
        }

        static bool _direct; // set when the system proxy didn't work but a direct connection did

        static WebClient Client(bool direct = false)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; // TLS 1.2 + 1.3
            var c = new WebClient();
            if (direct || _direct) c.Proxy = null;
            else { c.Proxy = WebRequest.GetSystemWebProxy(); c.Proxy.Credentials = CredentialCache.DefaultCredentials; }
            c.Headers[HttpRequestHeader.UserAgent] = AppInfo.Name + "/" + AppInfo.Version;
            return c;
        }

        /// <summary>The full reason, e.g. "Unable to connect … ← An attempt was made to access a socket in a way forbidden (10013)".</summary>
        public static string Describe(Exception e)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var x = e; x != null; x = x.InnerException)
                parts.Add(x is System.Net.Sockets.SocketException se ? $"{se.Message} (socket error {se.ErrorCode})" : x.Message);
            return string.Join(" ← ", parts.Distinct());
        }

        static string GetString(string url, bool json)
        {
            Exception first = null;
            foreach (bool direct in _direct ? new[] { true } : new[] { false, true })
            {
                try
                {
                    using (var c = Client(direct))
                    {
                        if (json) c.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                        var s = c.DownloadString(url);
                        if (direct && !_direct) { _direct = true; Log.Info("Update check: the system proxy failed, a direct connection works"); }
                        return s;
                    }
                }
                catch (WebException e) when (e.Status != WebExceptionStatus.ProtocolError) { first = first ?? e; }
            }
            throw first;
        }

        /// <summary>True once CI has attached the checksums (uploaded last, so the setup is there too).
        /// Uses the plain download link, not the API, so polling doesn't run into GitHub's API rate limit.</summary>
        public static bool AssetsReady(Release r)
        {
            try { GetString($"{AppInfo.Website}/releases/download/{r.Tag}/SHA256SUMS.txt", false); return true; }
            catch (WebException e) when (e.Status == WebExceptionStatus.ProtocolError) { return false; }
        }

        /// <summary>Download links of a release's files, built from the tag the same way CI names them.</summary>
        public static void FillAssetLinks(Release r)
        {
            string v = r.Tag.TrimStart('v', 'V'), b = $"{AppInfo.Website}/releases/download/{r.Tag}/";
            r.SetupName = $"FanLCD-Setup-{v}.exe";
            r.SetupUrl = b + r.SetupName;
            r.SumsUrl = b + "SHA256SUMS.txt";
        }

        /// <summary>Asks GitHub for the latest release. Returns it (newer or not); throws on network errors.</summary>
        public static Release Fetch()
        {
            string json = GetString(Api, true);
            try { File.WriteAllText(LastFile, DateTime.UtcNow.ToString("o")); } catch { }

            string Field(string name) => Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
            var r = new Release { Tag = Field("tag_name"), PageUrl = Field("html_url") };
            var m = Regex.Match(r.Tag, @"(\d+)\.(\d+)(?:\.(\d+))?");
            if (!m.Success) throw new InvalidDataException("Unexpected release tag: " + r.Tag);
            r.Version = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
            foreach (Match a in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
            {
                string url = a.Groups[1].Value, name = Uri.UnescapeDataString(url.Substring(url.LastIndexOf('/') + 1));
                if (Regex.IsMatch(name, @"^FanLCD-Setup-[\d.]+\.exe$", RegexOptions.IgnoreCase)) { r.SetupUrl = url; r.SetupName = name; }
                else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) r.SumsUrl = url;
            }
            return r;
        }

        static Version Trim(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        public static bool IsNewer(Release r) => r != null && Trim(r.Version) > Trim(Current);

        public static bool IsSkipped(Release r)
        {
            try { return File.Exists(SkipFile) && File.ReadAllText(SkipFile).Trim() == r.Version.ToString(); } catch { return false; }
        }

        public static void Skip(Release r) { try { File.WriteAllText(SkipFile, r.Version.ToString()); } catch { } }

        /// <summary>Checks in the background. onDone gets (newer release or null, error or null) on the UI thread.</summary>
        public static void CheckAsync(Action<Release, Exception> onDone)
        {
            var ui = System.Threading.SynchronizationContext.Current;
            Task.Run(() =>
            {
                try
                {
                    var r = Fetch();
                    Available = IsNewer(r) ? r : null;
                    Log.Info(Available != null ? $"Update available: {r.Tag}" : $"Up to date ({AppInfo.Version}; latest {r.Tag})");
                    return (Available, (Exception)null);
                }
                catch (Exception e) { Log.Warn("Update check failed: " + Describe(e)); return ((Release)null, e); }
            }).ContinueWith(t =>
            {
                try { if (ui != null) ui.Post(_ => onDone(t.Result.Item1, t.Result.Item2), null); else onDone(t.Result.Item1, t.Result.Item2); }
                catch (Exception e) { Log.Debug("Update callback: " + e.Message); }
            });
        }

        /// <summary>True when FanLCD was installed with the setup (portable copies are updated by hand).</summary>
        public static bool Installed => AppControl.Uninstaller != null;

        /// <summary>Downloads the setup to %TEMP%, checks its SHA-256 against SHA256SUMS.txt from the same release.</summary>
        public static string Download(Release r, Action<int> progress)
        {
            if (string.IsNullOrEmpty(r.SetupUrl)) throw new InvalidOperationException("This release has no setup file.");
            string dir = Path.Combine(Path.GetTempPath(), "FanLCD-update");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, r.SetupName);
            using (var c = Client())
            {
                c.DownloadProgressChanged += (s, e) => progress?.Invoke(e.ProgressPercentage);
                c.DownloadFileTaskAsync(new Uri(r.SetupUrl), path).GetAwaiter().GetResult();
            }
            if (!string.IsNullOrEmpty(r.SumsUrl))
            {
                string sums;
                sums = GetString(r.SumsUrl, false);
                var line = sums.Split('\n').FirstOrDefault(l => l.IndexOf(r.SetupName, StringComparison.OrdinalIgnoreCase) >= 0);
                string expected = line == null ? null : Regex.Match(line, "[0-9a-fA-F]{64}").Value;
                string actual;
                using (var sha = SHA256.Create()) using (var f = File.OpenRead(path))
                    actual = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
                if (string.IsNullOrEmpty(expected) || !expected.Equals(actual, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(path); } catch { }
                    throw new InvalidDataException("The downloaded setup doesn't match its published checksum. Nothing was installed.");
                }
                Log.Info("Update download verified: " + actual);
            }
            return path;
        }

        /// <summary>Starts the setup (progress window only, keeps your install options) and lets it close FanLCD.</summary>
        public static void RunSetup(string path)
        {
            Log.Info("Starting update setup: " + path);
            Process.Start(new ProcessStartInfo(path, "/SILENT /SP- /NORESTART") { UseShellExecute = true });
        }
    }

    /// <summary>"A new version is available" window: what's new, Update now / Release page / Skip / Later.</summary>
    internal sealed class UpdateForm : Form
    {
        Updater.Release _r;
        Timer _wait;
        readonly Label _status;
        readonly ProgressBar _bar;
        readonly Button _update;

        public UpdateForm(Updater.Release r)
        {
            _r = r;
            var p = Palette.Current();
            Text = AppInfo.Name + " update";
            Icon = AppIcon.Get();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = p.Window; ForeColor = p.Text;
            
            HandleCreated += (s, e) => Ui.TitleBar(this, p.Dark);

            var title = new Label { Text = $"{AppInfo.Name} {r.Version.ToString(3)} is available", Font = new Font("Segoe UI Semibold", 13f), AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
            var info = new Label
            {
                Text = $"You have {AppInfo.Version}. " + (Updater.Installed
                    ? "Update now downloads the setup from GitHub, checks it, and installs it with your current options. FanLCD restarts by itself; your settings and themes are kept."
                    : "This is a portable copy: download the new zip from the release page and replace the files. Your settings are kept."),
                AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(0, 0, 0, 8)
            };
            _status = new Label { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = p.Muted, Margin = new Padding(0, 0, 0, 6) };
            _bar = new ProgressBar { Size = new Size(440, 8), Visible = false, Margin = new Padding(0, 0, 0, 10) };

            _update = new PrimaryButton("Update now", p) { Enabled = Updater.Installed && r.SetupUrl != null };
            var page = new Button { Text = "Release notes" };
            var skip = new Button { Text = "Skip this version" };
            var later = new Button { Text = "Later", DialogResult = DialogResult.Cancel };
            foreach (var b in new Button[] { _update, page, skip, later }) { b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.MinimumSize = new Size(0, 34); b.Padding = new Padding(10, 0, 10, 0); b.Margin = new Padding(0, 0, 8, 0); }
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 6, 0, 0) };
            row.Controls.AddRange(new Control[] { _update, page, skip, later });
            CancelButton = later;
            if (Updater.Installed && (r.SetupUrl == null || r.SumsUrl == null)) WaitForSetup();

            _update.Click += async (s, e) => await DoUpdate();
            page.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(r.PageUrl) { UseShellExecute = true }); } catch { } };
            skip.Click += (s, e) => { Updater.Skip(r); Close(); };
            later.Click += (s, e) => Close(); // the window is not modal, so DialogResult alone does not close it
            var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = new Point(20, 16), BackColor = Color.Transparent };
            // The one moment we mention support: someone is choosing to update, so the app is clearly useful to them.
            var red = Color.FromArgb(0xFF, 0x5E, 0x5B);
            var thanks = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
            var tLink = new LinkLabel { Text = "support it on Ko-fi.", AutoSize = true, Margin = new Padding(0), LinkColor = p.Muted, ActiveLinkColor = red, LinkBehavior = LinkBehavior.HoverUnderline };
            tLink.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppInfo.SupportUrl) { UseShellExecute = true }); } catch { } };
            thanks.Controls.AddRange(new Control[] {
                new Label { Text = "FanLCD is free. If it's useful to you, you can", AutoSize = true, ForeColor = p.Muted, Margin = new Padding(0) },
                new Label { Text = "♥", AutoSize = true, ForeColor = red, Margin = new Padding(0) }, tLink });
            body.Controls.AddRange(new Control[] { title, info, _status, _bar, row, thanks });
            Controls.Add(body);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(0, 0, 20, 18);
            Ui.Style(this, p);
        }

        /// <summary>A fresh release gets its setup a few minutes after publishing: look again every 5 s and
        /// enable "Update now" as soon as it's there.</summary>
        void WaitForSetup()
        {
            int tries = 0; bool busy = false, logged = false;
            _status.Text = "The setup file is still being built (it's added a few minutes after publishing). Update now turns on by itself when it's ready.";
            _wait = new Timer { Interval = 5000 };
            _wait.Tick += async (s, e) =>
            {
                if (busy) return;
                busy = true; tries++;
                try
                {
                    bool ready = await Task.Run(() => Updater.AssetsReady(_r));
                    if (IsDisposed) return;
                    if (ready)
                    {
                        // Use the plain download links straight away. Asking the API again can return a cached answer
                        // without the files for a minute or so (and costs API quota).
                        _wait.Stop();
                        Updater.FillAssetLinks(_r);
                        Log.Info($"Update {_r.Tag}: setup is now attached");
                        _update.Enabled = true;
                        _update.Invalidate();
                        _status.Text = "The setup is ready.";
                        _update.Focus();
                    }
                    else if (tries >= 180) { _wait.Stop(); _status.Text = "The setup still isn't on the release after 15 minutes. Try Check for updates later."; }
                }
                catch (Exception ex) { if (!logged) { logged = true; Log.Info("Waiting for the update setup: " + Updater.Describe(ex)); } } // try again next tick
                finally { busy = false; }
            };
            _wait.Start();
            FormClosed += (s, e) => _wait?.Dispose();
        }

        async Task DoUpdate()
        {
            _update.Enabled = false;
            _bar.Visible = true;
            _status.Text = "Downloading…";
            try
            {
                var progress = new Action<int>(pc => { try { BeginInvoke((Action)(() => { _bar.Value = Math.Max(0, Math.Min(100, pc)); })); } catch { } });
                // Right after publishing, GitHub's download servers can answer 404 for up to a minute or so
                // even though the release lists the file. Wait and try again instead of failing.
                string path = null;
                for (int attempt = 1; path == null; attempt++)
                {
                    try { path = await Task.Run(() => Updater.Download(_r, progress)); }
                    catch (WebException wex) when (attempt < 24 && (wex.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound)
                    {
                        if (attempt == 1) Log.Info("Update download: 404 right after publishing, retrying every 5 s");
                        _status.Text = "GitHub is still distributing the new setup (it was just published). Trying again…";
                        await Task.Delay(5000);
                        if (IsDisposed) return;
                        _status.Text = "Downloading…";
                    }
                }
                _status.Text = "Verified. Installing… FanLCD will close and start again.";
                Refresh();
                Updater.RunSetup(path); // the setup closes this FanLCD itself (--exit), then starts the new one
            }
            catch (Exception ex)
            {
                Log.Error("Update failed: " + ex.Message);
                _bar.Visible = false;
                _status.Text = "Update failed: " + ex.Message;
                _update.Enabled = true;
            }
        }
    }
}
