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
        "M 47,5 Q 50,2 53,5 L 96,45 Q 100,50 96,54 L 83,67 Q 80,70 77,67 L 66,56 V 87 Q 66,94 60,96 H 40 Q 34,94 34,87 V 56 L 23,67 Q 20,70 17,67 L 4,54 Q 0,50 4,45 Z");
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
    public static readonly Brush Receptor = Paint(112, 9, 9, 21);

    private static readonly Brush ReceptorRim = Paint(255, 234, 241, 255);
    private static readonly DropShadowEffect ArrowKeyline = MakeArrowKeyline();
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
                new(Colors.White, 0), new(top, .20), new(top, .44),
                new(Shade[i], .46), new(Shade[i], 1)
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
        Stroke = receptor ? ReceptorRim : Ink,
        StrokeThickness = 3.25, StrokeLineJoin = PenLineJoin.Round,
        Effect = receptor ? ArrowKeyline : null
    };

    public static void Light(Path path, int lane, bool down)
    {
        path.Fill = down ? Vinyl[lane] : Receptor;
        path.Stroke = down ? Paper : ReceptorRim;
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

    private static DropShadowEffect MakeArrowKeyline()
    {
        var effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 0, BlurRadius = 5, Opacity = .95 };
        effect.Freeze();
        return effect;
    }

    private static DropShadowEffect MakeShadow()
    {
        var effect = new DropShadowEffect { Color = Color.FromRgb(22, 12, 39), Direction = 315, ShadowDepth = 3, BlurRadius = 1, Opacity = 1 };
        effect.Freeze();
        return effect;
    }
}
