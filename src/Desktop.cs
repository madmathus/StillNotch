using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace StillNotch
{
    internal static class Desktop
    {
        internal const int HotkeyMessage = 0x0312;
        internal const int ShortcutId = 1;
        private static IntPtr lastWindow;
        private static uint lastProcess;
        private static bool lastWasGame;

        internal static bool RegisterShortcut(IntPtr window)
        {
            const uint altCtrlNoRepeat = 0x4003;
            return RegisterHotKey(window, ShortcutId, altCtrlNoRepeat, 0x20);
        }

        internal static void UnregisterShortcut(IntPtr window)
        {
            UnregisterHotKey(window, ShortcutId);
        }

        internal static bool ShouldHideOverlays(IntPtr ownWindow)
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground == ownWindow || foreground == GetDesktopWindow())
                return false;

            var className = new StringBuilder(64);
            GetClassName(foreground, className, className.Capacity);
            string name = className.ToString();
            if (name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd" ||
                name == "Shell_SecondaryTrayWnd")
                return false;

            if (IsWindowedGame(foreground))
                return true;

            var monitor = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(foreground, 2), ref monitor))
                return false;

            Rect bounds;
            if (DwmGetWindowAttribute(foreground, 9, out bounds, Marshal.SizeOf(typeof(Rect))) != 0 &&
                !GetWindowRect(foreground, out bounds))
                return false;

            // A normal maximized window can fill the screen when the taskbar is set to auto-hide.
            const int caption = 0x00c00000;
            if ((GetWindowLong(foreground, -16) & caption) == caption)
                return false;

            return bounds.Left <= monitor.Bounds.Left && bounds.Top <= monitor.Bounds.Top &&
                bounds.Right >= monitor.Bounds.Right && bounds.Bottom >= monitor.Bounds.Bottom;
        }

        private static bool IsWindowedGame(IntPtr window)
        {
            uint process;
            GetWindowThreadProcessId(window, out process);
            if (window == lastWindow && process == lastProcess)
                return lastWasGame;

            lastWindow = window;
            lastProcess = process;
            lastWasGame = false;
            IntPtr handle = OpenProcess(0x1000, false, process);
            if (handle == IntPtr.Zero)
                return false;
            try
            {
                var image = new StringBuilder(2048);
                int length = image.Capacity;
                if (!QueryFullProcessImageName(handle, 0, image, ref length))
                    return false;
                string path = image.ToString();
                string title = "";
                if (string.Equals(Path.GetFileNameWithoutExtension(path), "javaw", StringComparison.OrdinalIgnoreCase))
                {
                    var text = new StringBuilder(256);
                    GetWindowText(window, text, text.Capacity);
                    title = text.ToString();
                }
                lastWasGame = IsGameProcess(path, title);
                return lastWasGame;
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        internal static bool IsGameProcess(string path, string title)
        {
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            switch (name)
            {
                case "robloxplayerbeta":
                case "robloxplayer":
                case "minecraft.windows":
                case "cs2":
                case "valorant-win64-shipping":
                case "fortniteclient-win64-shipping":
                    return true;
                case "javaw":
                    return title.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase) &&
                        !title.StartsWith("Minecraft Launcher", StringComparison.OrdinalIgnoreCase);
                case "steam":
                case "steamwebhelper":
                case "wallpaper32":
                case "wallpaper64":
                    return false;
            }
            const string steamLibrary = @"\steamapps\common\";
            int library = path.IndexOf(steamLibrary, StringComparison.OrdinalIgnoreCase);
            if (library < 0)
                return false;
            string installedFolder = path.Substring(library + steamLibrary.Length).Split('\\')[0];
            return !installedFolder.Equals("wallpaper_engine", StringComparison.OrdinalIgnoreCase) &&
                !installedFolder.Equals("Steamworks Shared", StringComparison.OrdinalIgnoreCase) &&
                !installedFolder.Equals("SteamVR", StringComparison.OrdinalIgnoreCase);
        }

        internal static void MediaKey(MediaAction action)
        {
            keybd_event((byte)action, 0, 1, UIntPtr.Zero);
            keybd_event((byte)action, 0, 3, UIntPtr.Zero);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { internal int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { internal int Size; internal Rect Bounds, Work; internal uint Flags; }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder value, int length);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int length);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect bounds, int size);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    }
}

