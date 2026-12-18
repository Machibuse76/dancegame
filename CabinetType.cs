using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

// Resolution-independent block lettering; nothing to install on the cabinet.
public sealed class CabinetType : FrameworkElement
{
    private const double Aspect = .81, Edge = .45;
    private static readonly Pen Keyline = Outline(.22), ShadowLine = Outline(.40);
    private string? drawn;
    private Geometry? lettering;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(CabinetType), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure |
            FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(nameof(Foreground), typeof(Brush),
        typeof(CabinetType), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty GlyphHeightProperty = DependencyProperty.Register(nameof(GlyphHeight), typeof(double),
        typeof(CabinetType), new FrameworkPropertyMetadata(24d, FrameworkPropertyMetadataOptions.AffectsMeasure |
            FrameworkPropertyMetadataOptions.AffectsRender));
    public string Text { get => (string?)GetValue(TextProperty) ?? ""; set => SetValue(TextProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double GlyphHeight { get => (double)GetValue(GlyphHeightProperty); set => SetValue(GlyphHeightProperty, value); }

    public CabinetType() { IsHitTestVisible = false; }

    protected override Size MeasureOverride(Size available)
    {
        double units = CabinetGlyphs.Width(Text);
        double scale = Math.Max(0, GlyphHeight) / CabinetGlyphs.Rows;
        return new Size((units + 2 * Edge) * scale * Aspect, (CabinetGlyphs.Rows + 2 * Edge) * scale);
    }

    protected override void OnRender(DrawingContext draw)
    {
        base.OnRender(draw);
        if (Text.Length == 0 || ActualWidth <= 0 || ActualHeight <= 0) return;
        if (Text != drawn)
        {
            drawn = Text;
            lettering = Build(Text);
        }
        double width = CabinetGlyphs.Width(Text), height = CabinetGlyphs.Rows;
        double scale = Math.Min(Math.Max(0, GlyphHeight) / height,
            Math.Min(ActualWidth / ((width + 2 * Edge) * Aspect), ActualHeight / (height + 2 * Edge)));
        if (scale <= 0) return;
        double sx = Aspect * scale;
        double left = (ActualWidth - width * sx) / 2, top = (ActualHeight - height * scale) / 2;
        draw.PushTransform(new MatrixTransform(sx, 0, 0, scale, left, top));
        draw.PushTransform(new TranslateTransform(.18, .26));
        draw.DrawGeometry(Keyline.Brush, ShadowLine, lettering);
        draw.Pop();
        draw.DrawGeometry(Foreground, Keyline, lettering);
        draw.Pop();
    }

    private static Geometry Build(string text)
    {
        // Merge adjacent cells into one outline so there are no seams inside
        // the stencil when Windows uses non-integer scaling.
        Geometry? merged = null;
        var rows = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (int i = 0; i < text.Length; i++)
        {
            string data = CabinetGlyphs.RowsFor(text[i]);
            for (int y = 0; y < CabinetGlyphs.Rows; y++)
            {
                int bits = int.Parse(data.AsSpan(y * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                for (int x = 0; x < CabinetGlyphs.Columns;)
                {
                    if ((bits & (16 >> x)) == 0) { x++; continue; }
                    int from = x++;
                    while (x < CabinetGlyphs.Columns && (bits & (16 >> x)) != 0) x++;
                    rows.Children.Add(new RectangleGeometry(new Rect(i * CabinetGlyphs.Advance + from, y, x - from, 1)));
                }
            }
        }
        if (rows.Children.Count != 0) merged = rows.GetOutlinedPathGeometry();
        merged ??= Geometry.Empty;
        merged.Freeze();
        return merged;
    }

    private static Pen Outline(double width)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(14, 7, 26)), width) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
