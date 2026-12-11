using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace StillNotch
{
    internal sealed class Media
    {
        private GlobalSystemMediaTransportControlsSessionManager manager;
        private DateTime retryAfter;
        private string artworkKey;
        private BitmapSource artwork;
        private DateTime artworkRetry;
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
            internal TimeSpan Position;
            internal TimeSpan Duration;
            internal DateTimeOffset PositionUpdated;
            internal double Rate;
            internal BitmapSource Artwork;

            internal double FractionAt(DateTimeOffset now)
            {
                if (Duration <= TimeSpan.Zero)
                    return 0;
                double elapsed = Playing && PositionUpdated != default(DateTimeOffset)
                    ? Math.Max(0, (now - PositionUpdated).TotalSeconds) * Rate
                    : 0;
                return Math.Max(0, Math.Min(1, (Position.TotalSeconds + elapsed) / Duration.TotalSeconds));
            }
        }

        internal async Task<Track> ReadAsync()
        {
            try
            {
                var session = await SessionAsync();
                if (session == null)
                {
                    ReleaseArtwork();
                    return null;
                }

                var properties = await Await<GlobalSystemMediaTransportControlsSessionMediaProperties>(
                    session.TryGetMediaPropertiesAsync());
                var playback = session.GetPlaybackInfo();
                var timeline = session.GetTimelineProperties();
                double rate = playback == null ? 1 : playback.PlaybackRate.GetValueOrDefault(1);
                await UpdateArtwork(session.SourceAppUserModelId + "\n" + properties.Title + "\n" +
                    properties.Artist + "\n" + properties.AlbumTitle, properties.Thumbnail);
                return new Track
                {
                    Title = properties.Title,
                    Artist = properties.Artist,
                    Playing = playback != null &&
                        playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    Position = timeline == null ? TimeSpan.Zero : timeline.Position - timeline.StartTime,
                    Duration = timeline == null ? TimeSpan.Zero : timeline.EndTime - timeline.StartTime,
                    PositionUpdated = timeline == null ? default(DateTimeOffset) : timeline.LastUpdatedTime,
                    Rate = rate > 0 && rate <= 16 ? rate : 1,
                    Artwork = artwork
                };
            }
            catch (Exception)
            {
                manager = null;
                retryAfter = DateTime.UtcNow.AddMinutes(1);
                ReleaseArtwork();
                return null;
            }
        }

        internal void ReleaseArtwork()
        {
            artwork = null;
            artworkKey = null;
        }

        private async Task UpdateArtwork(string key, IRandomAccessStreamReference thumbnail)
        {
            if (key != artworkKey)
            {
                artworkKey = key;
                artwork = null;
                artworkRetry = DateTime.MinValue;
            }
            if (artwork != null || thumbnail == null || DateTime.UtcNow < artworkRetry)
                return;

            artworkRetry = DateTime.UtcNow.AddSeconds(15);
            try
            {
                using (var source = await Await<IRandomAccessStreamWithContentType>(thumbnail.OpenReadAsync()))
                {
                    if (source.Size == 0 || source.Size > 3 * 1024 * 1024)
                        return;
                    uint length = (uint)source.Size;
                    using (var reader = new DataReader(source))
                    {
                        if (await Await<uint>(reader.LoadAsync(length)) != length)
                            return;
                        var bytes = new byte[length];
                        reader.ReadBytes(bytes);
                        artwork = await Task.Run(() => DecodeArtwork(bytes));
                    }
                }
            }
            catch (Exception) { }
        }

        private static BitmapSource DecodeArtwork(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes, false))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 360;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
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

