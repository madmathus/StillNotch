using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace StillNotch
{
    internal sealed class MacroPower
    {
        internal static readonly Guid Saver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        private readonly string recoveryFile;
        private readonly Func<Guid> activePlan;
        private readonly Action<Guid> setPlan;
        private readonly Action<bool> keepAwake;

        internal MacroPower(string directory) : this(directory, ReadPlan, ApplyPlan, KeepAwake) { }

        internal MacroPower(string directory, Func<Guid> activePlan, Action<Guid> setPlan, Action<bool> keepAwake)
        {
            recoveryFile = Path.Combine(directory, "macro-power-recovery.txt");
            this.activePlan = activePlan;
            this.setPlan = setPlan;
            this.keepAwake = keepAwake;
        }

        internal bool Enabled { get; private set; }

        internal void Enable()
        {
            Recover();
            Guid previous = activePlan();
            if (previous != Saver)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(recoveryFile));
                // Write the original plan before activating Power saver so the next launch can recover.
                File.WriteAllText(recoveryFile, previous.ToString("D"));
            }

            try
            {
                keepAwake(true);
                if (previous != Saver)
                    setPlan(Saver);
                Enabled = true;
            }
            catch
            {
                try { Recover(); }
                finally { keepAwake(false); }
                throw;
            }
        }

        internal void Disable()
        {
            try { Recover(); }
            finally
            {
                keepAwake(false);
                Enabled = false;
            }
        }

        internal void Recover()
        {
            if (!File.Exists(recoveryFile))
                return;
            Guid previous;
            if (Guid.TryParse(File.ReadAllText(recoveryFile).Trim(), out previous) &&
                previous != Guid.Empty && previous != Saver && activePlan() == Saver)
                setPlan(previous);
            File.Delete(recoveryFile);
        }

        private static Guid ReadPlan()
        {
            IntPtr plan;
            uint error = PowerGetActiveScheme(IntPtr.Zero, out plan);
            if (error != 0)
                throw new Win32Exception((int)error);
            try { return (Guid)Marshal.PtrToStructure(plan, typeof(Guid)); }
            finally { LocalFree(plan); }
        }

        private static void ApplyPlan(Guid plan)
        {
            uint error = PowerSetActiveScheme(IntPtr.Zero, ref plan);
            if (error != 0)
                throw new Win32Exception((int)error);
        }

        private static void KeepAwake(bool enabled)
        {
            // This is per-thread. Keep calls on the WPF dispatcher and leave the display timeout to Windows.
            const uint continuous = 0x80000000;
            const uint systemRequired = 0x00000001;
            uint flags = enabled ? continuous | systemRequired : continuous;
            if (SetThreadExecutionState(flags) == 0)
                throw new InvalidOperationException("Windows could not change the sleep request.");
        }

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}

