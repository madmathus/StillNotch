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
            using (var key = Registry.CurrentUser.OpenSubKey(Personalize))
            {
                bool apps = key == null || !Equals(key.GetValue(Apps), 0);
                bool system = key == null || !Equals(key.GetValue(SystemMode), 0);
                if (apps != system)
                    return "Mixed";
                return apps ? "Light" : "Dark";
            }
        }

        internal static void Set(bool dark)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Personalize))
            {
                object oldApps = key.GetValue(Apps);
                var oldKind = oldApps == null ? RegistryValueKind.None : key.GetValueKind(Apps);
                int value = dark ? 0 : 1;
                key.SetValue(Apps, value, RegistryValueKind.DWord);
                try
                {
                    key.SetValue(SystemMode, value, RegistryValueKind.DWord);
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
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message,
            IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
    }
}

