using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace StillNotch
{
    internal static class Theme
    {
        private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string Apps = "AppsUseLightTheme";
        private const string SystemMode = "SystemUsesLightTheme";

        internal static string Current()
        {
            var values = Read();
            bool apps = values.Item1 != 0;
            bool system = values.Item2 != 0;
            if (apps != system)
                return "Mixed";
            return apps ? "Light" : "Dark";
        }

        internal static Tuple<int?, int?> Read()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Personalize))
            {
                if (key == null)
                    return Tuple.Create<int?, int?>(null, null);
                return Tuple.Create(key.GetValue(Apps) as int?, key.GetValue(SystemMode) as int?);
            }
        }

        internal static void Set(bool dark)
        {
            int value = dark ? 0 : 1;
            Apply(value, value);
        }

        internal static void Apply(int? apps, int? system)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Personalize))
            {
                object oldApps = key.GetValue(Apps);
                var oldKind = oldApps == null ? RegistryValueKind.None : key.GetValueKind(Apps);
                Write(key, Apps, apps);
                try
                {
                    Write(key, SystemMode, system);
                }
                catch
                {
                    if (oldApps == null)
                        key.DeleteValue(Apps, false);
                    else
                        key.SetValue(Apps, oldApps, oldKind);
                    throw;
                }
            }

            IntPtr result;
            SendMessageTimeout(new IntPtr(0xffff), 0x001a, IntPtr.Zero,
                "ImmersiveColorSet", 0x0002, 100, out result);
            RefreshTaskbars();
        }

        internal static void RefreshTaskbars()
        {
            RefreshTaskbarClass("Shell_TrayWnd");
            RefreshTaskbarClass("Shell_SecondaryTrayWnd");
        }

        private static void RefreshTaskbarClass(string name)
        {
            IntPtr taskbar = IntPtr.Zero;
            while ((taskbar = FindWindowEx(IntPtr.Zero, taskbar, name, null)) != IntPtr.Zero)
            {
                IntPtr result;
                SendMessageTimeout(taskbar, 0x001a, IntPtr.Zero, "ImmersiveColorSet", 0x0002, 100, out result);
                SendMessageTimeout(taskbar, 0x031a, IntPtr.Zero, null, 0x0002, 100, out result);
            }
        }

        private static void Write(RegistryKey key, string name, int? value)
        {
            if (value.HasValue)
                key.SetValue(name, value.Value, RegistryValueKind.DWord);
            else
                key.DeleteValue(name, false);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message,
            IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);
    }
}

