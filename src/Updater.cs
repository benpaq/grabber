using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Grabber
{
    /// <summary>
    /// Updates Grabber itself from its GitHub releases (tags "build-N", published by the build workflow).
    /// Installed copies (unins000.exe next to the exe) download GrabberSetup.exe and run it silently; the
    /// installer closes Grabber, installs the new build and starts it again.
    /// Portable copies download Grabber.exe: a running exe can't be overwritten but it can be renamed, so the
    /// current exe becomes .old, the new one takes its place and Grabber restarts. Leftovers go on next launch.
    /// </summary>
    static class Updater
    {
        public const string Releases = "https://github.com/benpaq/grabber/releases";
        public const string Website = "https://downloads.armeniabot.com";

        /// <summary>This copy's build number (stamped in by the build workflow; 0 for a local build).</summary>
        public static int CurrentBuild
        {
            get
            {
                string[] parts = AppInfo.Version.Split('.');
                int n;
                return parts.Length >= 3 && int.TryParse(parts[parts.Length - 1], out n) ? n : 0;
            }
        }

        /// <summary>Asks GitHub which build is newest. Returns 0 if there's no release. Throws on network errors.</summary>
        public static int LatestBuild(int timeoutMs)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create(Releases + "/latest");
            req.Method = "HEAD";
            req.AllowAutoRedirect = false; // the redirect target names the newest tag: .../releases/tag/build-N
            req.UserAgent = AppInfo.Name + "/" + AppInfo.Version;
            req.Timeout = timeoutMs;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                string loc = resp.Headers["Location"] ?? "";
                Match m = Regex.Match(loc, @"/tag/build-(\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : 0;
            }
        }

        static string Exe { get { return Application.ExecutablePath; } }

        /// <summary>True when Grabber was installed with GrabberSetup.exe (it then updates through the installer).</summary>
        public static bool IsInstalled
        {
            get { return File.Exists(Path.Combine(Path.GetDirectoryName(Exe), "unins000.exe")); }
        }

        static string SetupPath(int build)
        {
            return Path.Combine(Path.GetTempPath(), "GrabberSetup-build" + build + ".exe");
        }

        static string downloaded;

        /// <summary>Downloads build N (installer or bare exe, see IsInstalled). Runs on a worker thread.</summary>
        public static void Download(Tools tools, int build, Tools.ProgressFn progress)
        {
            bool installed = IsInstalled;
            string target = installed ? SetupPath(build) : Exe + ".new";
            string file = installed ? "GrabberSetup.exe" : "Grabber.exe";
            tools.Cancel = false;
            tools.DownloadFile(Releases + "/download/build-" + build + "/" + file, target, AppInfo.Name + " build " + build, progress);
            downloaded = target;

            // sanity check: a real Windows exe, not an error page
            var info = new FileInfo(target);
            bool ok = info.Length > 50000;
            if (ok)
                using (var f = File.OpenRead(target)) ok = f.ReadByte() == 'M' && f.ReadByte() == 'Z';
            if (!ok)
            {
                TryDelete(target);
                throw new Exception("The downloaded file doesn't look like " + file + ".");
            }
        }

        /// <summary>Swaps the downloaded exe into place and starts it. The caller should close the app right after.</summary>
        public static void ApplyAndRestart()
        {
            if (IsInstalled)
            {
                // /SILENT shows a small progress window, no questions. /RELAUNCH starts Grabber when it's done.
                Process.Start(downloaded, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RELAUNCH");
                return;
            }
            string exe = Exe, old = exe + ".old", fresh = exe + ".new";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }

            if (Tools.IsWindows) Process.Start(exe);
            else Process.Start("mono", Proc.Quote(exe));
        }

        /// <summary>Removes leftovers from a previous update (retries while the old copy finishes closing).</summary>
        public static void CleanupInBackground()
        {
            string old = Exe + ".old", fresh = Exe + ".new";
            var t = new Thread(delegate()
            {
                for (int i = 0; i < 40; i++)
                {
                    TryDelete(old);
                    TryDelete(fresh);
                    string[] setups = new string[0];
                    try { setups = Directory.GetFiles(Path.GetTempPath(), "GrabberSetup-build*.exe"); } catch { }
                    foreach (string f in setups) TryDelete(f); // the installer that just ran may still be closing
                    try { setups = Directory.GetFiles(Path.GetTempPath(), "GrabberSetup-build*.exe"); } catch { }
                    if (!File.Exists(old) && !File.Exists(fresh) && setups.Length == 0) return;
                    Thread.Sleep(500);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
    }
}
