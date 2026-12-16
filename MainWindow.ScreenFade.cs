using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private Rectangle? screenVeil;
    private UIElement[] fadeScreens = [];
    private UIElement? lastFadeScreen;
    private bool fadeQueued;

    private void InitializeScreenFades()
    {
        if (Content is not Grid root) return;
        var brush = new SolidColorBrush(Color.FromRgb(17, 12, 37));
        brush.Freeze();
        screenVeil = new Rectangle { Fill = brush, Opacity = 0, IsHitTestVisible = false, Focusable = false,
            Name = "ScreenFadeVeil" };
        Grid.SetRowSpan(screenVeil, root.RowDefinitions.Count);
        Panel.SetZIndex(screenVeil, 100);
        root.Children.Add(screenVeil);

        // Highest overlay first; underlying screens may still be visible.
        fadeScreens = [ScoreOverlay, PadOptions, TimingOverlay, ModifierOverlay, Attract, Results, Stage, Menu];
        lastFadeScreen = FindFadeScreen();
        foreach (var view in fadeScreens) view.IsVisibleChanged += OnFadeScreenVisibleChanged;
        SystemParameters.StaticPropertyChanged += OnScreenAnimationSettingChanged;
        Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnScreenAnimationSettingChanged;
            screenVeil?.BeginAnimation(OpacityProperty, null);
            screenVeil = null;
        };
    }

    private UIElement? FindFadeScreen() => fadeScreens.FirstOrDefault(view => view.Visibility == Visibility.Visible);

    private void OnFadeScreenVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (fadeQueued || screenVeil is null) return;
        fadeQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            fadeQueued = false;
            UIElement? next = FindFadeScreen();
            if (ReferenceEquals(next, lastFadeScreen)) return;
            lastFadeScreen = next;
            if (!IsVisible || screenVeil is null || !SystemParameters.ClientAreaAnimation) return;
            screenVeil.BeginAnimation(OpacityProperty, new DoubleAnimation(.82, 0,
                new Duration(TimeSpan.FromMilliseconds(210)), FillBehavior.Stop)
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            }, HandoffBehavior.SnapshotAndReplace);
        }));
    }

    private void OnScreenAnimationSettingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (!SystemParameters.ClientAreaAnimation)
            Dispatcher.BeginInvoke(new Action(() => screenVeil?.BeginAnimation(OpacityProperty, null)));
    }
}
