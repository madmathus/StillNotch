using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace StillNotch
{
    internal static class NightLight
    {
        private const string StateKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
        // Windows 11 CloudStore state envelope, using Bond Compact Binary v1.
        private static readonly byte[] Header = { 0x43, 0x42, 1, 0 };
        private static readonly byte[] Envelope = { 0x0A, 2, 1, 0, 0x2A, 6 };
        private static readonly byte[] PayloadHeader = { 0x2A, 0x2B, 0x0E };
        private static readonly byte[] StatusField = { 0x10, 0 };
        private static readonly byte[] CauseField = { 0xD0, 10 };
        private static readonly byte[] ChangeTimeField = { 0xC6, 20 };
        private static readonly byte[] UsableField = { 0xC2, 30 };
        private static ulong lastWritten;

        internal static bool Read()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(StateKey))
                return Parse(ReadBlob(key)).Enabled;
        }

        internal static bool Toggle()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(StateKey, true))
            {
                byte[] data = ReadBlob(key);
                DateTimeOffset now = DateTimeOffset.UtcNow;
                bool enabled;
                ulong timestamp;
                byte[] replacement = ToggleBlob(data, now, lastWritten, out enabled, out timestamp);
                // Avoid overwriting a simultaneous toggle detected between the initial read and write.
                if (!data.SequenceEqual(ReadBlob(key)))
                    throw new IOException("Night light changed in Windows. Try again.");
                key.SetValue("Data", replacement, RegistryValueKind.Binary);
                lastWritten = timestamp;
                return enabled;
            }
        }

        private sealed class State
        {
            internal bool Enabled;
            internal byte? Usable;
            internal ulong Modified;
        }

        private static State Parse(byte[] data)
        {
            using (var input = new MemoryStream(data, false))
            {
                Expect(input, Header);
                Expect(input, Envelope);
                var state = new State { Modified = ReadInteger(input) };
                Expect(input, PayloadHeader);
                ulong length = ReadInteger(input);
                if (length < 5 || length > 100 || input.Length - input.Position != (long)length + 3)
                    throw new InvalidDataException("Unknown Night light payload length.");

                Expect(input, Header);
                int field = input.ReadByte();
                if (field == StatusField[0])
                {
                    Expect(input, 0);
                    state.Enabled = true;
                    field = input.ReadByte();
                }
                if (field == CauseField[0])
                {
                    Expect(input, CauseField[1]);
                    if (ReadInteger(input) > 2)
                        throw new InvalidDataException("Unknown Night light transition.");
                    field = input.ReadByte();
                }
                if (field == ChangeTimeField[0])
                {
                    Expect(input, ChangeTimeField[1]);
                    ReadInteger(input);
                    field = input.ReadByte();
                }
                if (field == UsableField[0])
                {
                    Expect(input, UsableField[1]);
                    int usable = input.ReadByte();
                    if (usable == 0)
                        throw new NotSupportedException("Windows reports that Night light is unavailable.");
                    if (usable != 1)
                        throw new InvalidDataException("Unknown Night light capability.");
                    state.Usable = (byte)usable;
                    field = input.ReadByte();
                }
                if (field != 0)
                    throw new InvalidDataException("Unknown Night light field.");
                Expect(input, 0, 0, 0);
                if (input.Position != input.Length)
                    throw new InvalidDataException("Unexpected trailing Night light data.");
                return state;
            }
        }

        internal static byte[] ToggleBlob(byte[] data, DateTimeOffset now, ulong lastModified,
            out bool enabled, out ulong modified)
        {
            State state = Parse(data);
            enabled = !state.Enabled;
            modified = Math.Max((ulong)now.ToUnixTimeSeconds(), checked(Math.Max(state.Modified, lastModified) + 2));
            using (var payload = new MemoryStream())
            using (var output = new MemoryStream())
            {
                Write(payload, Header);
                if (enabled)
                    Write(payload, StatusField);
                Write(payload, CauseField);
                WriteInteger(payload, 2);
                Write(payload, ChangeTimeField);
                WriteInteger(payload, (ulong)now.ToFileTime());
                if (state.Usable.HasValue)
                {
                    Write(payload, UsableField);
                    payload.WriteByte(state.Usable.Value);
                }
                payload.WriteByte(0);
                Write(output, Header);
                Write(output, Envelope);
                WriteInteger(output, modified);
                Write(output, PayloadHeader);
                WriteInteger(output, (ulong)payload.Length);
                payload.WriteTo(output);
                Write(output, 0, 0, 0);
                return output.ToArray();
            }
        }

        private static byte[] ReadBlob(RegistryKey key)
        {
            var data = key == null ? null : key.GetValue("Data") as byte[];
            if (data == null || data.Length > 160)
                throw new InvalidDataException("Night light state is unavailable.");
            return data;
        }

        private static void Expect(Stream stream, params byte[] bytes)
        {
            foreach (byte value in bytes)
                if (stream.ReadByte() != value)
                    throw new InvalidDataException("Unknown Night light record format.");
        }

        private static ulong ReadInteger(Stream stream)
        {
            ulong value = 0;
            for (int shift = 0; shift <= 63; shift += 7)
            {
                int next = stream.ReadByte();
                if (next < 0 || (shift == 63 && next > 1))
                    throw new InvalidDataException("Invalid Night light integer.");
                value |= (ulong)(next & 0x7f) << shift;
                if ((next & 0x80) == 0)
                    return value;
            }
            throw new InvalidDataException("Invalid Night light integer.");
        }

        private static void WriteInteger(Stream stream, ulong value)
        {
            while (value >= 128)
            {
                stream.WriteByte((byte)(0x80 | (value & 0x7f)));
                value >>= 7;
            }
            stream.WriteByte((byte)value);
        }

        private static void Write(Stream stream, params byte[] bytes)
        {
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}

