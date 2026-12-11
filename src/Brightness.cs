using System;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;

namespace StillNotch
{
    internal static class Brightness
    {
        internal static double? Read(IntPtr window, string displayDevice, bool singleDisplay)
        {
            return Adjust(window, displayDevice, singleDisplay, null);
        }

        internal static bool Set(IntPtr window, string displayDevice, bool singleDisplay, double percentage)
        {
            return Adjust(window, displayDevice, singleDisplay, percentage).HasValue;
        }

        private static double? Adjust(IntPtr window, string displayDevice, bool singleDisplay, double? target)
        {
            double? result = External(window, target);
            return result.HasValue ? result : Internal(displayDevice, singleDisplay, target);
        }

        private static double? External(IntPtr window, double? target)
        {
            IntPtr monitor = MonitorFromWindow(window, 2);
            uint count;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out count) || count == 0 || count > 16)
                return null;

            var monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, monitors))
                return null;
            try
            {
                // A normal display has one physical handle. Avoid changing multiple tiled panels blindly.
                if (count != 1)
                    return null;
                IntPtr physical = monitors[0].Handle;
                uint min, current, max;
                bool native = GetMonitorBrightness(physical, out min, out current, out max) && max > min;
                if (!native)
                {
                    min = 0;
                    if (!GetVCPFeatureAndVCPFeatureReply(physical, 0x10, IntPtr.Zero, out current, out max) || max == 0)
                        return null;
                }
                if (!target.HasValue)
                    return Math.Max(0, Math.Min(100, 100.0 * ((double)current - min) / (max - min)));

                uint desired = min + (uint)Math.Round(target.Value * (max - min) / 100);
                bool applied = native ? SetMonitorBrightness(physical, desired) : SetVCPFeature(physical, 0x10, desired);
                return applied ? target : null;
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }

        private static double? Internal(string displayDevice, bool singleDisplay, double? target)
        {
            using (var search = new ManagementObjectSearcher(@"root\wmi",
                target.HasValue ? "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE" :
                    "SELECT * FROM WmiMonitorBrightness WHERE Active = TRUE"))
            using (var devices = search.Get())
            {
                foreach (ManagementObject display in devices)
                {
                    using (display)
                    {
                        string instance = display["InstanceName"] as string;
                        if (displayDevice != null && !Matches(instance, displayDevice) ||
                            displayDevice == null && !singleDisplay)
                            continue;
                        if (!target.HasValue)
                            return Convert.ToDouble(display["CurrentBrightness"], CultureInfo.InvariantCulture);
                        using (var parameters = display.GetMethodParameters("WmiSetBrightness"))
                        {
                            parameters["Timeout"] = (uint)0;
                            parameters["Brightness"] = (byte)Math.Round(target.Value);
                            using (var result = display.InvokeMethod("WmiSetBrightness", parameters, null))
                                return result != null && Convert.ToUInt32(result["ReturnValue"], CultureInfo.InvariantCulture) == 0
                                    ? target : null;
                        }
                    }
                }
            }
            return null;
        }

        private static bool Matches(string instance, string displayDevice)
        {
            if (string.IsNullOrEmpty(instance))
                return false;
            string[] parts = displayDevice.Split('#');
            if (parts.Length < 3)
                return false;
            string hardware = @"DISPLAY\" + parts[1] + @"\" + parts[2];
            return instance.Equals(hardware, StringComparison.OrdinalIgnoreCase) ||
                instance.StartsWith(hardware + "_", StringComparison.OrdinalIgnoreCase);
        }

        internal static string MonitorInterface(string adapterDeviceName)
        {
            var device = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            for (uint index = 0; index < 8; index++)
            {
                if (!EnumDisplayDevices(adapterDeviceName, index, ref device, 1))
                    break;
                if ((device.Flags & 1) != 0 && !string.IsNullOrWhiteSpace(device.DeviceId))
                    return device.DeviceId;
            }
            return null;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PhysicalMonitor
        {
            internal IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            internal int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceString;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceKey;
        }

        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string adapter, uint index, ref DisplayDevice device, uint flags);
        [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
        [DllImport("dxva2.dll")] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] handles);
        [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr monitor, uint brightness);
        [DllImport("dxva2.dll")]
        private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor, byte code, IntPtr type,
            out uint current, out uint maximum);
        [DllImport("dxva2.dll")] private static extern bool SetVCPFeature(IntPtr monitor, byte code, uint value);
        [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] handles);
    }
}

