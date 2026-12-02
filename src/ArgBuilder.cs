using System;
using System.Collections.Generic;

namespace Grabber
{
    /// <summary>Everything the user picked in the window.</summary>
    class DownloadOptions
    {
        public List<string> Urls = new List<string>();
        public bool Video = true, Audio = true, Thumbnail = true, Subtitles, Playlist, SponsorBlock, AudioTags = true;
        public int VideoFormat;          // index into ArgBuilder.VideoFormats
        public int MaxHeight;            // 0 = best available
        public string AudioFormat = "mp3";
        public string AudioQuality = "0";
        public string Cookies = "";      // "", a browser name, or "file"
        public string CookiesFile = "";
        public string OutputDir = "";
        public string FileTemplate = "";
        public string ExtraArgs = "";
    }

    class Pass
    {
        public string Name;
        public List<string> Args;
        // If set, the pass downloads into this temp folder and finished files with
        // extension MoveExt are moved into MoveTo afterwards.
        public string MoveFrom, MoveTo, MoveExt;
        public Pass(string name, List<string> args) { Name = name; Args = args; }
    }

    /// <summary>Turns DownloadOptions into yt-dlp command lines (one per "pass", like the original .bat).</summary>
    static class ArgBuilder
    {
        public const string DefaultTemplate = "%(title)s.%(ext)s";

        // Progress is printed in a machine-readable form so the window can draw a real progress bar.
        public const string ProgressPrefix = "@@P ";
        const string ProgressTemplate = "download:" + ProgressPrefix +
            "%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|" +
            "%(progress.speed)s|%(progress.eta)s|%(info.title)s";

        public static readonly string[] VideoFormats =
        {
            "MP4 - H.264, works everywhere (up to 1080p)",
            "MP4 - highest resolution (4K+, AV1/VP9)",
            "MKV - original streams, no conversion"
        };

        public static readonly string[] Resolutions = { "Best available", "2160p (4K)", "1440p", "1080p", "720p", "480p", "360p" };
        public static readonly int[] ResolutionHeights = { 0, 2160, 1440, 1080, 720, 480, 360 };

        public static readonly string[] AudioFormatNames = { "MP3", "M4A (AAC)", "Opus (no re-encode)", "WAV (for editing)", "FLAC" };
        public static readonly string[] AudioFormatCodes = { "mp3", "m4a", "opus", "wav", "flac" };

        public static readonly string[] AudioQualityNames = { "Best (VBR)", "320 kbps", "256 kbps", "192 kbps", "128 kbps" };
        public static readonly string[] AudioQualityCodes = { "0", "320K", "256K", "192K", "128K" };

        public static readonly string[] CookieNames =
            { "Don't use", "Firefox (works best)", "Chrome", "Edge", "Brave", "Opera", "Vivaldi", "cookies.txt file" };
        public static readonly string[] CookieCodes =
            { "", "firefox", "chrome", "edge", "brave", "opera", "vivaldi", "file" };

        public const string AudioTempFolder = ".grabber-audio-temp";

        public static List<Pass> Build(DownloadOptions o, Tools t)
        {
            var common = new List<string>();
            common.Add("--ignore-config");              // ignore any yt-dlp.conf lying around - the window is the config
            common.AddRange(new[] { "--color", "never", "--newline", "--no-mtime" });
            common.AddRange(new[] { "--progress-template", ProgressTemplate });
            if (t.HasFfmpeg) common.AddRange(new[] { "--ffmpeg-location", t.Dir });
            if (t.HasDeno) common.AddRange(new[] { "--js-runtimes", "deno:" + t.Deno });
            common.AddRange(new[] { "-o", string.IsNullOrEmpty(o.FileTemplate.Trim()) ? DefaultTemplate : o.FileTemplate.Trim() });
            common.Add(o.Playlist ? "--yes-playlist" : "--no-playlist");
            if (o.Cookies == "file")
            {
                if (!string.IsNullOrEmpty(o.CookiesFile)) common.AddRange(new[] { "--cookies", o.CookiesFile });
            }
            else if (!string.IsNullOrEmpty(o.Cookies))
            {
                common.AddRange(new[] { "--cookies-from-browser", o.Cookies });
            }

            var tail = new List<string>(Proc.Split(o.ExtraArgs));
            tail.Add("--");                             // everything after this is a URL, even if it starts with "-"
            tail.AddRange(o.Urls);

            var passes = new List<Pass>();

            if (o.Video)
            {
                var a = new List<string>(common);
                a.AddRange(new[] { "-P", o.OutputDir });
                a.AddRange(new[] { "-f", "bv*+ba/b" });
                string res = o.MaxHeight > 0 ? "res:" + o.MaxHeight : "res";
                switch (o.VideoFormat)
                {
                    case 0: // the original setup: always end up with an MP4, prefer H.264/AAC so editors are happy
                        a.AddRange(new[] { "-S", "vcodec:h264," + res + ",acodec:m4a" });
                        a.AddRange(new[] { "--merge-output-format", "mp4", "--recode-video", "mp4" });
                        break;
                    case 1:
                        a.AddRange(new[] { "-S", res + ",ext:mp4:m4a" });
                        a.AddRange(new[] { "--merge-output-format", "mp4", "--remux-video", "mp4" });
                        break;
                    default:
                        if (o.MaxHeight > 0) a.AddRange(new[] { "-S", res });
                        a.AddRange(new[] { "--merge-output-format", "mkv", "--remux-video", "mkv" });
                        break;
                }
                if (o.Thumbnail) a.AddRange(new[] { "--write-thumbnail", "--convert-thumbnails", "png" });
                if (o.SponsorBlock) a.AddRange(new[] { "--sponsorblock-remove", "sponsor" });
                a.AddRange(tail);
                passes.Add(new Pass("Video (" + (o.VideoFormat == 2 ? "MKV" : "MP4") + ")", a));
            }

            if (o.Audio)
            {
                // Audio works in its own temp folder. Otherwise, on sites that only offer one combined
                // MP4 (Twitter/X, Reddit, TikTok...), yt-dlp would find the video we just saved, extract
                // the audio from it and then delete the video.
                string tmp = System.IO.Path.Combine(o.OutputDir, AudioTempFolder);
                var a = new List<string>(common);
                a.AddRange(new[] { "-P", tmp });
                string fmt = o.AudioFormat;
                a.AddRange(new[] { "-f", fmt == "m4a" ? "ba[ext=m4a]/ba/b" : "ba/b" });
                a.AddRange(new[] { "-x", "--audio-format", fmt });
                if (fmt == "mp3" || fmt == "m4a") a.AddRange(new[] { "--audio-quality", o.AudioQuality });
                if (o.AudioTags)
                {
                    a.Add("--embed-metadata");
                    if (fmt != "wav") a.Add("--embed-thumbnail"); // WAV can't hold cover art
                }
                if (o.SponsorBlock) a.AddRange(new[] { "--sponsorblock-remove", "sponsor" });
                a.AddRange(tail);
                var ap = new Pass("Audio (" + fmt.ToUpperInvariant() + ")", a);
                ap.MoveFrom = tmp;
                ap.MoveTo = o.OutputDir;
                ap.MoveExt = "." + fmt;
                passes.Add(ap);
            }

            // Subtitles get their own pass: if YouTube refuses them, the video itself still succeeds.
            bool thumbOnly = o.Thumbnail && !o.Video;
            if (o.Subtitles || thumbOnly)
            {
                var a = new List<string>(common);
                a.AddRange(new[] { "-P", o.OutputDir });
                a.Add("--skip-download");
                if (thumbOnly) a.AddRange(new[] { "--write-thumbnail", "--convert-thumbnails", "png" });
                if (o.Subtitles)
                    a.AddRange(new[] { "--write-subs", "--write-auto-subs", "--sub-langs", "en.*,-live_chat", "--convert-subs", "srt" });
                a.AddRange(tail);
                passes.Add(new Pass(o.Subtitles ? (thumbOnly ? "Thumbnail + subtitles" : "Subtitles") : "Thumbnail", a));
            }

            return passes;
        }
    }
}
