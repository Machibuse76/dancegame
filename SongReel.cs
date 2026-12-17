using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PacDancegameDemo;

internal sealed record ReelEntry(int Offset, string Title, ImageSource Image);

// A curved five-slot drum. Cards are measured only on resize; rotation and
// scroll affect render transforms, so the adjacent cabinet controls stay put.
internal sealed class SongReel : Canvas
{
    public static readonly DependencyProperty TurnProperty = DependencyProperty.Register(
        nameof(Turn), typeof(double), typeof(SongReel), new PropertyMetadata(0d, (d, _) => ((SongReel)d).Place()));
    public double Turn { get => (double)GetValue(TurnProperty); set => SetValue(TurnProperty, value); }

    private sealed record Card(int Slot, FrameworkElement View, Image Jacket, ScaleTransform Scale, RotateTransform Rotate, TranslateTransform Translate);
    private readonly List<Card> cards = [];
    private TextBlock? subtitle;
    private static readonly Brush Spool = Fill("#221948");
    private static readonly Brush Track = Fill("#65489E");
    private static readonly Pen Rim = Stroke("#AE7BD7", 2);
    private static readonly Pen Tick = Stroke("#FFC667", 2.4);
    private static readonly Brush ShadowCard = Fill("#532E77");
    private static readonly Brush FeaturedCard = Fill("#31194D");
    private static readonly Brush Gold = Fill("#FFE17A");
    private static readonly Brush SideInk = Fill("#F6E8FF");

    public event Action<int>? Browse;

    public SongReel()
    {
        Background = Fill("#281547");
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
            Text = entry.Title, FontSize = active ? 31 : 22, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, Foreground = active ? MarqueeInk(animateShine) : SideInk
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
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(61) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(active ? 28 : 16) });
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
        var tile = new Border
        {
            Background = active ? FeaturedCard : ShadowCard,
            BorderBrush = active ? Gold : Fill("#BA80D6"), BorderThickness = new Thickness(active ? 3 : 2),
            CornerRadius = new CornerRadius(active ? 16 : 13), Padding = new Thickness(6, 2, 5, 2),
            Child = face, ClipToBounds = true
        };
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
            card.View.Width = Math.Max(0, ActualWidth * .77);
            card.View.Height = Math.Clamp(ActualHeight * .40, 53, 105);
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
            card.Scale.ScaleY = pose.Scale * (1 - .09 * Math.Min(2, Math.Abs(slot)));
            card.Rotate.Angle = pose.Angle;
            card.View.Opacity = pose.Opacity;
            card.View.IsHitTestVisible = card.Slot != 0 && pose.Opacity > .24;
            SetZIndex(card.View, (int)(100 - Math.Abs(slot) * 18) + (card.Slot == 0 ? 1 : 0));
        }
    }

    protected override void OnRender(DrawingContext draw)
    {
        base.OnRender(draw);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var axle = new Point(w * .94, h * .50);
        draw.DrawEllipse(Spool, Rim, axle, w * .86, h * .65);
        draw.DrawEllipse(null, Rim, axle, w * .78, h * .54);
        draw.DrawEllipse(Track, null, axle, w * .61, h * .46);
        draw.DrawEllipse(Spool, Rim, axle, w * .54, h * .39);
        for (int i = -7; i <= 7; i++)
        {
            double radians = i * .132;
            double c = Math.Cos(radians), s = Math.Sin(radians);
            draw.DrawLine(Tick, new Point(axle.X - w * .81 * c, axle.Y + h * .58 * s),
                new Point(axle.X - w * (.81 - (i % 2 == 0 ? .026 : .013)) * c, axle.Y + h * .56 * s));
        }
    }

    private static Brush MarqueeInk(bool animated)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, .15), EndPoint = new Point(1, .8),
            GradientStops = {
                new(Color.FromRgb(255, 225, 120), 0), new(Color.FromRgb(255, 225, 120), .32),
                new(Colors.White, .49), new(Color.FromRgb(156, 255, 245), .56),
                new(Color.FromRgb(255, 225, 120), .72), new(Color.FromRgb(255, 225, 120), 1)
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
