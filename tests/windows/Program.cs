using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PacDancegameDemo;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var app = new App();
        app.InitializeComponent();
        if (args is ["--startup"])
        {
            var cabinet = new MainWindow { WindowState = WindowState.Normal };
            cabinet.Show();
            cabinet.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            T Find<T>(string name) where T : FrameworkElement => (T)cabinet.FindName(name);
            if (!Find<Grid>("Attract").IsVisible || Find<Border>("SongTimerBadge").IsVisible)
                throw new Exception("A fresh launch must show attract mode, not the selection timer.");
            var presentation = (Grid)Find<Grid>("Attract").Children.OfType<Grid>().Single();
            var lesson = presentation.Children.OfType<Grid>().Single(g => g.GetType().Name == "AttractLessonView");
            if (!lesson.IsVisible || lesson.IsHitTestVisible || lesson.ActualWidth < 300 ||
                lesson.ActualHeight < 220 || lesson.Children[0] is not Viewbox { Child: Canvas lessonCanvas })
                throw new Exception("The gameplay-styled attract lesson must fit the screen without intercepting the wake step.");
            var lessonBoard = (Canvas)lessonCanvas.Children[0];
            var lessonField = lessonBoard.Children.OfType<Canvas>().Single();
            if (lessonField.Children.OfType<System.Windows.Shapes.Path>().Count() < 8 ||
                !lessonField.Children.Cast<UIElement>().Any(el => el.GetType().Name == "HoldTrail") ||
                !lessonField.Children.OfType<CabinetCombo>().Any())
                throw new Exception("Attract must teach with the real arrows, hold trails, and combo readout.");
            lesson.GetType().GetMethod("Tick")!.Invoke(lesson, [9.2d]);
            if (((Canvas)lessonCanvas.Children[1]).Visibility != Visibility.Visible || lessonBoard.Visibility != Visibility.Hidden)
                throw new Exception("The final step-to-start screen must replace the lesson board.");
            var key = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(cabinet), Environment.TickCount, System.Windows.Input.Key.Enter)
            { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
            cabinet.RaiseEvent(key);
            const System.Reflection.BindingFlags StartupPrivate =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(MainWindow).GetMethod("UpdateSongSelection", StartupPrivate)!.Invoke(cabinet, null);
            if (!key.Handled || Find<Grid>("Attract").IsVisible || Find<Grid>("Stage").IsVisible ||
                !Find<Border>("SongTimerBadge").IsVisible || Find<CabinetType>("SongTimerValue").Text != "60")
                throw new Exception("The wake button must be consumed, showing a fresh 60-second song wheel.");
            cabinet.Close();
            app.Shutdown();
            Console.WriteLine("PASS launch attract, wake to wheel, and countdown without starting a song.");
            return;
        }
        if (args is ["--marathon"])
        {
            // Run the real song selection/continue handlers without waiting on a media
            // decoder or physical pad. Synthetic clear results don't write leaderboards.
            var cabinet = new MainWindow();
            const System.Reflection.BindingFlags MarathonPrivate = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var windowType = typeof(MainWindow);
            object? Call(string name, params object?[] values) => windowType.GetMethod(name, MarathonPrivate)!.Invoke(cabinet, values);
            void Set(string name, object value) => windowType.GetField(name, MarathonPrivate)!.SetValue(cabinet, value);
            int Counter(string name) => (int)windowType.GetField(name, MarathonPrivate)!.GetValue(cabinet)!;
            var songs = Enumerable.Range(1, 3).Select(i => new PacDancegameDemo.Models.SongItem
            {
                Name = $"Fixture {i}", FilePath = $"fixture-{i}.wav", IsDemo = true
            }).ToArray();
            Set("librarySongs", songs);
            Set("allSongShelf", songs);
            Set("songIndex", 0);
            Call("SelectTrack");
            Call("BeginMarathon");
            var clear = Activator.CreateInstance(windowType.Assembly.GetType("PacDancegameDemo.ArcadePlayerResult")!,
                ["Fixture", 900000, 12, true, false, "A"]);
            var seen = new HashSet<int>();
            for (int stage = 0; stage < 3; stage++)
            {
                if (!seen.Add(Counter("songIndex")) || Counter("player1Index") != stage)
                    throw new Exception("The wheel must pick a fresh song and ramp the next chart.");
                string summary = (string)Call("RecordMarathon", clear, null)!;
                if (stage == 2 && (!summary.Contains("GRAND CHAMPION") ||
                    !summary.Contains(2700000.ToString("N0"))))
                    throw new Exception("The full lap must show a summed Grand Champion score.");
                int last = Counter("songIndex");
                Call("AdvanceFromResults");
                if (Counter("songIndex") == last)
                    throw new Exception("Do not immediately repeat the last song on a multi-song shelf.");
            }
            if (Counter("player1Index") != 2 || Counter("player2Index") != 2)
                throw new Exception("The new lap must select the hardest chart.");
            cabinet.Close();
            app.Shutdown();
            Console.WriteLine("PASS Marathon continuation picks new songs, ramps charts, and starts a hardest-chart lap.");
            return;
        }
        var jacketPath = typeof(MainWindow).GetMethod("JacketVideo", System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic)!;
        object? VideoFor(string? art, string? video) => jacketPath.Invoke(null, new object[]
        {
            new PacDancegameDemo.Models.SongItem { Name = "Test", FilePath = "song.mp3", ImagePath = art, VideoPath = video }
        });
        if (!Equals(VideoFor(null, "clip.mp4"), "clip.mp4") || VideoFor("title.png", "clip.mp4") is not null ||
            VideoFor(null, null) is not null)
            throw new Exception("An explicit jacket must win, and only existing video entries should request a frame.");

        var extractor = typeof(MainWindow).Assembly.GetType("PacDancegameDemo.VideoJacket")!.GetMethod("ExtractAsync")!;
        System.Windows.Media.Imaging.BitmapSource? Frame(string path)
        {
            var task = (Task<System.Windows.Media.Imaging.BitmapSource?>)extractor.Invoke(null, new object[] { path })!;
            if (!task.Wait(TimeSpan.FromSeconds(15))) throw new Exception("The video thumbnail provider timed out.");
            return task.GetAwaiter().GetResult();
        }
        if (Frame(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Guid.NewGuid()}.mp4")) is not null)
            throw new Exception("A missing video must not produce a file icon or a jacket.");
        if (args.Length > 0 && Frame(System.IO.Path.GetFullPath(args[0])) is not { IsFrozen: true, PixelWidth: > 0, PixelHeight: > 0 })
            throw new Exception("The supplied MP4 did not yield a usable frozen thumbnail.");
        Console.WriteLine("PASS Video jacket precedence and missing-file fallback.");
        if (args.Length > 0) Console.WriteLine("PASS Windows returned a real video thumbnail.");
        var window = new MainWindow();
        var root = (FrameworkElement)window.Content;
        var fadeVeil = ((Grid)root).Children.OfType<System.Windows.Shapes.Rectangle>().Single(el => el.Name == "ScreenFadeVeil");
        if (fadeVeil.IsHitTestVisible || fadeVeil.Focusable || fadeVeil.Opacity != 0 || Grid.GetRowSpan(fadeVeil) != 3)
            throw new Exception("Screen fades must cover the cabinet without capturing input or hiding the idle UI.");

        T Get<T>(string name) where T : class => (T)window.FindName(name);
        Get<FrameworkElement>("Menu").Visibility = Visibility.Collapsed;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Visible;
        var field = Get<FrameworkElement>("FieldContrast");
        var targets = Get<Canvas>("Receptors");
        var videoFrame = Get<Grid>("BackdropFrame");
        var video = Get<Image>("StageSoundtrackVideo");
        if (!ReferenceEquals(video.Parent, videoFrame) || video.Stretch != System.Windows.Media.Stretch.UniformToFill ||
            videoFrame.Children.IndexOf(video) >= videoFrame.Children.Count - 1 ||
            Get<Border>("FieldContrast").Background is not System.Windows.Media.SolidColorBrush { Color.A: 0 })
            throw new Exception("Music video must fill the shared background behind the transparent playfield.");
        const System.Reflection.BindingFlags InstancePrivate =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var checkedDeck = typeof(MainWindow).GetField("firstDeck", InstancePrivate)!.GetValue(window)!;
        var deckType = checkedDeck.GetType();
        var deckField = (Canvas)deckType.GetField("field", InstancePrivate)!.GetValue(checkedDeck)!;
        var deckFooter = (Border)deckType.GetField("footer", InstancePrivate)!.GetValue(checkedDeck)!;
        deckType.GetMethod("Resize")!.Invoke(checkedDeck, [390d, 515d]);
        if (deckField.Background is not System.Windows.Media.SolidColorBrush { Color.A: 0 } ||
            Canvas.GetTop(deckField) + deckField.Height > Canvas.GetTop(deckFooter))
            throw new Exception("The bottom score rail must not sit on top of the arrows.");
        var fxField = Get<Grid>("Field");
        var particles = fxField.Children.OfType<FrameworkElement>().Single(el => el.Name == "SoloHitParticles");
        if (particles.IsHitTestVisible || fxField.Children.IndexOf(particles) >= fxField.Children.IndexOf(Get<Canvas>("Notes")))
            throw new Exception("Hit particles must stay behind arrows and should never intercept input.");
        var ambientSolo = fxField.Children.OfType<FrameworkElement>().Single(el => el.Name == "SoloLaneStreak");
        var ambientDeck = deckField.Children.OfType<FrameworkElement>().Single(el => el.Name == "DeckLaneStreak");
        var duoTargets = (Canvas)deckType.GetField("targets", InstancePrivate)!.GetValue(checkedDeck)!;
        if (ambientSolo.IsHitTestVisible || ambientDeck.IsHitTestVisible ||
            fxField.Children.IndexOf(ambientSolo) >= fxField.Children.IndexOf(Get<Canvas>("Notes")) ||
            deckField.Children.IndexOf(ambientDeck) >= deckField.Children.IndexOf(duoTargets))
            throw new Exception("Lane ambience must stay behind the arrows in solo and versus.");
        // The tint and particles are separate drawings: the steady tint works
        // even with Windows animations off, and doesn't obscure the notes.
        var ambientType = ambientSolo.GetType();
        var laneTintLayout = Activator.CreateInstance(typeof(MainWindow).Assembly.GetType("PacDancegameDemo.LaneLayout")!,
            [400d, 300d, false]);
        ambientType.GetMethod("Paint")!.Invoke(ambientSolo, [laneTintLayout, 4, 100, 2d]);
        var tintDrawing = (System.Windows.Media.DrawingVisual)System.Windows.Media.VisualTreeHelper.GetChild(ambientSolo, 0);
        if (tintDrawing.Drawing.Children.Count != 4 || tintDrawing.Opacity <= 0 || tintDrawing.Opacity >= .25)
            throw new Exception("An active streak must shade all four lanes without obscuring the video.");
        ambientType.GetMethod("Clear")!.Invoke(ambientSolo, null);
        if (tintDrawing.Opacity != 0) throw new Exception("A broken streak must switch off the tint.");
        // The extra streak art is layered below, never a transform on the head.
        var trailCanvas = new Canvas();
        var trailHead = new Border { Width = 70, Height = 70 };
        var trailMotion = new System.Windows.Media.TranslateTransform(0, 136);
        Canvas.SetLeft(trailHead, 40);
        trailCanvas.Children.Add(trailHead);
        var updateTrail = typeof(MainWindow).Assembly.GetType("PacDancegameDemo.StreakArrowTrail")!.GetMethod("Update")!;
        object?[] trailArgs = [trailCanvas, null, trailHead, trailMotion, 0, 4, .41d, 1d, true, 100];
        updateTrail.Invoke(null, trailArgs);
        if (trailArgs[1] is not FrameworkElement trail || !ReferenceEquals(trailCanvas.Children[0], trail) ||
            !ReferenceEquals(trailCanvas.Children[1], trailHead) || trail.IsHitTestVisible ||
            System.Windows.Media.VisualTreeHelper.GetChildrenCount(trail) != 1 || trailMotion.Y != 136)
            throw new Exception("The streak wake must sit behind the head without moving it or taking input.");
        trailArgs[5] = 0;
        updateTrail.Invoke(null, trailArgs);
        if (trail.Opacity != 0) throw new Exception("A broken streak must shut off its particle wake.");

        var edgeLeds = Get<FrameworkElement>("StageLeds");
        var paintLeds = edgeLeds.GetType().GetMethod("Paint")!;
        void Layout(Size size)
        {
            root.Measure(size);
            root.Arrange(new Rect(new Point(0, 0), size));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            root.UpdateLayout();
        }

        Get<FrameworkElement>("Menu").Visibility = Visibility.Visible;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Collapsed;
        var songTimer = Get<Border>("SongTimerBadge");
        var freePlayP1 = Get<Border>("WheelFreePlayP1");
        var freePlayP2 = Get<Border>("WheelFreePlayP2");
        songTimer.Visibility = freePlayP1.Visibility = freePlayP2.Visibility = Visibility.Visible;
        Get<Image>("Cover").Source = new System.Windows.Media.DrawingImage(new System.Windows.Media.GeometryDrawing(
            System.Windows.Media.Brushes.Teal, null, new System.Windows.Media.RectangleGeometry(new Rect(0, 0, 420, 200))));
        var chartReader = typeof(MainWindow).Assembly.GetType("PacDancegameDemo.Charts")!.GetMethod("ReadSm")!;
        var fixture = "#BPMS:0=127;" + string.Concat(new[] { "Beginner", "Basic", "Difficult", "Expert", "Challenge" }
            .Select((name, i) => $"#NOTES:dance-single::{name}:{i + 1}:0,0,0,0,0:1000\n0100\n0010\n0001;"));
        typeof(MainWindow).GetField("charts", InstancePrivate)!.SetValue(window, chartReader.Invoke(null, [fixture]));
        typeof(MainWindow).GetField("player1Index", InstancePrivate)!.SetValue(window, 0);
        typeof(MainWindow).GetField("player2Index", InstancePrivate)!.SetValue(window, 3);
        var refreshRadar = typeof(MainWindow).GetMethod("RefreshChartRadar", InstancePrivate)!;
        foreach (double width in new[] { 860d, 1280d, 1920d })
        {
            foreach (bool duo in new[] { false, true })
            {
                Get<ColumnDefinition>("Player2DifficultyColumn").Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
                Get<Border>("P2DifficultyCard").Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("P1DifficultyName").Text = "SUPER EXTRA CHALLENGE";
                Get<TextBlock>("P2DifficultyName").Text = "DIFFICULT";
                typeof(MainWindow).GetField("duo", InstancePrivate)!.SetValue(window, duo);
                refreshRadar.Invoke(window, null);
                Layout(new Size(width, width == 860 ? 570 : 720));
                var plot = Get<Grid>("RadarPlotHost");
                var levels = (StackPanel)Get<Grid>("RadarLevelsHost").Children[0];
                if (plot.ActualHeight < 60 || levels.Children.Count != 5 ||
                    System.Windows.Automation.AutomationProperties.GetName(levels.Children[0]).Contains("P1 selected") != true ||
                    System.Windows.Automation.AutomationProperties.GetName(levels.Children[3]).Contains("P2 selected") != duo)
                    throw new Exception("The chart radar and its active difficulty markers must fit beside the song wheel.");
                var scores = Get<Button>("WheelScores");
                if (scores.ActualWidth < 80 || !scores.Content.ToString()!.Contains("HOLD ↓"))
                    throw new Exception("The pad score shortcut is not visible on the song wheel.");
                if (Get<Button>("FirstStepButton").ActualWidth < 68)
                    throw new Exception("The First Step entry does not fit on the song wheel.");
                Point timer = songTimer.TranslatePoint(new Point(), root);
                Point one = freePlayP1.TranslatePoint(new Point(), root);
                Point two = freePlayP2.TranslatePoint(new Point(), root);
                var cover = Get<Image>("Cover");
                if (timer.X < width * .70 || timer.Y + songTimer.ActualHeight > 98 ||
                    one.Y < root.ActualHeight - 48 || one.X > width * .35 || two.X < width * .65 ||
                    cover.ActualHeight < 60 || cover.Stretch != System.Windows.Media.Stretch.Uniform)
                    throw new Exception("Select Music lost its header timer, bottom Free Play labels, or cover art.");
                CheckChartLabel("P1");
                if (duo) CheckChartLabel("P2");
            }
        }

        void CheckChartLabel(string player)
        {
            var label = Get<TextBlock>(player + "DifficultyName");
            var box = Get<Viewbox>(player + "ChartNameBox");
            var visible = label.TransformToAncestor(box).TransformBounds(new Rect(label.RenderSize));
            if (visible.Width <= 0 || visible.Height <= 10 ||
                visible.Right > box.ActualWidth + 1 || visible.Bottom > box.ActualHeight + 1)
                throw new Exception($"Chart label does not fit the {player} card.");
        }
        Console.WriteLine("PASS Windows WPF chart cards and groove radar fit at compact and wide widths.");
        typeof(MainWindow).GetField("duo", InstancePrivate)!.SetValue(window, false);
        songTimer.Visibility = freePlayP1.Visibility = freePlayP2.Visibility = Visibility.Collapsed;

        Get<FrameworkElement>("Menu").Visibility = Visibility.Collapsed;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Visible;
        foreach (double width in new[] { 860d, 1024d, 1280d, 1920d })
        {
            var size = new Size(width, 720);
            Layout(size);
            Point origin = field.TranslatePoint(new Point(), root);
            double fieldWidth = field.ActualWidth;
            double[] xs = targets.Children.Cast<UIElement>().Select(Canvas.GetLeft).ToArray();
            if (window.FindResource("KickMascot") is not System.Windows.Media.DrawingImage)
                throw new Exception("Missing cartoon marquee artwork.");
            if (edgeLeds.IsHitTestVisible || edgeLeds.RenderSize != Get<Grid>("Stage").RenderSize)
                throw new Exception("The stage LED rail layer does not fit or blocks controls.");
            if (fieldWidth <= 0 || xs.Length != 4 || xs.Any(double.IsNaN))
                throw new Exception("The WPF layout was not initialized.");
            for (int i = 0; i < 20; i++)
            {
                Get<TextBlock>("StreakStatus").Text = i % 2 == 0 ? "NEXT 10" : "OVERDRIVE / 50";
                Get<TextBlock>("StreakValue").Text = i % 2 == 0 ? "1" : "200";
                Get<CabinetType>("Countdown").Text = i % 2 == 0 ? "" : "LEAVE STAGE?";
                paintLeds.Invoke(edgeLeds, [i / 20d, (19 - i) / 20d, true]);
                Get<Grid>("StageIntro").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("StageIntroTitle").Text = "EXTRA STAGE";
                Get<TextBlock>("StageIntroLine").Text = "HERE WE GO!";
                Get<TextBlock>("StageIntroTrack").Text = new string('W', 70);
                Get<CabinetType>("Score").Text = (i * 50000).ToString("00000000");
                Get<CabinetCombo>("Combo").Count = i % 3 == 0 ? 0 : i * 51;
                var liveCombo = Get<CabinetCombo>("Combo");
                if ((i % 3 != 0) != (liveCombo.Visibility == Visibility.Visible) || liveCombo.IsHitTestVisible)
                    throw new Exception("The combo counter must show only active combos and never capture input.");
                Get<TextBlock>("GrooveLabel").Text = new[] { "GROOVE", "DANGER", "YOU'RE BACK!" }[i % 3];
                Get<ProgressBar>("Groove").Opacity = i % 3 == 1 ? .7 : 1;
                Get<Border>("P1PaceBadge").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<Border>("P2PaceBadge").Visibility = i % 3 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("P1PaceText").Text = "P1  PB  +999,999";
                Get<TextBlock>("P2PaceText").Text = "P2  ON PB PACE";
                Get<Border>("P1ComboPlaque").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("P1ComboValue").Text = i % 3 == 0 ? "×1.75" : "×2";
                Get<Border>("P2ComboPlaque").Visibility = i % 2 != 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("P2ComboValue").Text = "×1.5";
                Get<TextBlock>("PlayingTitle").Text = i % 2 == 0 ? "Track" : new string('W', 65);
                Get<CabinetType>("Feedback").Text = i % 2 == 0 ? "" : "MARVELOUS";
                Get<Border>("StreakBanner").Opacity = i % 2 == 0 ? 0 : 1;
                Get<FrameworkElement>("BackdropVideo").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Layout(size);
                Point current = field.TranslatePoint(new Point(), root);
                if (Math.Abs(field.ActualWidth - fieldWidth) > .001 || (current - origin).Length > .001 ||
                    !xs.SequenceEqual(targets.Children.Cast<UIElement>().Select(Canvas.GetLeft)))
                    throw new Exception($"Stage moved at viewport width {width} on HUD step {i}.");
            }
            if (Get<CabinetType>("Score").GlyphHeight < 36 || Get<CabinetType>("Feedback").GlyphHeight < 39 ||
                Get<CabinetCombo>("Combo").Height < 64 || Get<CabinetType>("StreakFlash").GlyphHeight < 18)
                throw new Exception("The primary cabinet HUD text should stay large enough to read.");
            var scoreRail = Get<Border>("SoloScoreRail");
            var railBounds = scoreRail.TransformToAncestor(root).TransformBounds(new Rect(scoreRail.RenderSize));
            if (railBounds.Top < origin.Y + field.ActualHeight || railBounds.Bottom > size.Height ||
                Canvas.GetTop(Get<CabinetCombo>("Combo")) <= Canvas.GetTop(Get<Grid>("SoloJudgment")))
                throw new Exception("The score must sit below the field and the combo below the judgment.");
            foreach (string badge in new[] { "P1ComboPlaque", "P2ComboPlaque" })
            {
                var plaque = Get<Border>(badge);
                if (plaque.Visibility != Visibility.Visible) continue;
                Rect bounds = plaque.TransformToAncestor(root).TransformBounds(new Rect(plaque.RenderSize));
                if (bounds.Width < 160 || bounds.Bottom > 99 || bounds.Left < 0 || bounds.Right > width)
                    throw new Exception("The active multiplier plaque is clipped or obscures the playfield.");
            }
            Console.WriteLine($"PASS Windows WPF stage at {width:0}px");
        }
        Get<Border>("P1PaceBadge").Visibility = Get<Border>("P2PaceBadge").Visibility = Visibility.Collapsed;
        Get<Grid>("DuoOverlay").Visibility = Visibility.Visible;
        Get<Canvas>("StageSurface").Visibility = Visibility.Collapsed;
        var duoSurface = Get<Canvas>("DuoSurface");
        var railType = edgeLeds.GetType();
        double railOutside = (double)railType.GetField("EdgeInset")!.GetRawConstantValue()! +
            (double)railType.GetField("RailWidth")!.GetRawConstantValue()! + .5;
        foreach (double width in new[] { 860d, 1280d, 1920d })
        {
            Layout(new Size(width, 680));
            foreach (FrameworkElement deck in duoSurface.Children)
            {
                double left = Canvas.GetLeft(deck);
                if (!double.IsFinite(left) || left < railOutside || left + deck.ActualWidth > duoSurface.ActualWidth - railOutside)
                    throw new Exception($"A wider LED rail overlaps a player deck at {width}px.");
            }
        }
        Get<Grid>("Stage").Visibility = Visibility.Collapsed;
        Get<Grid>("Results").Visibility = Visibility.Visible;
        var failScores = Get<Button>("ResultScores");
        Get<TextBlock>("ResultsTitle").Text = "STAGE FAILED";
        Layout(new Size(860, 570));
        if (failScores.ActualWidth < 130 || !failScores.Content.ToString()!.Contains("← / ↓"))
            throw new Exception("The results screen does not show the direct pad instructions for High Scores.");

        foreach (bool duo in new[] { false, true })
        {
            Get<Border>("GradeCard2").Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            Get<ColumnDefinition>("ResultPlayer2Column").Width = duo ? new GridLength(4, GridUnitType.Star) : new GridLength(0);
            Get<ColumnDefinition>("ResultSongColumn").Width = new GridLength(duo ? 2 : 2.5, GridUnitType.Star);
            Get<TextBlock>("Grade").Text = "AAA";
            Get<TextBlock>("Grade2").Text = "AA";
            Get<TextBlock>("ResultChart1").Text = new string('W', 70);
            Get<TextBlock>("ResultChart2").Text = "CHALLENGE   •   19";
            Get<TextBlock>("RevealCaption").Text = "EXTRA STAGE UNLOCKED!";
            Get<TextBlock>("ResultsScore").Text = "1,000,000";
            Get<TextBlock>("ResultTrackTitle").Text = "A VERY LONG SONG TITLE THAT NEEDS TO FIT ON THE RESULTS SCREEN";
            Get<TextBlock>("ResultArcade1").Text = "ARCADE  1873000";
            Get<TextBlock>("ResultBonus1").Text = "COMBO +823,000   ·   FULL COMBO +50,000";
            Get<TextBlock>("ResultArcade2").Text = "ARCADE  1463900";
            Get<TextBlock>("ResultBonus2").Text = "COMBO BONUS +463,900";
            var setFullCombo = typeof(MainWindow).GetMethod("SetFullComboAward",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            // Drive the result badge through the same scored steps as normal play.
            var roundType = typeof(MainWindow).Assembly.GetType("PacDancegameDemo.Round")!;
            var stepType = typeof(MainWindow).Assembly.GetType("PacDancegameDemo.Step")!;
            var steps = Array.CreateInstance(stepType, 1);
            steps.SetValue(Activator.CreateInstance(stepType, [0, 1d, null]), 0);
            var round = Activator.CreateInstance(roundType, [steps])!;
            roundType.GetMethod("Press")!.Invoke(round, [0, 1d]);
            roundType.GetMethod("FinishSong")!.Invoke(round, null);
            setFullCombo.Invoke(window, [round, false, true]);
            if (!Get<TextBlock>("ResultsAward").Text.Contains("MARVELOUS FULL COMBO"))
                throw new Exception("The result card did not show the earned Full Combo tier.");
            Get<Border>("P1RecordStamp").Visibility = Visibility.Visible;
            Get<Border>("P2RecordStamp").Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            Layout(new Size(860, 480));
            foreach (string card in duo ? new[] { "GradeCard1", "GradeCard2", "ResultJacketCard" } : new[] { "GradeCard1", "ResultJacketCard" })
            {
                var el = Get<Border>(card);
                if (el.TransformToAncestor(root).TransformBounds(new Rect(el.RenderSize)) is var bounds &&
                    (bounds.Width < (card == "ResultJacketCard" ? 90 : 180) || bounds.Left < 0 || bounds.Right > 860 || bounds.Top < 0 || bounds.Bottom > 480))
                    throw new Exception($"{card} is clipped at the compact cabinet size.");
            }
        }
        Console.WriteLine("PASS Windows WPF cabinet result cards fit single and versus layouts.");
        Get<Grid>("Results").Visibility = Visibility.Collapsed;
        var modifiers = Get<Grid>("ModifierOverlay");
        modifiers.Visibility = Visibility.Visible;
        var cards = Get<Grid>("ModifierCardsHost");
        var p2 = (FrameworkElement)cards.Children[1];
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var paint = typeof(MainWindow).GetMethod("PaintModifiers", Private)!;
        var navigate = typeof(MainWindow).GetMethod("NavigateModifiers", Private)!;
        paint.Invoke(window, new object[] { 0 });
        paint.Invoke(window, new object[] { 1 });
        navigate.Invoke(window, new object[] { 1, 1 }); // Direction row.
        navigate.Invoke(window, new object[] { 1, 3 }); // P2 reverse, keeping P1 untouched.
        string DirectionFor(int player)
        {
            var panel = (StackPanel)((Border)cards.Children[player]).Child;
            var line = (Grid)((Border)panel.Children[2]).Child;
            var labels = (StackPanel)line.Children[0];
            return ((TextBlock)labels.Children[1]).Text;
        }
        string p1Before = DirectionFor(0);
        string p2Changed = DirectionFor(1);
        navigate.Invoke(window, new object[] { 1, 3 });
        if (DirectionFor(0) != p1Before || DirectionFor(1) == p2Changed)
            throw new Exception("Player modifier cards do not update independently.");

        foreach (bool duo in new[] { false, true })
        {
            p2.Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            Get<ColumnDefinition>("ModifierP2Column").Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            Layout(new Size(860, 480));
            foreach (FrameworkElement card in cards.Children.Cast<FrameworkElement>().Where(x => x.Visibility == Visibility.Visible))
            {
                Rect bounds = card.TransformToAncestor(root).TransformBounds(new Rect(card.RenderSize));
                if (bounds.Width < 180 || bounds.Left < 0 || bounds.Right > 860 || bounds.Top < 98 || bounds.Bottom > 432)
                    throw new Exception("Player modifiers are clipped at compact cabinet size.");
            }
        }
        Console.WriteLine("PASS Windows WPF player modifier cards fit and change independently.");
        window.Close();
        app.Shutdown();
    }
}
