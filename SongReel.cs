using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using RibbonPath = System.Windows.Shapes.Path;

namespace PacDancegameDemo;

internal sealed record ReelEntry(int Offset, string Title, ImageSource Image);

// A stepped seven-slot ribbon. Cards are measured only on resize; position and
// scroll affect render transforms, so the adjacent cabinet controls stay put.
internal sealed class SongReel : Canvas
{
    public static readonly DependencyProperty TurnProperty = DependencyProperty.Register(
        nameof(Turn), typeof(double), typeof(SongReel), new PropertyMetadata(0d, (d, _) => ((SongReel)d).Place()));
    public double Turn { get => (double)GetValue(TurnProperty); set => SetValue(TurnProperty, value); }

    private sealed record Card(int Slot, FrameworkElement View, Image Jacket, ScaleTransform Scale, RotateTransform Rotate, TranslateTransform Translate);
    private readonly List<Card> cards = [];
    private TextBlock? subtitle;
    private static readonly Brush Spool = Fill("#092B3D");
    private static readonly Brush Gold = Fill("#FFF95A");
    private static readonly Brush[] TrackInk = [Fill("#FF9567"), Fill("#FF77C9"), Fill("#AEFF67"), Fill("#85F2FF")];
    private static readonly Brush ShadowCard = Ramp("#060B2A", "#076A78");
    private static readonly Brush FeaturedCard = Ramp("#1848DA", "#00B9E0");
    private static readonly Pen TrackLine = Stroke("#0B7F8A", 1);
    private static readonly Pen Dot = Stroke("#45C9D7", 1.8);
    private static readonly Pen CenterLine = Stroke("#17536A", 1);
    private static readonly Geometry Ribbon = Shape("M 0,32 L 45,0 1000,0 1000,100 0,100 Z");

    public event Action<int>? Browse;

    public SongReel()
    {
        Background = Spool;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        UseLayoutRounding = false;
        SizeChanged += (_, _) => Fit();
        AutomationProperties.SetName(this, "Arcade song wheel");
    }

    public void SetEntries(IEnumerable<ReelEntry> entries, string details, int direction)
    {
        BeginAnimation(TurnProperty, null);
        Turn = 0;
        Children.Clear();
        cards.Clear();
        subtitle = null;
        bool animated = direction != 0 && SystemParameters.ClientAreaAnimation;
        foreach (var entry in entries) Add(entry, animated);
        UpdateDetails(details);
        Fit();
        if (animated)
            BeginAnimation(TurnProperty, new DoubleAnimation(Math.Clamp(direction, -2, 2), 0, TimeSpan.FromMilliseconds(245))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    public void UpdateDetails(string text)
    {
        if (subtitle is not null) subtitle.Text = text;
    }

    public void UpdateArtwork(int slot, ImageSource source)
    {
        if (cards.FirstOrDefault(card => card.Slot == slot) is { } card)
            card.Jacket.Source = source;
    }

    private void Add(ReelEntry entry, bool animateShine)
    {
        bool active = entry.Offset == 0;
        var title = new TextBlock
        {
            Text = entry.Title, FontSize = active ? 25 : 21, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, Foreground = active ? MarqueeInk(animateShine) : TrackInk[(entry.Offset + 8) % TrackInk.Length]
        };
        ComicArt.Lettering(title);
        var jacket = new Image { Source = entry.Image, Margin = new Thickness(3, 1, 8, 1), Stretch = Stretch.Uniform };
        var labels = new Grid { VerticalAlignment = VerticalAlignment.Center };

        labels.Children.Add(title);
        if (active)
        {
            labels.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            labels.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            subtitle = new TextBlock
            {
                FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Gold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            SetLabelRow(subtitle);
            labels.Children.Add(subtitle);
        }
        var face = new Grid();
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(47) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(active ? 25 : 18) });
        face.Children.Add(jacket);
        Grid.SetColumn(labels, 1);
        face.Children.Add(labels);
        var glint = new TextBlock
        {
            Text = active ? "✦" : entry.Offset < 0 ? "▴" : "▾",
            Foreground = Gold, FontSize = active ? 21 : 15, Opacity = active ? .86 : .66,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };
        Grid.SetColumn(glint, 2);
        face.Children.Add(glint);
        var plate = new RibbonPath
        {
            Data = Ribbon, Stretch = Stretch.Fill, Fill = active ? FeaturedCard : ShadowCard,
            Stroke = active ? Gold : Fill("#36BCC7"), StrokeThickness = active ? 3 : 1.2, IsHitTestVisible = false
        };
        var tile = new Grid { ClipToBounds = true, Children = { plate, face } };
        face.Margin = new Thickness(15, 1, 8, 1);
        FrameworkElement view = tile;
        if (!active)
        {
            var button = new Button { Content = tile, Style = (Style)FindResource("ReelHitTarget") };
            AutomationProperties.SetName(button, $"Browse to {entry.Title}");
            button.Click += (_, _) => Browse?.Invoke(entry.Offset);
            view = button;
        }
        else tile.IsHitTestVisible = false;
        view.RenderTransformOrigin = new Point(.5, .5);
        var card = new Card(entry.Offset, view, jacket, new ScaleTransform(), new RotateTransform(), new TranslateTransform());
        view.RenderTransform = new TransformGroup { Children = { card.Scale, card.Rotate, card.Translate } };
        Children.Add(view);
        cards.Add(card);

        static void SetLabelRow(UIElement label) => Grid.SetRow(label, 1);
    }

    private void Fit()
    {
        foreach (var card in cards)
        {
            card.View.Width = Math.Max(0, ActualWidth * .86);
            card.View.Height = Math.Max(0, ActualHeight / SongWheelRules.VisibleSlots(ActualHeight) - 2);
            if (card.View is Button { Content: Grid grid }) FitType(grid);
            else if (card.View is Grid selected) FitType(selected);
        }

        void FitType(Grid tile)
        {
            var face = (Grid)tile.Children[1];
            var labels = (Grid)face.Children[1];
            var title = (TextBlock)labels.Children[0];
            // Preserve all seven rows at compact cabinet heights.
            double row = Math.Max(0, ActualHeight / SongWheelRules.VisibleSlots(ActualHeight) - 2);
            bool active = labels.Children.Count == 2;
            if (active)
            {
                var detail = (TextBlock)labels.Children[1];
                detail.Visibility = row >= 32 ? Visibility.Visible : Visibility.Collapsed;
                detail.FontSize = Math.Clamp(row * .22, 9, 12);
            }
            title.FontSize = Math.Clamp(row * (active && row >= 32 ? .46 : .68), 9, active ? 27 : 23);
        }
        Place();
        InvalidateVisual();
    }

    private void Place()
    {
        foreach (var card in cards)
        {
            double slot = card.Slot + Turn;
            var pose = SongWheelRules.ReelPose(slot, ActualWidth, ActualHeight);
            card.Translate.X = pose.X - card.View.Width * .5;
            card.Translate.Y = pose.Y - card.View.Height * .5;
            card.Scale.ScaleX = pose.Scale;
            card.Scale.ScaleY = 1;
            card.Rotate.Angle = pose.Angle;
            card.View.Opacity = pose.Opacity;
            card.View.Visibility = Math.Abs(slot) <= (SongWheelRules.VisibleSlots(ActualHeight) - 1) / 2d + .55
                ? Visibility.Visible : Visibility.Hidden;
            card.View.IsHitTestVisible = card.Slot != 0 && pose.Opacity > .24;
            SetZIndex(card.View, (int)(100 - Math.Abs(slot) * 18) + (card.Slot == 0 ? 1 : 0));
        }
    }

    protected override void OnRender(DrawingContext draw)
    {
        base.OnRender(draw);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        // Scanlines and LEDs evoke the reference's right-hand selector rail.
        double line = w - 12;
        draw.DrawLine(TrackLine, new Point(line, 5), new Point(line, h - 5));
        for (double y = 9; y < h - 4; y += 7)
            draw.DrawLine(Dot, new Point(line - 3, y), new Point(line + 3, y));
        draw.DrawLine(CenterLine, new Point(0, h / 2), new Point(w, h / 2));
    }

    private static Geometry Shape(string data)
    {
        var shape = Geometry.Parse(data);
        shape.Freeze();
        return shape;
    }

    private static Brush Ramp(string from, string to)
    {
        var paint = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), 0);
        paint.Freeze();
        return paint;
    }

    private static Brush MarqueeInk(bool animated)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, .15), EndPoint = new Point(1, .8),
            GradientStops = {
                new(Color.FromRgb(217, 255, 255), 0), new(Color.FromRgb(217, 255, 255), .32),
                new(Colors.White, .49), new(Color.FromRgb(156, 255, 245), .56),
                new(Color.FromRgb(158, 248, 255), .72), new(Color.FromRgb(158, 248, 255), 1)
            }
        };
        if (animated)
        {
            var sweep = new TranslateTransform();
            brush.RelativeTransform = sweep;
            sweep.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-.9, 0, TimeSpan.FromMilliseconds(600))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }
        else brush.Freeze();
        return brush;
    }

    private static Brush Fill(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen Stroke(string color, double width)
    {
        var pen = new Pen(Fill(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }
}
