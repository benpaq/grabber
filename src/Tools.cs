using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace Grabber
{
    /// <summary>Knows where yt-dlp / ffmpeg / deno live and how to download them.</summary>
    class Tools
    {
        public static bool IsWindows
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        static string Exe(string name) { return IsWindows ? name + ".exe" : name; }

        public readonly string Dir;
        public Tools(string dir) { Dir = dir; }

        public string YtDlp { get { return Path.Combine(Dir, Exe("yt-dlp")); } }
        public string Ffmpeg { get { return Path.Combine(Dir, Exe("ffmpeg")); } }
        public string Ffprobe { get { return Path.Combine(Dir, Exe("ffprobe")); } }
        public string Deno { get { return Path.Combine(Dir, Exe("deno")); } }

        public bool HasYtDlp { get { return File.Exists(YtDlp); } }
        public bool HasFfmpeg { get { return File.Exists(Ffmpeg) && File.Exists(Ffprobe); } }
        public bool HasDeno { get { return File.Exists(Deno); } }
        public bool AllPresent { get { return HasYtDlp && HasFfmpeg && HasDeno; } }

        // ---- download sources (official builds) ----
        const string YtDlpStable = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        const string YtDlpNightly = "https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/latest/download/yt-dlp.exe";
        static readonly string[] FfmpegUrls =
        {
            // yt-dlp's own FFmpeg builds (recommended by yt-dlp), with BtbN's as a fallback
            "https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip",
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"
        };
        const string DenoUrl = "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip";

        public delegate void ProgressFn(string label, long done, long total);

        public volatile bool Cancel;

        /// <summary>Downloads the requested tools. Runs on a worker thread. Throws on failure.</summary>
        public void Install(bool ytdlp, bool ffmpeg, bool deno, bool nightly, Action<string> log, ProgressFn progress)
        {
            Cancel = false;
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2 for GitHub
            Directory.CreateDirectory(Dir);

            if (ytdlp)
            {
                log("Downloading yt-dlp (" + (nightly ? "nightly" : "stable") + ")...");
                string part = YtDlp + ".part";
                DownloadFile(nightly ? YtDlpNightly : YtDlpStable, part, "yt-dlp", progress);
                ReplaceFile(part, YtDlp);
                log("yt-dlp installed.");
            }
            if (ffmpeg)
            {
                log("Downloading FFmpeg (the big one, ~180 MB)...");
                string zip = Path.Combine(Dir, "ffmpeg.zip.part");
                Exception last = null;
                foreach (string url in FfmpegUrls)
                {
                    try { DownloadFile(url, zip, "FFmpeg", progress); last = null; break; }
                    catch (Exception ex)
                    {
                        if (Cancel) throw;
                        last = ex;
                        log("  that mirror failed (" + ex.Message + "), trying the next one...");
                    }
                }
                if (last != null) throw last;
                progress("Unpacking FFmpeg", -1, -1);
                ExtractFromZip(zip, new[] { "ffmpeg.exe", "ffprobe.exe" });
                TryDelete(zip);
                log("FFmpeg installed.");
            }
            if (deno)
            {
                log("Downloading Deno (JavaScript runtime YouTube now needs)...");
                string zip = Path.Combine(Dir, "deno.zip.part");
                DownloadFile(DenoUrl, zip, "Deno", progress);
                progress("Unpacking Deno", -1, -1);
                ExtractFromZip(zip, new[] { "deno.exe" });
                TryDelete(zip);
                log("Deno installed.");
            }
        }

        public void DownloadFile(string url, string dest, string label, ProgressFn progress)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = AppInfo.Name + "/" + AppInfo.Version;
            req.AllowAutoRedirect = true;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var input = resp.GetResponseStream())
            using (var output = new FileStream(dest, FileMode.Create, FileAccess.Write))
            {
                long total = resp.ContentLength;
                long done = 0;
                var buf = new byte[81920];
                int n;
                var timer = Stopwatch.StartNew();
                while ((n = input.Read(buf, 0, buf.Length)) > 0)
                {
                    if (Cancel) throw new OperationCanceledException("Cancelled.");
                    output.Write(buf, 0, n);
                    done += n;
                    if (timer.ElapsedMilliseconds > 150) { progress(label, done, total); timer.Restart(); }
                }
                progress(label, done, total);
            }
        }

        void ExtractFromZip(string zipPath, string[] wanted)
        {
            var want = new HashSet<string>(wanted, StringComparer.OrdinalIgnoreCase);
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    string name = e.Name;
                    if (!want.Contains(name) || found.Contains(name)) continue;
                    string target = Path.Combine(Dir, name);
                    string part = target + ".part";
                    e.ExtractToFile(part, true);
                    ReplaceFile(part, target);
                    found.Add(name);
                }
            }
            foreach (string w in wanted)
                if (!found.Contains(w)) throw new Exception(w + " wasn't found in the downloaded archive.");
        }

        static void ReplaceFile(string from, string to)
        {
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        static void TryDelete(string p) { try { File.Delete(p); } catch { } }

        /// <summary>Runs a tool quickly and returns the first line of output (e.g. a version).</summary>
        public static string Quick(string exe, params string[] args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, Proc.Join(args));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    string s = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(15000);
                    s = s.Trim();
                    int nl = s.IndexOf('\n');
                    return nl >= 0 ? s.Substring(0, nl).Trim() : s;
                }
            }
            catch { return null; }
        }
    }

    /// <summary>Runs a console program with hidden window and streams its output line by line.</summary>
    class Proc
    {
        Process proc;
        volatile bool killed;

        public bool Killed { get { return killed; } }

        /// <summary>Blocking. Call from a worker thread. onLine is called on background threads.</summary>
        public int Run(string exe, List<string> args, string workDir, Action<string> onLine)
        {
            killed = false;
            var psi = new ProcessStartInfo(exe, Join(args));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.WorkingDirectory = workDir;
            // Make yt-dlp (Python) talk UTF-8 through the pipe and not buffer output.
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";

            using (var p = new Process())
            {
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) onLine(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) onLine(e.Data); };
                p.Start();
                proc = p;
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit(); // also waits for the output streams to drain
                proc = null;
                return p.ExitCode;
            }
        }

        /// <summary>Stops the running program and anything it started (ffmpeg).</summary>
        public void Kill()
        {
            killed = true;
            Process p = proc;
            if (p == null) return;
            try
            {
                if (Tools.IsWindows)
                {
                    var psi = new ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (var k = Process.Start(psi)) k.WaitForExit(5000);
                }
                else p.Kill();
            }
            catch { }
        }

        /// <summary>Builds a Windows command line that survives the standard argv parsing rules.</summary>
        public static string Join(IEnumerable<string> args)
        {
            var sb = new StringBuilder();
            foreach (string a in args)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Quote(a));
            }
            return sb.ToString();
        }

        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            for (int i = 0; ; i++)
            {
                int slashes = 0;
                while (i < a.Length && a[i] == '\\') { slashes++; i++; }
                if (i == a.Length) { sb.Append('\\', slashes * 2); break; }
                if (a[i] == '"') { sb.Append('\\', slashes * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', slashes); sb.Append(a[i]); }
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Splits the "extra options" box into arguments. Double quotes group words.</summary>
        public static List<string> Split(string s)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            var cur = new StringBuilder();
            bool inQ = false, any = false;
            foreach (char c in s)
            {
                if (c == '"') { inQ = !inQ; any = true; }
                else if (!inQ && char.IsWhiteSpace(c))
                {
                    if (any) { list.Add(cur.ToString()); cur.Length = 0; any = false; }
                }
                else { cur.Append(c); any = true; }
            }
            if (any) list.Add(cur.ToString());
            return list;
        }
    }
}
