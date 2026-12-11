using System;
using System.IO;
using System.Web.Script.Serialization;

namespace StillNotch
{
    internal sealed class Evening
    {
        private readonly string path;
        private State state;

        public sealed class State
        {
            public bool Enabled { get; set; }
            public long? Night { get; set; }
            public int? AppsBefore { get; set; }
            public int? SystemBefore { get; set; }
            public bool Restore { get; set; }
        }

        internal Evening(string directory)
        {
            path = Path.Combine(directory, "evening.json");
            try
            {
                state = new JavaScriptSerializer().Deserialize<State>(File.ReadAllText(path));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            if (state == null)
                state = new State();
        }

        internal bool Enabled { get { return state.Enabled; } }

        internal void Toggle(DateTime now)
        {
            Commit(new State
            {
                Enabled = !state.Enabled,
                Night = state.Night,
                AppsBefore = state.AppsBefore,
                SystemBefore = state.SystemBefore,
                Restore = state.Restore
            });
            Check(now);
        }

        internal void ManualTheme(bool dark, DateTime now)
        {
            Theme.Set(dark);
            var night = NightAt(now);
            if (state.Enabled && night.HasValue)
                Commit(new State { Enabled = true, Night = night.Value.Ticks });
        }

        internal void Check(DateTime now)
        {
            DateTime? scheduledNight = state.Enabled ? NightAt(now) : null;
            long? night = scheduledNight.HasValue ? (long?)scheduledNight.Value.Ticks : null;
            if (state.Night.HasValue && state.Night != night)
            {
                if (state.Restore && Theme.Current() == "Dark")
                    Theme.Apply(state.AppsBefore, state.SystemBefore);
                Commit(new State { Enabled = state.Enabled });
            }

            if (night.HasValue && state.Night != night)
            {
                var previous = Theme.Read();
                bool wasDark = previous.Item1 == 0 && previous.Item2 == 0;
                Commit(new State
                {
                    Enabled = true, Night = night, Restore = !wasDark,
                    AppsBefore = previous.Item1, SystemBefore = previous.Item2
                });
                if (!wasDark)
                {
                    try { Theme.Set(true); }
                    catch
                    {
                        Commit(new State { Enabled = true });
                        throw;
                    }
                }
            }
        }

        internal static DateTime? NightAt(DateTime now)
        {
            if (now.Hour >= 19)
                return now.Date;
            if (now.Hour < 7)
                return now.Date.AddDays(-1);
            return null;
        }

        private void Commit(State next)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(next));
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
            state = next;
        }
    }
}

