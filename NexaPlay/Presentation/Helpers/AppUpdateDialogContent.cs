using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Text.RegularExpressions;
using Windows.UI;

namespace NexaPlay.Presentation.Helpers;

/// <summary>Compact, scrollable update notes shared by startup and Settings dialogs.</summary>
internal static class AppUpdateDialogContent
{
    internal static FrameworkElement Create(string currentVersion, string latestVersion,
        IEnumerable<string> releaseNotes, double viewportHeight)
    {
        var primary = new SolidColorBrush(Color.FromArgb(255, 240, 240, 240));
        var secondary = new SolidColorBrush(Color.FromArgb(255, 176, 176, 176));
        var content = new StackPanel { Spacing = 12, MaxWidth = 560 };
        var version = new StackPanel { Spacing = 4 };
        version.Children.Add(new TextBlock
        {
            Text = $"NexaPlay {latestVersion}", FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = primary, TextWrapping = TextWrapping.Wrap
        });
        version.Children.Add(new TextBlock
        {
            Text = $"Versi Anda: {currentVersion}", FontSize = 13,
            Foreground = secondary, TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(version);

        // Older manifests may contain whole paragraphs or manual spacing/bullets.
        var notes = releaseNotes.SelectMany(note => (note ?? string.Empty).Split('\n'))
            .Select(note => Regex.Replace(Regex.Replace(note.Trim(), @"^[-*\u2022]\s+", ""), @"\s+", " "))
            .Where(note => note.Length > 0).ToArray();
        if (notes.Length == 0) return content;

        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(new TextBlock
        {
            Text = "Yang Baru", FontSize = 14, Foreground = primary,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        var list = new StackPanel { Spacing = 5 };
        foreach (var note in notes)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = "\u2022", FontSize = 14, LineHeight = 20, Foreground = secondary });
            var text = new TextBlock
            {
                Text = note, FontSize = 14, LineHeight = 20, Foreground = primary,
                TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            list.Children.Add(row);
        }
        var scroll = new ScrollViewer
        {
            Content = list, MaxHeight = Math.Clamp(viewportHeight - 280, 100, 320),
            VerticalScrollMode = ScrollMode.Enabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            IsTabStop = true
        };
        AutomationProperties.SetName(scroll, "Catatan pembaruan");
        section.Children.Add(scroll);
        content.Children.Add(section);
        return content;
    }
}
