using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;

namespace StillNotch
{
    internal static class Program
    {
        internal static readonly string Exe = Assembly.GetExecutingAssembly().Location;
        internal static readonly Version Version = Assembly.GetExecutingAssembly().GetName().Version;

        [STAThread]
        private static void Main(string[] args)
        {
            if ((args.Length == 4 || args.Length == 5) && args[0] == "--apply-update")
            {
                Updates.Apply(args);
                return;
            }

            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\StillNotch", out firstInstance))
            {
                if (!firstInstance)
                    return;

                Updates.CleanOldStages();
                var app = new Application();
                app.Run(new NotchWindow());
            }
        }

        internal static void Settings(string page)
        {
            Process.Start(new ProcessStartInfo("ms-settings:" + page) { UseShellExecute = true });
        }
    }
}

