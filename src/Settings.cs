using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Grabber
{
    /// <summary>Tiny key=value settings file (in the app's data folder, see MainForm.DataDir).</summary>
    class Settings
    {
        readonly string path;
        readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Settings(string path)
        {
            this.path = path;
            try
            {
                if (!File.Exists(path)) return;
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0 || raw.StartsWith("#")) continue;
                    values[raw.Substring(0, eq).Trim()] = raw.Substring(eq + 1);
                }
            }
            catch { }
        }

        public string Get(string key, string def)
        {
            string v;
            return values.TryGetValue(key, out v) ? v : def;
        }

        public bool GetBool(string key, bool def)
        {
            string v = Get(key, null);
            if (v == null) return def;
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public int GetInt(string key, int def)
        {
            int n;
            return int.TryParse(Get(key, null), out n) ? n : def;
        }

        public void Set(string key, string value)
        {
            values[key] = (value ?? "").Replace("\r", " ").Replace("\n", " ");
        }

        public void Set(string key, bool value) { Set(key, value ? "1" : "0"); }
        public void Set(string key, int value) { Set(key, value.ToString()); }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder("# " + AppInfo.Name + " settings\r\n");
                foreach (var kv in values) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
