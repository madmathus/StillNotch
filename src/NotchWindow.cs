using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace StillNotch
{
    internal sealed class NotchWindow : Window
    {
        private const double SmallWidth = 134;
        private const double LargeWidth = 304;
        private const double SmallHeight = 36;
        private const double LargeHeight = 246;

        private static readonly Brush Ink = ColorBrush("#F1F0EB");
        private static readonly Brush Muted = ColorBrush("#AAA9A5");
        private static readonly Brush Accent = ColorBrush("#BAE7C7");
        private static readonly Brush Surface = ColorBrush("#100F11");
        private static readonly Brush Edge = ColorBrush("#353436");
        private static readonly Brush Tile = ColorBrush("#222124");
        private static readonly Brush Hover = ColorBrush("#343439");
        private static readonly Brush Clear = Brushes.Transparent;

        private readonly Border shell;
        private readonly Button toggle;
        private readonly StackPanel controls;
        private readonly TextBlock clock;
        private readonly TextBlock mode;
        private readonly Button update;
        private readonly DispatcherTimer checkTimer;
        private readonly DispatcherTimer clockTimer;
        private bool expanded;
        private bool checking;
        private Updates.StagedUpdate ready;

        internal NotchWindow()
        {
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
                Width = SmallWidth, Height = SmallHeight,
                CornerRadius = new CornerRadius(18), Background = Surface,
                BorderBrush = Edge, BorderThickness = new Thickness(1), ClipToBounds = true
            };
            Content = shell;

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            layout.RowDefinitions.Add(new RowDefinition());
            shell.Child = layout;

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center
            };
            header.Children.Add(new Ellipse
            {
                Width = 7, Height = 7, Fill = Accent, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 8, 0)
            });
            clock = Label("", 13, Ink, FontWeights.SemiBold);
            header.Children.Add(clock);
            toggle = MakeButton(header, ChangeExpansion, Clear);
            AutomationProperties.SetName(toggle, "Show StillNotch controls");
            toggle.ToolTip = "Display controls";
            layout.Children.Add(toggle);

            controls = new StackPanel
            {
                Margin = new Thickness(14, 7, 14, 0), Visibility = Visibility.Collapsed
            };
            Grid.SetRow(controls, 1);
            layout.Children.Add(controls);

            var titleRow = new DockPanel { LastChildFill = true, Margin = new Thickness(2, 0, 2, 10) };
            mode = Label("", 12, Accent, FontWeights.SemiBold);
            DockPanel.SetDock(mode, Dock.Right);
            titleRow.Children.Add(mode);
            titleRow.Children.Add(Label("Windows appearance", 15, Ink, FontWeights.SemiBold));
            controls.Children.Add(titleRow);

            var themes = new UniformThemeRow();
            themes.Children.Add(MakeButton("Dark", delegate { SetTheme(true); }, Tile));
            var light = MakeButton("Light", delegate { SetTheme(false); }, Tile);
            light.Margin = new Thickness(6, 0, 0, 0);
            themes.Children.Add(light);
            controls.Children.Add(themes);
            controls.Children.Add(ActionRow("Night light settings", delegate { OpenSettings("nightlight"); }));
            controls.Children.Add(ActionRow("Windows color settings", delegate { OpenSettings("colors"); }));

            var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 8, 0, 0) };
            var quit = MakeButton("Quit", Close, Clear);
            quit.Width = 54;
            DockPanel.SetDock(quit, Dock.Right);
            footer.Children.Add(quit);
            update = MakeButton("Check for updates", UpdateClicked, Clear);
            update.Foreground = Muted;
            footer.Children.Add(update);
            controls.Children.Add(footer);

            TimeChanged(this, EventArgs.Empty);
            clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            clockTimer.Tick += TimeChanged;
            clockTimer.Start();
            checkTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(4) };
            checkTimer.Tick += delegate { Check(false); };
            checkTimer.Start();
            Loaded += delegate { Position(); Check(false); };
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
            Closed += delegate { clockTimer.Stop(); checkTimer.Stop(); };
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (ready != null)
            {
                try { ready.Start(false); }
                catch (Exception) { }
            }
            base.OnClosing(e);
        }

        private sealed class UniformThemeRow : System.Windows.Controls.Primitives.UniformGrid
        {
            internal UniformThemeRow()
            {
                Rows = 1;
                Columns = 2;
                Height = 34;
            }
        }

        private void TimeChanged(object sender, EventArgs args)
        {
            clock.Text = DateTime.Now.ToString("h:mm tt", CultureInfo.CurrentCulture);
            Position();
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
                RefreshTheme();
                controls.Visibility = Visibility.Visible;
            }
            else
            {
                toggle.Focus();
                controls.Visibility = Visibility.Collapsed;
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

        private void OpenSettings(string page)
        {
            try { Program.Settings(page); }
            catch (Exception) { mode.Text = "Settings unavailable"; }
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
            if (checking || ready != null)
                return;

            checking = true;
            if (manual)
                update.Content = "Checking for updates...";
            try
            {
                ready = await System.Threading.Tasks.Task.Run(() => Updates.Download());
                if (ready != null)
                {
                    update.Content = "Restart to update";
                    update.ToolTip = "The update also installs when you quit";
                    update.Foreground = Accent;
                }
                else if (manual)
                {
                    update.Content = "Up to date";
                    update.ToolTip = "Version " + Program.Version.ToString(3);
                }
            }
            catch (Exception)
            {
                if (manual)
                    update.Content = "Unavailable � retry";
            }
            finally { checking = false; }
        }

        private static Button ActionRow(string text, Action action)
        {
            var button = MakeButton(text + "  ?", action, Tile);
            button.Height = 34;
            button.Margin = new Thickness(0, 6, 0, 0);
            return button;
        }

        private static Button MakeButton(object content, Action action, Brush background)
        {
            var button = new Button
            {
                Content = content, Background = background, Foreground = Ink,
                FontSize = 12, FontWeight = FontWeights.SemiBold, Height = 34,
                Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 0, 8, 0)
            };

            var border = new FrameworkElementFactory(typeof(Border), "BackgroundBorder");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.BorderBrushProperty, Clear);
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "BackgroundBorder"));
            template.Triggers.Add(hover);
            var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "BackgroundBorder"));
            template.Triggers.Add(focus);
            button.Template = template;
            button.Click += delegate { action(); };
            return button;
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

