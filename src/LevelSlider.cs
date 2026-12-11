using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace StillNotch
{
    internal sealed class LevelSlider : StackPanel
    {
        private readonly TextBlock value;
        private readonly Slider slider;
        private bool updating;
        private static ControlTemplate sliderTemplate;

        internal event Action<double> Adjusted;

        internal LevelSlider(string name, Brush ink, Brush muted)
        {
            var label = new DockPanel { LastChildFill = true };
            value = new TextBlock { Foreground = muted, FontSize = 11, Text = "-" };
            DockPanel.SetDock(value, Dock.Right);
            label.Children.Add(value);
            label.Children.Add(new TextBlock
            {
                Text = name, Foreground = ink, FontSize = 12, FontWeight = FontWeights.SemiBold
            });
            Children.Add(label);
            slider = new Slider
            {
                Minimum = 0, Maximum = 100, SmallChange = 2, LargeChange = 10,
                Height = 24, IsMoveToPointEnabled = true, IsEnabled = false
            };
            AutomationProperties.SetName(slider, name);
            slider.ValueChanged += delegate
            {
                if (updating)
                    return;
                value.Text = Percent(slider.Value);
                var handler = Adjusted;
                if (handler != null)
                    handler(slider.Value);
            };
            Children.Add(slider);
        }

        internal void ApplyTemplateStyle()
        {
            if (slider.Template == sliderTemplate && sliderTemplate != null)
                return;
            if (sliderTemplate == null)
                sliderTemplate = (ControlTemplate)XamlReader.Parse(TemplateMarkup);
            slider.Template = sliderTemplate;
        }

        internal void ShowLevel(double? level)
        {
            updating = true;
            slider.IsEnabled = level.HasValue;
            if (level.HasValue)
                slider.Value = level.Value;
            value.Text = level.HasValue ? Percent(level.Value) : "Unavailable";
            updating = false;
        }

        private static string Percent(double number)
        {
            return Math.Round(number) + "%";
        }

        private const string TemplateMarkup = @"
<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""Slider"">
    <Grid Background=""Transparent"">
        <Border Height=""4"" Margin=""6,0"" CornerRadius=""2"" Background=""#41414B""/>
        <Track x:Name=""PART_Track"" Margin=""2,0"">
            <Track.DecreaseRepeatButton>
                <RepeatButton IsTabStop=""False"" Command=""Slider.DecreaseLarge"">
                    <RepeatButton.Template>
                        <ControlTemplate TargetType=""RepeatButton"">
                            <Grid Background=""Transparent"">
                                <Border Height=""4"" CornerRadius=""2"" Background=""#BAE7C7""/>
                            </Grid>
                        </ControlTemplate>
                    </RepeatButton.Template>
                </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
                <RepeatButton IsTabStop=""False"" Command=""Slider.IncreaseLarge"">
                    <RepeatButton.Template>
                        <ControlTemplate TargetType=""RepeatButton"">
                            <Border Background=""Transparent""/>
                        </ControlTemplate>
                    </RepeatButton.Template>
                </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
                <Thumb Width=""14"" Height=""20"">
                    <Thumb.Template>
                        <ControlTemplate TargetType=""Thumb"">
                            <Grid Background=""Transparent"">
                                <Ellipse Width=""12"" Height=""12"" Fill=""#E3F9E9""/>
                            </Grid>
                        </ControlTemplate>
                    </Thumb.Template>
                </Thumb>
            </Track.Thumb>
        </Track>
    </Grid>
    <ControlTemplate.Triggers>
        <Trigger Property=""IsEnabled"" Value=""False"">
            <Setter TargetName=""PART_Track"" Property=""Opacity"" Value=""0.35""/>
        </Trigger>
    </ControlTemplate.Triggers>
</ControlTemplate>";
    }
}

