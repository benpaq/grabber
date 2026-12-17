using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Grabber
{
    /// <summary>
    /// Turns a friendly custom file name like "{CHANNEL} - {TITLE}" into a yt-dlp output template.
    /// Variables can be written with or without braces (TITLE or {TITLE}); everything else is kept as typed.
    /// </summary>
    static class FileNamer
    {
        public const string DefaultCustom = "{CHANNEL} - {TITLE} [{VIDEOID}]";

        public class Variable
        {
            public readonly string Name, Template, Description, Example;
            public Variable(string name, string template, string description, string example)
            {
                Name = name; Template = template; Description = description; Example = example;
            }
        }

        // Examples are the real values for Rick Astley's "Never Gonna Give You Up" (youtu.be/dQw4w9WgXcQ).
        public static readonly Variable[] Variables =
        {
            new Variable("TITLE", "%(title)s", "Video title",
                "Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster)"),
            new Variable("CHANNEL", "%(channel,uploader|Unknown channel)s", "Channel name", "Rick Astley"),
            new Variable("CHANNELID", "%(channel_id,uploader_id|Unknown)s", "Channel ID", "UCuAXFkgsw1L7xaCfnd5JJOw"),
            new Variable("CHANNEL@", "%(uploader_id,channel_id|Unknown)s", "Channel @handle", "@RickAstleyYT"),
            new Variable("VIDEOID", "%(id)s", "Video ID (the bit after watch?v=)", "dQw4w9WgXcQ"),
            new Variable("ARTIST", "%(artists.0,artist,creators.0,channel,uploader|Unknown artist)s", "Artist (falls back to the channel)", "Rick Astley"),
            new Variable("TRACK", "%(track,title)s", "Song name (falls back to the title)", "Never Gonna Give You Up"),
            new Variable("DATE", "%(upload_date>%Y-%m-%d|Unknown date)s", "Upload date", "2009-10-25"),
            new Variable("YEAR", "%(upload_date>%Y|)s", "Upload year", "2009"),
            new Variable("TODAY", "%(epoch>%Y-%m-%d)s", "Date you downloaded it", DateTime.Now.ToString("yyyy-MM-dd")),
            new Variable("QUALITY", "%(height&{}p|)s", "Video resolution (blank for audio)", "1080p"),
            new Variable("PLAYLIST", "%(playlist_title,playlist|)s", "Playlist name (blank for single videos)", ""),
            new Variable("INDEX", "%(playlist_index|)s", "Position in the playlist (blank for single videos)", ""),
            new Variable("SITE", "%(extractor_key)s", "Site it came from", "Youtube"),
        };

        // {NAME} anywhere, or NAME as a whole word. Longer names first so CHANNELID/CHANNEL@ win over CHANNEL.
        static readonly Regex Token = BuildRegex();

        static Regex BuildRegex()
        {
            var names = new string[Variables.Length];
            for (int i = 0; i < Variables.Length; i++) names[i] = Regex.Escape(Variables[i].Name);
            Array.Sort(names, delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
            string alt = string.Join("|", names);
            return new Regex(@"\{(" + alt + @")\}|(?<![A-Za-z0-9_])(" + alt + @")(?![A-Za-z0-9_])");
        }

        static Variable Find(string name)
        {
            foreach (Variable v in Variables) if (v.Name == name) return v;
            return null;
        }

        /// <summary>yt-dlp -o template for the custom name, or null if it's empty.</summary>
        public static string ToTemplate(string custom)
        {
            string body = Build(custom, true);
            if (body.Length == 0) return null;
            // A folder variable that comes out empty (e.g. {PLAYLIST} for a single video) would otherwise leave a
            // leading "/", which points at the root of the drive. "./" keeps everything inside the download folder.
            if (body.IndexOf('/') >= 0) body = "./" + body;
            return body + ".%(ext)s";
        }

        /// <summary>What the Rick Roll would be called with this name (for the live preview).</summary>
        public static string Preview(string custom, string ext)
        {
            string body = Build(custom, false);
            return body.Length == 0 ? "" : body + "." + ext;
        }

        static string Build(string custom, bool template)
        {
            if (custom == null) return "";
            var sb = new StringBuilder();
            int pos = 0;
            foreach (Match m in Token.Matches(custom))
            {
                sb.Append(Literal(custom.Substring(pos, m.Index - pos), template));
                Variable v = Find(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
                sb.Append(template ? v.Template : SafeName(v.Example));
                pos = m.Index + m.Length;
            }
            sb.Append(Literal(custom.Substring(pos), template));
            return CleanPath(sb.ToString());
        }

        /// <summary>Typed text: characters Windows won't allow in file names become "_"; "/" and "\" make folders.</summary>
        static string Literal(string s, bool template)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '<' || c == '>' || c == ':' || c == '"' || c == '|' || c == '?' || c == '*' || c < 32) sb.Append('_');
                else if (c == '\\') sb.Append('/');
                else if (c == '%' && template) sb.Append("%%");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Roughly what yt-dlp does to a value before it goes in a file name (for the preview).</summary>
        static string SafeName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
                sb.Append(c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|' ? '_' : c);
            return sb.ToString();
        }

        /// <summary>No absolute paths, no "..", no empty folder names, no trailing spaces or dots.</summary>
        static string CleanPath(string s)
        {
            var parts = s.Split('/');
            var keep = new StringBuilder();
            foreach (string raw in parts)
            {
                string p = raw.Trim().TrimEnd('.');
                if (p.Length == 0 || p == "..") continue;
                if (keep.Length > 0) keep.Append('/');
                keep.Append(p);
            }
            return keep.ToString();
        }
    }
}
