using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace StillNotch
{
    internal sealed class Media
    {
        private GlobalSystemMediaTransportControlsSessionManager manager;
        private DateTime retryAfter;
        private static readonly MethodInfo AsTaskMethod = typeof(WindowsRuntimeSystemExtensions).GetMethods()
            .Single(method => method.Name == "AsTask" && method.IsGenericMethodDefinition &&
                method.GetParameters().Length == 1 &&
                method.GetParameters()[0].ParameterType.GetGenericTypeDefinition().FullName ==
                "Windows.Foundation.IAsyncOperation`1");

        internal sealed class Track
        {
            internal string Title;
            internal string Artist;
            internal bool Playing;
        }

        internal async Task<Track> ReadAsync()
        {
            try
            {
                var session = await SessionAsync();
                if (session == null)
                    return null;

                var properties = await Await<GlobalSystemMediaTransportControlsSessionMediaProperties>(
                    session.TryGetMediaPropertiesAsync());
                var playback = session.GetPlaybackInfo();
                return new Track
                {
                    Title = properties.Title,
                    Artist = properties.Artist,
                    Playing = playback != null &&
                        playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                };
            }
            catch (Exception)
            {
                manager = null;
                retryAfter = DateTime.UtcNow.AddMinutes(1);
                return null;
            }
        }

        internal async Task SendAsync(MediaAction action)
        {
            try
            {
                var session = await SessionAsync();
                if (session != null)
                {
                    bool handled;
                    switch (action)
                    {
                        case MediaAction.Previous:
                            handled = await Await<bool>(session.TrySkipPreviousAsync());
                            break;
                        case MediaAction.Next:
                            handled = await Await<bool>(session.TrySkipNextAsync());
                            break;
                        default:
                            handled = await Await<bool>(session.TryTogglePlayPauseAsync());
                            break;
                    }
                    if (handled)
                        return;
                }
            }
            catch (Exception)
            {
                manager = null;
                retryAfter = DateTime.UtcNow.AddMinutes(1);
            }

            Desktop.MediaKey(action);
        }

        private async Task<GlobalSystemMediaTransportControlsSession> SessionAsync()
        {
            if (manager == null && DateTime.UtcNow >= retryAfter)
                manager = await Await<GlobalSystemMediaTransportControlsSessionManager>(
                    GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            return manager == null ? null : manager.GetCurrentSession();
        }

        private static Task<T> Await<T>(object operation)
        {
            return (Task<T>)AsTaskMethod.MakeGenericMethod(typeof(T)).Invoke(null, new[] { operation });
        }
    }

    internal enum MediaAction { Next = 0xB0, Previous = 0xB1, PlayPause = 0xB3 }
}

