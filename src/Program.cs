// Grabber - a friendly front end for yt-dlp.
// Built on your PC by Install.bat using the C# compiler that ships with Windows.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Grabber
{
    static class AppInfo
    {
        // Rename the app here if you like - it changes the window title and settings file name.
        public const string Name = "Grabber";
        public const string Version = "1.0";
    }

    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            if (Tools.IsWindows)
            {
                try { SetProcessDPIAware(); } catch { }
            }
            Updater.CleanupInBackground();
            Theme.Init();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message, AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            Application.Run(new MainForm());
        }
    }
}
