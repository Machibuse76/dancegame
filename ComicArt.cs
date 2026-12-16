using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace PacDancegameDemo;

// One sticker kit for solo, versus, and attract. Only the paint changes;
// the stage still owns every note's dimensions, center, and motion.
internal static class ComicArt
{
    public static readonly Geometry Arrow = Shape(
        "M 45,7 Q 50,3 55,7 L 94,42 Q 99,48 94,53 Q 92,55 88,55 H 72 V 85 Q 72,95 62,95 H 38 Q 28,95 28,85 V 55 H 12 Q 6,55 5,50 Q 3,46 7,42 Z");
    public static readonly Geometry Burst = Shape(
        "M 1,49 L 14,34 8,10 30,23 37,1 51,16 66,2 72,20 95,8 90,32 99,46 87,58 96,86 73,74 66,98 51,82 35,96 29,76 6,88 14,65 Z");
    public static readonly System.Windows.Data.IValueConverter NonemptyText = new TextVisibility();

    private sealed class TextVisibility : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            System.Windows.Data.Binding.DoNothing;
    }

    public static readonly Brush Ink = Paint(255, 27, 16, 47);
    public static readonly Brush Paper = Paint(255, 255, 247, 221);
    public static readonly Brush Receptor = Paint(230, 30, 19, 52);

    private static readonly Brush[] Bright = [
        Brushes.Turquoise, Brushes.Gold, Paint(255, 202, 136, 255), Paint(255, 255, 111, 146)
    ];
    private static readonly Color[] Shade = [
        Color.FromRgb(0, 156, 188), Color.FromRgb(235, 133, 28),
        Color.FromRgb(137, 68, 222), Color.FromRgb(225, 45, 107)
    ];
    private static readonly Brush[] Vinyl = Bright.Select((hue, i) =>
    {
        var top = ((SolidColorBrush)hue).Color;
        var brush = new LinearGradientBrush
        {
            StartPoint = new(.16, 0), EndPoint = new(.78, 1),
            GradientStops = {
                new(Colors.White, 0), new(top, .22), new(top, .55),
                new(Shade[i], .57), new(Shade[i], 1)
            }
        };
        brush.Freeze();
        return (Brush)brush;
    }).ToArray();
    private static readonly DropShadowEffect InkShadow = MakeShadow();

    public static Brush Lane(int lane) => Bright[lane];

    public static Path NewArrow(int lane, bool receptor) => new()
    {
        Data = Arrow, Stretch = Stretch.Fill,
        Fill = receptor ? Receptor : Vinyl[lane],
        Stroke = receptor ? Bright[lane] : Ink,
        StrokeThickness = 3.5, StrokeLineJoin = PenLineJoin.Round
    };

    public static void Light(Path path, int lane, bool down)
    {
        path.Fill = down ? Vinyl[lane] : Receptor;
        path.Stroke = down ? Paper : Bright[lane];
        // Never change thickness on a press: the geometry stays put.
    }

    public static Brush Judgment(Judge judge) => judge switch
    {
        Judge.Marvelous => Brushes.Aquamarine, Judge.Perfect => Brushes.Gold,
        Judge.Great => Brushes.GreenYellow, Judge.Good => Brushes.LightSkyBlue,
        _ => Brushes.LightPink
    };

    public static void Lettering(System.Windows.Controls.TextBlock label)
    {
        label.FontFamily = new FontFamily("Arial Black, Segoe UI");
        label.FontWeight = FontWeights.Black;
        label.FontStyle = FontStyles.Italic;
        label.Effect = InkShadow;
    }

    private static Geometry Shape(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    private static SolidColorBrush Paint(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static DropShadowEffect MakeShadow()
    {
        var effect = new DropShadowEffect { Color = Color.FromRgb(22, 12, 39), Direction = 315, ShadowDepth = 3, BlurRadius = 1, Opacity = 1 };
        effect.Freeze();
        return effect;
    }
}
