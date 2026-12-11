using System;
using System.Runtime.InteropServices;
using System.Text;

namespace StillNotch
{
    internal static class Desktop
    {
        internal const int HotkeyMessage = 0x0312;
        internal const int ShortcutId = 1;

        internal static bool RegisterShortcut(IntPtr window)
        {
            const uint altCtrlNoRepeat = 0x4003;
            return RegisterHotKey(window, ShortcutId, altCtrlNoRepeat, 0x20);
        }

        internal static void UnregisterShortcut(IntPtr window)
        {
            UnregisterHotKey(window, ShortcutId);
        }

        internal static bool IsFullscreen(IntPtr ownWindow)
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

