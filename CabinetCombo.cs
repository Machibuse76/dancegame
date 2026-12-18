using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

// A fixed-size Viewbox owns the glyphs. Changing digits never measures a lane.
public sealed class CabinetCombo : Viewbox
{
    private static readonly Brush NumberInk = MakeNumberInk();
    private readonly CabinetType number = new() { GlyphHeight = 54, Foreground = NumberInk };
    private int count;

    public CabinetCombo()
    {
        StretchDirection = StretchDirection.DownOnly;
        IsHitTestVisible = false;
        Visibility = Visibility.Hidden;
        var word = new CabinetType { Text = "COMBO", GlyphHeight = 19, Foreground = Brushes.Cyan, Margin = new(7, 0, 1, 4) };
        var pair = new StackPanel { Orientation = Orientation.Horizontal };
        number.VerticalAlignment = word.VerticalAlignment = VerticalAlignment.Bottom;
        pair.Children.Add(number);
        pair.Children.Add(word);
        Child = pair;
    }

    public int Count
    {
        get => count;
        set
        {
            if (count == value) return;
            count = value;
            number.Text = count >= 2 ? count.ToString(CultureInfo.InvariantCulture) : "";
            Visibility = count >= 2 ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private static Brush MakeNumberInk()
    {
        var brush = new LinearGradientBrush(Color.FromRgb(255, 224, 250), Color.FromRgb(244, 37, 168), 90);
        brush.GradientStops.Insert(1, new GradientStop(Color.FromRgb(255, 101, 216), .46));
        brush.Freeze();
        return brush;
    }
}
