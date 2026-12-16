using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using IOPath = System.IO.Path;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private static readonly string PlayerOptionsPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "player-options.json");
    private readonly PlayerOptions[] playerOptions = LoadPlayerOptions();
    private readonly int[] optionRow = new int[2];
    private readonly ModifierCard[] modifierCards = new ModifierCard[2];
    private PlayerOptions soloOptions = new();
    private static readonly string[] ModifierLabels = ["SCROLL SPEED", "DIRECTION", "VIDEO BEHIND LANES"];
    private bool ModifiersOpen => ModifierOverlay.Visibility == Visibility.Visible;

    private sealed class ModifierCard
    {
        public required Border Host { get; init; }
        public required Border[] Rows { get; init; }
        public required TextBlock[] Values { get; init; }
        public required Brush Accent { get; init; }
    }

    private static PlayerOptions[] LoadPlayerOptions()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<PlayerOptions?[]>(File.ReadAllText(PlayerOptionsPath));
            if (saved is { Length: 2 }) return [saved[0]?.Normalize() ?? new(), saved[1]?.Normalize() ?? new()];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return [new(), new()];
    }

    private void SavePlayerOptions()
    {
        try
        {
            Directory.CreateDirectory(IOPath.GetDirectoryName(PlayerOptionsPath)!);
            File.WriteAllText(PlayerOptionsPath, JsonSerializer.Serialize(playerOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void InitializeModifiers()
    {
        for (int i = 0; i < modifierCards.Length; i++)
        {
            int player = i;
            Brush accent = ComicArt.Lane(i == 0 ? 0 : 3);
            var stack = new StackPanel();
            var rows = new Border[PlayerOptions.Rows];
            var values = new TextBlock[rows.Length];
            var playerLabel = new TextBlock { Text = $"PLAYER {i + 1}", Foreground = accent, FontSize = 26,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 0, 7) };
            ComicArt.Lettering(playerLabel);
            stack.Children.Add(playerLabel);
            for (int j = 0; j < rows.Length; j++)
            {
                int row = j;
                var line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new(35) });
                line.ColumnDefinitions.Add(new ColumnDefinition());
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new(35) });
                var value = values[j] = new TextBlock { Foreground = accent, FontSize = 22, FontWeight = FontWeights.Black,
                    TextAlignment = TextAlignment.Center };
                var caption = new TextBlock { Text = ModifierLabels[j], Foreground = Brushes.Lavender, FontSize = 12,
                    FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center };
                var labels = new StackPanel { Margin = new(2, 4, 2, 4), Children = { caption, value } };
                Grid.SetColumn(labels, 1);
                line.Children.Add(labels);
                for (int k = 0; k < 2; k++)
                {
                    int delta = k == 0 ? -1 : 1;
                    var button = new Button { Content = k == 0 ? "◀" : "▶", Padding = new(0), FontSize = 14,
                        Margin = new(2, 0, 2, 0), Height = 32 };
                    AutomationProperties.SetName(button, $"Player {i + 1}, {ModifierLabels[j]}, {(k == 0 ? "previous" : "next")}");
                    Grid.SetColumn(button, k * 2);
                    button.Click += (_, _) => { optionRow[player] = row; AdjustModifier(player, delta); };
                    line.Children.Add(button);
                }
                rows[j] = new Border { CornerRadius = new(7), BorderThickness = new(2), Child = line,
                    Margin = new(0, 2, 0, 2), Padding = new(2), Background = ComicArt.Ink };
                stack.Children.Add(rows[j]);
            }
            var card = new Border { Child = stack, BorderBrush = accent, BorderThickness = new(2), CornerRadius = new(12),
                Background = new SolidColorBrush(Color.FromRgb(32, 24, 64)), Padding = new(10), Margin = new(5) };
            modifierCards[i] = new ModifierCard { Host = card, Rows = rows, Values = values, Accent = accent };
            Grid.SetColumn(card, i);
            ModifierCardsHost.Children.Add(card);
        }
    }

    private void OnOpenModifiers(object sender, RoutedEventArgs e) => OpenModifiers();
    private void OnBackModifiers(object sender, RoutedEventArgs e) => CloseModifiers(play: false);
    private void OnPlayModifiers(object sender, RoutedEventArgs e) => CloseModifiers(play: true);

    private void OpenModifiers()
    {
        if (!TrackSelectOpen || SelectedChart is null) return;
        preview.Stop();
        Array.Clear(optionRow);
        ModifierP2Column.Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        modifierCards[1].Host.Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
        ModifierOverlay.Visibility = Visibility.Visible;
        PaintModifiers(0);
        if (duo) PaintModifiers(1);
        Footer.Text = "↑ ↓ SELECT   /   ← → CHANGE   /   HOLD → PLAY   /   HOLD ← BACK";
        ResetModifierInput();
    }

    private void CloseModifiers(bool play)
    {
        if (!ModifiersOpen) return;
        ModifierOverlay.Visibility = Visibility.Collapsed;
        SavePlayerOptions();
        ResetModifierInput();
        Footer.Text = MenuControls;
        if (play) BeginRound();
        else PreviewSong();
    }

    private void ResetModifierInput()
    {
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
    }

    private void NavigateModifiers(int player, int lane)
    {
        if (lane is 1 or 2)
        {
            optionRow[player] = PlayerOptions.Wrap(optionRow[player] + (lane == 1 ? 1 : -1), PlayerOptions.Rows);
            PaintModifiers(player);
        }
        else AdjustModifier(player, lane == 0 ? -1 : 1);
    }

    private void AdjustModifier(int player, int delta)
    {
        playerOptions[player] = playerOptions[player].Adjust(optionRow[player], delta);
        PaintModifiers(player);
    }

    private void PaintModifiers(int player)
    {
        var card = modifierCards[player];
        var options = playerOptions[player];
        card.Values[0].Text = options.Speed is { } speed ? $"{speed:0.##}×" : $"CABINET {timing.ScrollMultiplier:0.##}×";
        card.Values[1].Text = options.Reverse ? "↓ DOWN" : "↑ UP";
        card.Values[2].Text = PlayerOptions.Backdrops[options.Background];
        for (int i = 0; i < card.Rows.Length; i++)
            card.Rows[i].BorderBrush = i == optionRow[player] ? card.Accent : Brushes.Transparent;
    }

    private void ApplyRoundModifiers()
    {
        soloOptions = playerOptions[0];
        SoloVideoShade.Fill = new SolidColorBrush(Color.FromArgb(soloOptions.BackgroundAlpha, 5, 8, 19));
        StreakBanner.VerticalAlignment = soloOptions.Reverse ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        StreakBanner.Margin = soloOptions.Reverse ? new Thickness(22, 19, 22, 0) : new Thickness(22, 0, 22, 19);
        UpdateStageViewport(Stage.RenderSize, force: true);
    }
}
