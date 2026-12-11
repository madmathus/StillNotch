using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace StillNotch
{
    internal sealed class WeatherWindow : Window
    {
        private static readonly Brush Ink = NotchWindow.ColorBrush("#F4F4F1");
        private static readonly Brush Muted = NotchWindow.ColorBrush("#B1B1BB");
        private static readonly Brush Accent = NotchWindow.ColorBrush("#BAE7C7");
        private static readonly Brush Surface = NotchWindow.ColorBrush("#101014");
        private static readonly Brush Edge = NotchWindow.ColorBrush("#35353E");
        private static readonly Brush Tile = NotchWindow.ColorBrush("#222229");

        private readonly Weather weather;
        private readonly TextBlock place;
        private readonly TextBlock temperature;
        private readonly TextBlock status;
        private readonly StackPanel stack;
        private readonly StackPanel details;
        private readonly StackPanel forecast;
        private readonly TextBox zipBox;
        private readonly Button fetch;
        private readonly DispatcherTimer refresh;
        private string savedZip;
        private bool checking;
        private bool closed;

        internal WeatherWindow(bool performanceCheck)
        {
            Title = "StillNotch Weather";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI");

            weather = new Weather(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "StillNotch"));
            savedZip = performanceCheck ? "" : weather.SavedZip();
            stack = new StackPanel { Width = 186 };
            Content = new Border
            {
                Background = Surface, BorderBrush = Edge, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15), Child = stack
            };

            var header = new DockPanel { LastChildFill = true };
            temperature = NotchWindow.Label("", 14, Accent, FontWeights.SemiBold);
            temperature.Margin = new Thickness(7, 0, 0, 0);
            DockPanel.SetDock(temperature, Dock.Right);
            header.Children.Add(temperature);
            place = NotchWindow.Label("Weather", 13, Ink, FontWeights.SemiBold);
            place.TextTrimming = TextTrimming.CharacterEllipsis;
            header.Children.Add(place);
            var toggle = NotchWindow.MakeButton(header, Toggle, Brushes.Transparent);
            toggle.Height = 36;
            toggle.Padding = new Thickness(12, 0, 12, 0);
            toggle.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(toggle, "Weather settings and current conditions");
            stack.Children.Add(toggle);

            details = new StackPanel { Margin = new Thickness(11, 1, 11, 9), Visibility = Visibility.Collapsed };
            status = NotchWindow.Label("Enter a US ZIP code", 12, Muted, FontWeights.Normal);
            status.TextWrapping = TextWrapping.Wrap;
            details.Children.Add(status);
            forecast = new StackPanel { Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            details.Children.Add(forecast);
            var entry = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 7, 0, 0) };
            fetch = NotchWindow.MakeButton("Get weather", Request, Tile);
            fetch.Width = 87;
            DockPanel.SetDock(fetch, Dock.Right);
            entry.Children.Add(fetch);
            zipBox = new TextBox
            {
                Text = savedZip, Height = 32, MaxLength = 5, Background = Tile, Foreground = Ink,
                BorderBrush = Edge, CaretBrush = Ink, VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 0, 5, 0)
            };
            AutomationProperties.SetName(zipBox, "US ZIP code");
            zipBox.ToolTip = "US ZIP code";
            zipBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    Request();
                    e.Handled = true;
                }
            };
            entry.Children.Add(zipBox);
            details.Children.Add(entry);
            stack.Children.Add(details);

            refresh = new DispatcherTimer { Interval = TimeSpan.FromMinutes(20) };
            refresh.Tick += delegate { if (IsVisible && Weather.ValidZip(savedZip)) Load(savedZip); };
            Loaded += delegate
            {
                Place();
                if (!performanceCheck)
                {
                    if (Weather.ValidZip(savedZip))
                        Load(savedZip);
                    refresh.Start();
                }
            };
            SizeChanged += delegate { Place(); };
            Closed += delegate { closed = true; refresh.Stop(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && details.Visibility == Visibility.Visible)
                {
                    Toggle();
                    e.Handled = true;
                }
            };
        }

        internal void Place()
        {
            Rect work = SystemParameters.WorkArea;
            if (ActualWidth > 0 && ActualHeight > 0)
            {
                Left = work.Right - ActualWidth - 12;
                Top = work.Bottom - ActualHeight - 12;
            }
        }

        private void Toggle()
        {
            bool opening = details.Visibility != Visibility.Visible;
            stack.Width = opening ? 302 : 186;
            details.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
            if (opening && !Weather.ValidZip(savedZip))
                zipBox.Focus();
        }

        private void Request()
        {
            string zip = zipBox.Text.Trim();
            if (!Weather.ValidZip(zip))
            {
                status.Text = "Enter a 5-digit US ZIP code";
                return;
            }
            Load(zip);
        }

        private async void Load(string zip)
        {
            if (checking)
                return;
            checking = true;
            fetch.IsEnabled = false;
            zipBox.IsEnabled = false;
            status.Text = "Loading weather.";
            try
            {
                var reading = await Task.Run(() => weather.Read(zip));
                if (closed)
                    return;
                savedZip = zip;
                place.Text = reading.Place;
                temperature.Text = reading.Temperature;
                status.Text = reading.Condition;
                ToolTip = reading.Place + " � " + reading.Temperature + " � " + reading.Condition;
                ShowForecast(reading);
            }
            catch (WebException ex)
            {
                var response = ex.Response as HttpWebResponse;
                if (response != null)
                {
                    using (response)
                        status.Text = response.StatusCode == HttpStatusCode.NotFound
                            ? "ZIP code not found" : "Weather service unavailable";
                }
                else
                    status.Text = "Couldn't connect. Try again.";
                ToolTip = status.Text;
            }
            catch (Exception)
            {
                status.Text = "Couldn't read weather data";
                ToolTip = status.Text;
            }
            finally
            {
                checking = false;
                if (!closed)
                {
                    fetch.IsEnabled = true;
                    zipBox.IsEnabled = true;
                }
            }
        }

        private void ShowForecast(Weather.Reading reading)
        {
            forecast.Children.Clear();
            forecast.Visibility = Visibility.Visible;
            if (reading.Forecast.Count == 0)
            {
                forecast.Children.Add(NotchWindow.Label("Forecast unavailable", 12, Muted, FontWeights.Normal));
                return;
            }

            forecast.Children.Add(ForecastRow("3-day forecast", "", "High / Low", "Rain", Muted, FontWeights.SemiBold));
            for (int i = 0; i < reading.Forecast.Count; i++)
            {
                var day = reading.Forecast[i];
                string label = i == 0 ? "Today" : i == 1 ? "Tomorrow" : day.Date.ToString("ddd");
                forecast.Children.Add(ForecastRow(label, day.Condition, day.HighLow, day.RainChance, Ink, FontWeights.Normal));
            }
        }

        private static Grid ForecastRow(string day, string conditions, string temperatures, string rain,
            Brush color, FontWeight weight)
        {
            var row = new Grid { Height = 25 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(67) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(33) });
            var labels = new[] { day, conditions, temperatures, rain };
            for (int column = 0; column < labels.Length; column++)
            {
                var text = NotchWindow.Label(labels[column], 11, color, weight);
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                if (column >= 2)
                {
                    text.TextAlignment = TextAlignment.Right;
                    text.Margin = new Thickness(0, 0, 3, 0);
                }
                Grid.SetColumn(text, column);
                row.Children.Add(text);
            }
            return row;
        }
    }
}

