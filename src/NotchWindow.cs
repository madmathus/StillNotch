using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace StillNotch
{
    internal sealed class NotchWindow : Window
    {
        private const double SmallWidth = 154;
        private const double LargeWidth = 352;
        private const double SmallHeight = 38;
        private const double LargeHeight = 407;
        private const double WeatherHeight = 62;

        private static readonly Brush Ink = ColorBrush("#F4F4F1");
        private static readonly Brush Muted = ColorBrush("#B1B1BB");
        private static readonly Brush Accent = ColorBrush("#BAE7C7");
        private static readonly Brush TimerAccent = ColorBrush("#F1CB92");
        private static readonly Brush Surface = ColorBrush("#101014");
        private static readonly Brush Edge = ColorBrush("#35353E");
        private static readonly Brush Tile = ColorBrush("#222229");
        private static readonly Brush Hover = ColorBrush("#34343E");
        private static readonly Brush Clear = Brushes.Transparent;

        private readonly Border shell;
        private readonly Button toggle;
        private readonly StackPanel controls;
        private readonly TextBlock pillText;
        private readonly Ellipse pillDot;
        private readonly Border mediaCard;
        private readonly Border artworkShade;
        private readonly WaveProgress progress;
        private readonly TextBlock title;
        private readonly TextBlock artist;
        private readonly Button play;
        private readonly TextBlock mode;
        private readonly LevelSlider brightnessSlider;
        private readonly LevelSlider volumeSlider;
        private readonly DispatcherTimer levelWrites;
        private readonly Button weatherButton;
        private readonly StackPanel weatherPanel;
        private readonly TextBox weatherZip;
        private readonly TextBlock weatherReading;
        private readonly Button weatherLoad;
        private readonly ToggleButton nightLight;
        private readonly Border nightTrack;
        private readonly Ellipse nightThumb;
        private readonly TextBlock nightStatus;
        private readonly TextBlock timerText;
        private readonly Button clearTimer;
        private readonly Button update;
        private readonly DispatcherTimer heartbeat;
        private readonly DispatcherTimer checkTimer;
        private readonly bool performanceCheck;
        private Weather weather;
        private bool weatherBusy;
        private bool levelsBusy;
        private double? pendingBrightness;
        private double? pendingVolume;
        private string displayDevice;
        private bool singleDisplay;
        private Media media;
        private Media.Track track;
        private DateTime? timerEnd;
        private DateTime lastClockMinute;
        private DateTime lastMediaPoll;
        private bool timerDone;
        private bool expanded;
        private bool mediaBusy;
        private bool commandBusy;
        private bool checking;
        private bool updatePrompt;
        private bool shortcut;
        private bool closing;
        private IntPtr handle;
        private Updates.StagedUpdate ready;

        internal NotchWindow() : this(false) { }

        internal NotchWindow(bool performanceCheck)
        {
            this.performanceCheck = performanceCheck;
            Title = "StillNotch";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Clear;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI");

            shell = new Border
            {
                Width = SmallWidth, Height = SmallHeight, CornerRadius = new CornerRadius(20),
                Background = Surface, BorderBrush = Edge, BorderThickness = new Thickness(1), ClipToBounds = true
            };
            Content = shell;
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            layout.RowDefinitions.Add(new RowDefinition());
            shell.Child = layout;

            var header = new StackPanel { Orientation = Orientation.Horizontal };
            pillDot = new Ellipse
            {
                Width = 7, Height = 7, Fill = Accent, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 8, 0)
            };
            header.Children.Add(pillDot);
            pillText = Label("", 13, Ink, FontWeights.SemiBold);
            header.Children.Add(pillText);
            toggle = MakeButton(header, ChangeExpansion, Clear);
            toggle.Height = 36;
            AutomationProperties.SetName(toggle, "Show StillNotch controls");
            layout.Children.Add(toggle);

            controls = new StackPanel
            {
                Margin = new Thickness(14, 7, 14, 0), Visibility = Visibility.Collapsed
            };
            Grid.SetRow(controls, 1);
            layout.Children.Add(controls);

            mediaCard = new Border
            {
                Background = Tile, CornerRadius = new CornerRadius(12)
            };
            var mediaLayout = new Grid();
            mediaCard.Child = mediaLayout;
            artworkShade = new Border
            {
                CornerRadius = mediaCard.CornerRadius, Visibility = Visibility.Collapsed,
                Background = new LinearGradientBrush(Color.FromArgb(154, 10, 11, 16),
                    Color.FromArgb(224, 10, 11, 16), 90)
            };
            mediaLayout.Children.Add(artworkShade);
            var mediaControls = new StackPanel { Margin = new Thickness(11, 8, 11, 7) };
            mediaLayout.Children.Add(mediaControls);
            title = Label("No track detected", 15, Ink, FontWeights.SemiBold);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            artist = Label("Media controls", 12, Muted, FontWeights.Normal);
            artist.TextTrimming = TextTrimming.CharacterEllipsis;
            mediaControls.Children.Add(title);
            mediaControls.Children.Add(artist);
            play = MediaButton("?", "Play or pause", delegate { SendMedia(MediaAction.PlayPause); });
            var playback = Row(
                MediaButton("?", "Previous track", delegate { SendMedia(MediaAction.Previous); }),
                play,
                MediaButton("?", "Next track", delegate { SendMedia(MediaAction.Next); }));
            playback.Margin = new Thickness(0, 2, 0, 0);
            mediaControls.Children.Add(playback);
            progress = new WaveProgress { Height = 19, Visibility = Visibility.Hidden, Margin = new Thickness(2, 1, 2, 0) };
            AutomationProperties.SetName(progress, "Playback progress");
            mediaControls.Children.Add(progress);
            controls.Children.Add(mediaCard);

            mode = Label("", 12, Accent, FontWeights.SemiBold);
            controls.Children.Add(Heading("Appearance", mode));
            controls.Children.Add(Row(
                MakeButton("Dark", delegate { SetTheme(true); }, Tile),
                MakeButton("Light", delegate { SetTheme(false); }, Tile)));
            var levels = new UniformGrid { Rows = 1, Columns = 2, Margin = new Thickness(3, 8, 3, 1) };
            brightnessSlider = new LevelSlider("Brightness", Ink, Muted) { Margin = new Thickness(0, 0, 8, 0) };
            volumeSlider = new LevelSlider("Volume", Ink, Muted) { Margin = new Thickness(8, 0, 0, 0) };
            levels.Children.Add(brightnessSlider);
            levels.Children.Add(volumeSlider);
            controls.Children.Add(levels);
            levelWrites = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
            levelWrites.Tick += delegate { WriteLevels(); };
            brightnessSlider.Adjusted += delegate(double level) { pendingBrightness = level; QueueLevels(); };
            volumeSlider.Adjusted += delegate(double level) { pendingVolume = level; QueueLevels(); };

            var nightLabel = new DockPanel { LastChildFill = true };
            nightThumb = new Ellipse { Fill = Ink, Width = 10, Height = 10, Margin = new Thickness(2) };
            nightTrack = new Border
            {
                Width = 26, Height = 14, CornerRadius = new CornerRadius(7),
                VerticalAlignment = VerticalAlignment.Center, Child = nightThumb
            };
            DockPanel.SetDock(nightTrack, Dock.Right);
            nightLabel.Children.Add(nightTrack);
            nightStatus = Label("", 12, Muted, FontWeights.Normal);
            nightStatus.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(nightStatus, Dock.Right);
            nightLabel.Children.Add(nightStatus);
            nightLabel.Children.Add(Label("Night light", 12, Ink, FontWeights.SemiBold));
            nightLight = new ToggleButton
            {
                Content = nightLabel, Background = Tile, Height = 32,
                Margin = new Thickness(0, 5, 0, 0), Padding = new Thickness(9, 0, 9, 0),
                Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Template = ButtonTemplate(typeof(ToggleButton))
            };
            nightLight.Click += delegate { ToggleNightLight(); };
            AutomationProperties.SetName(nightLight, "Night light");
            controls.Children.Add(nightLight);

            timerText = Label("", 12, TimerAccent, FontWeights.SemiBold);
            controls.Children.Add(Heading("Quick timer", timerText));
            clearTimer = MakeButton("Clear", ClearTimer, Clear);
            AutomationProperties.SetName(clearTimer, "Clear timer");
            controls.Children.Add(Row(
                MakeButton("5 min", delegate { StartTimer(5); }, Tile),
                MakeButton("15 min", delegate { StartTimer(15); }, Tile),
                MakeButton("25 min", delegate { StartTimer(25); }, Tile),
                clearTimer));

            weatherPanel = new StackPanel { Margin = new Thickness(3, 5, 3, 0), Visibility = Visibility.Collapsed };
            weatherReading = Label("", 12, Ink, FontWeights.SemiBold);
            weatherReading.TextTrimming = TextTrimming.CharacterEllipsis;
            weatherPanel.Children.Add(weatherReading);
            var zipRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 4, 0, 0) };
            weatherLoad = MakeButton("Get weather", LoadWeather, Tile);
            weatherLoad.Width = 105;
            DockPanel.SetDock(weatherLoad, Dock.Right);
            zipRow.Children.Add(weatherLoad);
            weatherZip = new TextBox
            {
                Height = 32, MaxLength = 5, Background = Tile, Foreground = Ink, BorderBrush = Edge,
                CaretBrush = Ink, Padding = new Thickness(7, 0, 7, 0), VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            AutomationProperties.SetName(weatherZip, "US ZIP code");
            weatherZip.ToolTip = "US ZIP code";
            weatherZip.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    LoadWeather();
                    e.Handled = true;
                }
            };
            zipRow.Children.Add(weatherZip);
            weatherPanel.Children.Add(zipRow);
            controls.Children.Add(weatherPanel);

            var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 4, 0, 0) };
            var quit = MakeButton("Quit", Close, Clear);
            quit.Width = 48;
            DockPanel.SetDock(quit, Dock.Right);
            footer.Children.Add(quit);
            weatherButton = MakeButton("Weather", ToggleWeather, Clear);
            weatherButton.Width = 115;
            weatherButton.ToolTip = "Current conditions";
            AutomationProperties.SetName(weatherButton, "Weather");
            DockPanel.SetDock(weatherButton, Dock.Right);
            footer.Children.Add(weatherButton);
            update = MakeButton("Check for updates", UpdateClicked, Clear);
            update.Foreground = Muted;
            update.HorizontalContentAlignment = HorizontalAlignment.Left;
            footer.Children.Add(update);
            controls.Children.Add(footer);

            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(WindowMessage);
                shortcut = !performanceCheck && Desktop.RegisterShortcut(handle);
                toggle.ToolTip = shortcut ? "Open controls � Ctrl + Alt + Space" : "Open controls";
            };

            heartbeat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            heartbeat.Tick += delegate { Tick(); };
            checkTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(4) };
            checkTimer.Tick += delegate { Check(false); };
            Loaded += delegate
            {
                Position();
                Tick();
                heartbeat.Start();
                if (!performanceCheck)
                {
                    checkTimer.Start();
                    Check(false);
                }
            };
            SizeChanged += delegate { Position(); };
            Deactivated += delegate { if (expanded) ChangeExpansion(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (expanded && e.Key == Key.Escape)
                {
                    ChangeExpansion();
                    e.Handled = true;
                }
            };
            Closed += delegate
            {
                heartbeat.Stop();
                checkTimer.Stop();
                levelWrites.Stop();
                if (shortcut)
                    Desktop.UnregisterShortcut(handle);
            };

            RefreshTimer();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (ready != null)
            {
                try { ready.Start(false); }
                catch (Exception) { }
            }
            closing = true;
            base.OnClosing(e);
        }

        private IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x007e || message == 0x001a)
                Position();
            if (message == Desktop.HotkeyMessage && wParam.ToInt32() == Desktop.ShortcutId && IsVisible)
            {
                if (!expanded)
                    Activate();
                ChangeExpansion();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void Tick()
        {
            var now = DateTime.Now;
            var minute = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
            if (minute != lastClockMinute)
            {
                lastClockMinute = minute;
                if (!timerEnd.HasValue && !timerDone)
                    RefreshPill();
            }

            bool fullscreen = Desktop.IsFullscreen(handle) && !performanceCheck;
            if (fullscreen && IsVisible)
            {
                if (expanded)
                    ChangeExpansion();
                Hide();
            }
            else if (!fullscreen && !IsVisible)
            {
                Show();
            }

            if (timerEnd.HasValue)
                RefreshTimer();
            if (expanded)
            {
                RefreshProgress();
                if (DateTime.UtcNow - lastMediaPoll >= TimeSpan.FromSeconds(3))
                    RefreshMedia();
            }
        }

        private void Position()
        {
            Rect area = SystemParameters.WorkArea;
            double left = area.Left + (area.Width - shell.Width) / 2;
            if (Left != left)
                Left = left;
            if (Top != area.Top + 8)
                Top = area.Top + 8;
        }

        private void ChangeExpansion()
        {
            expanded = !expanded;
            AutomationProperties.SetName(toggle, expanded ? "Hide StillNotch controls" : "Show StillNotch controls");
            if (expanded)
            {
                if (media == null)
                    media = new Media();
                RefreshTheme();
                RefreshNightLight();
                RefreshMedia();
                brightnessSlider.ApplyTemplateStyle();
                volumeSlider.ApplyTemplateStyle();
                ReadLevels();
                controls.Visibility = Visibility.Visible;
                toggle.Focus();
            }
            else
            {
                controls.Visibility = Visibility.Collapsed;
                weatherPanel.Visibility = Visibility.Collapsed;
                ShowTrack(null);
                media.ReleaseArtwork();
            }

            Animate(FrameworkElement.WidthProperty, expanded ? LargeWidth : SmallWidth);
            Animate(FrameworkElement.HeightProperty, expanded ? LargeHeight : SmallHeight);
        }

        private void Animate(DependencyProperty property, double target)
        {
            double current = (double)shell.GetValue(property);
            shell.BeginAnimation(property, null);
            shell.SetValue(property, target);
            if (SystemParameters.ClientAreaAnimation)
            {
                shell.BeginAnimation(property, new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(185))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
            }
        }

        private void RefreshTheme()
        {
            try { mode.Text = Theme.Current(); }
            catch (Exception) { mode.Text = "Unavailable"; }
        }

        private void SetTheme(bool dark)
        {
            try { Theme.Set(dark); RefreshTheme(); }
            catch (Exception) { mode.Text = "Could not apply"; }
        }

        private void RefreshNightLight()
        {
            try { ShowNightLight(NightLight.Read()); }
            catch (Exception) { ShowNightLight(null); }
        }

        private void ToggleNightLight()
        {
            try { ShowNightLight(NightLight.Toggle()); }
            catch (Exception) { ShowNightLight(null); }
        }

        private void ShowNightLight(bool? enabled)
        {
            bool active = enabled == true;
            nightLight.IsChecked = active;
            nightStatus.Text = !enabled.HasValue ? "Unavailable" : active ? "On" : "Off";
            nightTrack.Background = active ? Accent : Edge;
            nightThumb.HorizontalAlignment = active ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            nightThumb.Fill = active ? Surface : Ink;
        }

        private async void ReadLevels()
        {
            var screen = System.Windows.Forms.Screen.FromHandle(handle);
            displayDevice = Brightness.MonitorInterface(screen.DeviceName);
            singleDisplay = System.Windows.Forms.Screen.AllScreens.Length == 1;
            IntPtr currentWindow = handle;
            string device = displayDevice;
            bool oneDisplay = singleDisplay;
            var audio = Task.Run(() => ReadLevel(() => Volume.Read()));
            var display = Task.Run(() => ReadLevel(() => Brightness.Read(currentWindow, device, oneDisplay)));
            double? volume = await audio;
            if (!closing && !levelsBusy && !pendingVolume.HasValue)
                volumeSlider.ShowLevel(volume);
            double? brightness = await display;
            if (!closing && !levelsBusy && !pendingBrightness.HasValue)
                brightnessSlider.ShowLevel(brightness);
        }

        private static double? ReadLevel(Func<double?> read)
        {
            try { return read(); }
            catch (Exception) { return null; }
        }

        private void QueueLevels()
        {
            if (!levelsBusy && !closing)
                levelWrites.Start();
        }

        private async void WriteLevels()
        {
            levelWrites.Stop();
            levelsBusy = true;
            double? volume = pendingVolume;
            double? brightness = pendingBrightness;
            pendingVolume = null;
            pendingBrightness = null;

            var audio = volume.HasValue ? Task.Run(() => ReadLevel(() =>
            {
                Volume.Set(volume.Value);
                return volume;
            })) : null;

            IntPtr currentWindow = handle;
            string device = displayDevice;
            bool oneDisplay = singleDisplay;
            var display = brightness.HasValue ? Task.Run(() => ReadLevel(() =>
                Brightness.Set(currentWindow, device, oneDisplay, brightness.Value) ? brightness : null)) : null;

            if (audio != null)
            {
                double? result = await audio;
                if (!result.HasValue && !pendingVolume.HasValue && !closing)
                    volumeSlider.ShowLevel(null);
            }
            if (display != null)
            {
                double? result = await display;
                if (!result.HasValue && !pendingBrightness.HasValue && !closing)
                    brightnessSlider.ShowLevel(null);
            }
            levelsBusy = false;
            if (pendingVolume.HasValue || pendingBrightness.HasValue)
                QueueLevels();
        }

        private void ToggleWeather()
        {
            bool open = weatherPanel.Visibility != Visibility.Visible;
            weatherPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            Animate(FrameworkElement.HeightProperty, LargeHeight + (open ? WeatherHeight : 0));
            if (!open)
                return;
            if (weather == null)
            {
                weather = new Weather(System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StillNotch"));
                weatherZip.Text = weather.SavedZip();
            }
            if (Weather.ValidZip(weatherZip.Text))
                LoadWeather();
            else
            {
                weatherReading.Text = "Enter your US ZIP code";
                weatherZip.Focus();
            }
        }

        private async void LoadWeather()
        {
            if (weatherBusy || weather == null)
                return;
            string zip = weatherZip.Text.Trim();
            if (!Weather.ValidZip(zip))
            {
                weatherReading.Text = "Enter a 5-digit US ZIP code";
                return;
            }

            weatherBusy = true;
            weatherZip.IsEnabled = false;
            weatherLoad.IsEnabled = false;
            weatherReading.Text = "Loading weather.";
            try
            {
                var reading = await Task.Run(() => weather.Read(zip));
                weatherReading.Text = reading.Place + "  �  " + reading.Temperature + "  �  " + reading.Condition;
                weatherButton.Content = "Weather � " + reading.Temperature;
            }
            catch (Exception)
            {
                weatherReading.Text = "Weather unavailable � try again";
            }
            finally
            {
                weatherBusy = false;
                weatherZip.IsEnabled = true;
                weatherLoad.IsEnabled = true;
            }
        }

        private async void RefreshMedia()
        {
            if (mediaBusy || commandBusy)
                return;

            mediaBusy = true;
            lastMediaPoll = DateTime.UtcNow;
            try
            {
                var current = await media.ReadAsync();
                if (expanded)
                    ShowTrack(current);
                else
                    media.ReleaseArtwork();
            }
            finally { mediaBusy = false; }
        }

        private void ShowTrack(Media.Track current)
        {
            var previousArtwork = track == null ? null : track.Artwork;
            track = current;
            title.Text = track == null || string.IsNullOrWhiteSpace(track.Title) ? "No track detected" : track.Title;
            title.ToolTip = track == null ? null : track.Title;
            artist.Text = track == null || string.IsNullOrWhiteSpace(track.Artist) ? "Media controls" : track.Artist;
            artist.ToolTip = track == null ? null : track.Artist;
            play.Content = track != null && track.Playing ? "?" : "?";
            var artwork = track == null ? null : track.Artwork;
            if (artwork != previousArtwork)
            {
                mediaCard.Background = artwork == null ? Tile : new ImageBrush(artwork) { Stretch = Stretch.UniformToFill };
                artworkShade.Visibility = artwork == null ? Visibility.Collapsed : Visibility.Visible;
            }
            RefreshProgress();
            RefreshPill();
        }

        private void RefreshProgress()
        {
            bool hasTimeline = track != null && track.Duration > TimeSpan.Zero;
            progress.Visibility = hasTimeline ? Visibility.Visible : Visibility.Hidden;
            if (hasTimeline)
            {
                double rate = track.Playing ? track.Rate / track.Duration.TotalSeconds : 0;
                progress.Synchronize(track.FractionAt(DateTimeOffset.UtcNow), rate);
            }
            else
                progress.Synchronize(0, 0);
        }

        private async void SendMedia(MediaAction action)
        {
            if (commandBusy)
                return;

            commandBusy = true;
            try { await media.SendAsync(action); }
            finally { commandBusy = false; }
            if (expanded)
                RefreshMedia();
        }

        private void StartTimer(int minutes)
        {
            timerEnd = DateTime.UtcNow.AddMinutes(minutes);
            timerDone = false;
            RefreshTimer();
        }

        private void ClearTimer()
        {
            timerEnd = null;
            timerDone = false;
            RefreshTimer();
        }

        private void RefreshTimer()
        {
            if (timerEnd.HasValue && timerEnd.Value <= DateTime.UtcNow)
            {
                timerEnd = null;
                timerDone = true;
                System.Media.SystemSounds.Asterisk.Play();
            }
            timerText.Text = TimerDisplay();
            clearTimer.IsEnabled = timerEnd.HasValue || timerDone;
            clearTimer.Foreground = clearTimer.IsEnabled ? Ink : Muted;
            RefreshPill();
        }

        private string TimerDisplay()
        {
            if (timerDone)
                return "Timer done";
            if (!timerEnd.HasValue)
                return "";
            var remaining = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((timerEnd.Value - DateTime.UtcNow).TotalSeconds)));
            return remaining.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
        }

        private void RefreshPill()
        {
            string timer = TimerDisplay();
            bool playing = track != null && track.Playing;
            pillDot.Fill = timer.Length != 0 ? TimerAccent : playing ? Accent : Muted;
            pillText.Text = timer.Length != 0 ? timer : DateTime.Now.ToString("h:mm tt", CultureInfo.CurrentCulture);
        }

        private void UpdateClicked()
        {
            if (ready == null)
            {
                Check(true);
                return;
            }
            try
            {
                ready.Start(true);
                ready = null;
                Close();
            }
            catch (Exception)
            {
                update.Content = "Retry installing update";
            }
        }

        private async void Check(bool manual)
        {
            if (ready != null)
                return;
            if (manual)
            {
                updatePrompt = true;
                update.Content = "Checking for updates.";
            }
            if (checking)
                return;

            checking = true;
            try
            {
                ready = await System.Threading.Tasks.Task.Run(() => Updates.Download());
                if (closing)
                    return;
                if (ready != null)
                {
                    update.Content = "Restart to update";
                    update.ToolTip = "The update also installs when you quit";
                    update.Foreground = Accent;
                }
                else if (updatePrompt)
                {
                    update.Content = "Up to date";
                    update.ToolTip = "Version " + Program.Version.ToString(3);
                }
            }
            catch (Exception)
            {
                if (updatePrompt && !closing)
                    update.Content = "Updates unavailable � retry";
            }
            finally
            {
                checking = false;
                updatePrompt = false;
            }
        }

        private static DockPanel Heading(string text, TextBlock status)
        {
            var heading = new DockPanel { Margin = new Thickness(2, 7, 2, 4), Height = 20 };
            DockPanel.SetDock(status, Dock.Right);
            heading.Children.Add(status);
            heading.Children.Add(Label(text, 13, Ink, FontWeights.SemiBold));
            return heading;
        }

        private static UniformGrid Row(params Button[] buttons)
        {
            var row = new UniformGrid { Rows = 1, Columns = buttons.Length, Height = 32 };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0);
                row.Children.Add(buttons[i]);
            }
            return row;
        }

        private static Button MediaButton(string glyph, string name, Action action)
        {
            var button = MakeButton(glyph, action, Clear);
            button.FontFamily = new FontFamily("Segoe UI Symbol");
            button.FontSize = 15;
            button.ToolTip = name;
            AutomationProperties.SetName(button, name);
            return button;
        }

        private static Button MakeButton(object content, Action action, Brush background)
        {
            var button = new Button
            {
                Content = content, Background = background, Foreground = Ink,
                FontSize = 12, FontWeight = FontWeights.SemiBold, Height = 32,
                Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };

            button.Template = ButtonTemplate(typeof(Button));
            button.Click += delegate { action(); };
            return button;
        }

        private static ControlTemplate ButtonTemplate(Type target)
        {
            var border = new FrameworkElementFactory(typeof(Border), "BackgroundBorder");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.BorderBrushProperty, Clear);
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            var template = new ControlTemplate(target) { VisualTree = border };
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "BackgroundBorder"));
            template.Triggers.Add(hover);
            var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "BackgroundBorder"));
            template.Triggers.Add(focus);
            return template;
        }

        private static TextBlock Label(string text, double size, Brush color, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = color, FontWeight = weight,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static Brush ColorBrush(string value)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }
    }
}

