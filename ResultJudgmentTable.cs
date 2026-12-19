using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

internal sealed class ResultJudgmentTable : Grid
{
    private static readonly string[] Names = ["MARVELOUS", "PERFECT", "GREAT", "GOOD", "HOLD OK", "MISS"];
    private static readonly Brush[] Lettering =
    [
        Brush(24, 84, 101), Brush(125, 76, 5), Brush(0, 102, 62), Brush(27, 91, 154), Brush(144, 69, 16), Brush(154, 40, 69)
    ];
    private static readonly Brush Ink = Brush(16, 31, 57);
    private static readonly Brush Paper = Brush(220, 237, 249);
    private static readonly Brush Stripe = Brush(233, 247, 253);
    private readonly TextBlock best, fast, slow;
    private readonly TextBlock[] values = new TextBlock[6];

    public ResultJudgmentTable()
    {
        Background = Paper;
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(27) });
        RowDefinitions.Add(new RowDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
        var header = new DockPanel { Background = Ink, LastChildFill = true, Margin = new(0, 0, 0, 1) };
        best = Label("0", 18, Brushes.White);
        best.Margin = new(0, 0, 12, 0);
        DockPanel.SetDock(best, Dock.Right);
        header.Children.Add(best);
        header.Children.Add(Label("MAX COMBO", 15, Brushes.LightCyan, 9));
        SetColumnSpan(header, 2);
        Children.Add(header);

        var detail = new Grid();
        detail.ColumnDefinitions.Add(new ColumnDefinition());
        detail.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
        for (int i = 0; i < Names.Length; i++)
        {
            detail.RowDefinitions.Add(new RowDefinition { Height = new GridLength(21) });
            if (i % 2 == 0)
            {
                var stripe = new Border { Background = Stripe };
                SetRow(stripe, i);
                SetColumnSpan(stripe, 2);
                detail.Children.Add(stripe);
            }

            var judge = Label(Names[i], 16, Lettering[i], 10);
            var count = values[i] = Label("0", 17, Ink);
            count.TextAlignment = TextAlignment.Right;
            count.Margin = new(2, 0, 10, 0);
            SetRow(judge, i);
            SetRow(count, i);
            SetColumn(count, 1);
            detail.Children.Add(judge);
            detail.Children.Add(count);
        }
        SetRow(detail, 1);
        Children.Add(detail);

        var timing = new StackPanel { Background = Brush(204, 226, 240), Margin = new(0, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Stretch };
        fast = AddTiming(timing, "FAST", Brush(32, 108, 197));
        slow = AddTiming(timing, "SLOW", Brush(172, 41, 118));
        timing.Children.Add(new TextBlock { Text = "25 ms+", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = Ink, FontWeight = FontWeights.Bold, Margin = new(0, 3, 0, 0) });
        SetRow(timing, 1);
        SetColumn(timing, 1);
        Children.Add(timing);
    }

    public void Paint(Round run)
    {
        best.Text = run.BestCombo.ToString("N0");
        fast.Text = run.EarlyHits.ToString("N0");
        slow.Text = run.LateHits.ToString("N0");
        for (int i = 0; i < values.Length; i++)
            values[i].Text = (i == 4 ? run.Holds : run.Counts[i == 5 ? (int)Judge.Miss : i]).ToString("N0");
    }

    private static TextBlock AddTiming(Panel host, string name, Brush accent)
    {
        var title = Label(name, 12, Brushes.White);
        title.Background = accent;
        title.TextAlignment = TextAlignment.Center;
        var value = Label("0", 18, Ink);
        value.TextAlignment = TextAlignment.Center;
        var card = new StackPanel { Margin = new(6, 5, 6, 0), Background = Stripe };
        card.Children.Add(title);
        card.Children.Add(value);
        host.Children.Add(card);
        return value;
    }

    private static TextBlock Label(string text, double size, Brush ink, double left = 0) => new()
    {
        Text = text, FontSize = size, Foreground = ink, FontWeight = FontWeights.Black,
        VerticalAlignment = VerticalAlignment.Center, Margin = new(left, 0, 0, 0)
    };

    private static Brush Brush(byte r, byte g, byte b)
    {
        var value = new SolidColorBrush(Color.FromRgb(r, g, b));
        value.Freeze();
        return value;
    }
}
