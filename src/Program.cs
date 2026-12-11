using System;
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

            bool performanceCheck = args.Length == 1 && args[0] == "--performance-check";
            bool firstInstance;
            string instanceName = performanceCheck ? @"Local\StillNotch.PerformanceCheck" : @"Local\StillNotch";
            using (var instance = new Mutex(true, instanceName, out firstInstance))
            {
                if (!firstInstance)
                    return;

                if (!performanceCheck)
                    Updates.CleanOldStages();
                var app = new Application();
                app.Run(new NotchWindow(performanceCheck));
            }
        }
    }
}

