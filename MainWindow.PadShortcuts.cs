using System.IO;
using System.Text.Json;
using System.Windows;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionPadShortcuts = 27;
    private static readonly string[] ShortcutNames = ["START / CONFIRM", "BACK / OPTIONS", "PLAYER MODS", "HIGH SCORES"];
    private static string ShortcutProfilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "pad-shortcuts.json");

    private readonly Dictionary<string, int[]> shortcutBindings = new(StringComparer.Ordinal);
    private readonly List<int> capturedShortcuts = [];
    private PadShortcut previousPadButtons, previousSecondPadButtons;
    private string? shortcutDevice;
    private bool mappingShortcuts, shortcutsWait;
    private double shortcutDeadline;

    private PadShortcut GenericButtons(PadRead read) =>
        PadShortcutMap.Read(shortcutBindings.GetValueOrDefault(SlotKey(read)), read.Down, GenericPanelCodes(read));

    private void LoadShortcutBindings()
    {
        try
        {
            if (!File.Exists(ShortcutProfilePath)) return;
            var saved = JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(ShortcutProfilePath));
            if (saved is null) return;
            foreach (var (key, codes) in saved)
                if (PadShortcutMap.Valid(codes)) shortcutBindings[key] = codes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void BeginShortcutMapping()
    {
        mappingShortcuts = shortcutsWait = true;
        shortcutDevice = null;
        capturedShortcuts.Clear();
        shortcutDeadline = interfaceClock.Elapsed.TotalSeconds + 30;
        PadOptionsTitle.Text = "MAP PAD MENU BUTTONS";
        PadOptionList.Visibility = Visibility.Collapsed;
        PadHelp.Text = "Map the four arrows first. Then release all buttons and press an extra button on the pad you want to map.";
        Footer.Text = "ENTER OR → SKIPS   /   ESC CANCELS   /   ← CANCELS ON THE PAD BEING MAPPED";
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
    }

    private void CaptureShortcutButtons(List<PadRead> devices)
    {
        double now = interfaceClock.Elapsed.TotalSeconds;
        if (now >= shortcutDeadline) { EndShortcutMapping(false); return; }
        if (shortcutsWait)
        {
            if (devices.Any(d => d.Down.Length > 0)) return;
            shortcutsWait = false;
            if (capturedShortcuts.Count == ShortcutNames.Length) { EndShortcutMapping(true); return; }
            ShowShortcutPrompt();
            return;
        }

        var active = devices.Where(d => d.Down.Length > 0 && (shortcutDevice is null || SlotKey(d) == shortcutDevice)).ToArray();
        if (active.Length != 1) return;
        var device = active[0];
        if (!GenericMapped(device))
        {
            PadHelp.Text = "Map this pad's four arrows under Map USB pad panels first. Esc goes back.";
            shortcutsWait = true;
            return;
        }
        int directions = GenericMask(device);
        if (directions != 0)
        {
            if (directions == Floor.Right) { shortcutDevice ??= SlotKey(device); SkipShortcut(); }
            else if (directions == Floor.Left && shortcutDevice is not null) EndShortcutMapping(false);
            else { PadHelp.Text = "Use an extra button, not a dance arrow. Release to retry."; shortcutsWait = true; }
            return;
        }
        var buttons = device.Down.Where(code => code is >= 1 and <= 32).ToArray();
        if (buttons.Length != 1 || capturedShortcuts.Contains(buttons[0]))
        {
            PadHelp.Text = "Press one unused extra button. Release to retry.";
            shortcutsWait = true;
            return;
        }

        shortcutDevice = SlotKey(device);
        capturedShortcuts.Add(buttons[0]);
        shortcutsWait = true;
        shortcutDeadline = now + 30;
        PadHelp.Text = "Mapped. Release the button.";
    }

    private void ShowShortcutPrompt() => PadHelp.Text =
        $"Press an extra button for {ShortcutNames[capturedShortcuts.Count]} ({capturedShortcuts.Count + 1}/4). Enter or → skips.";

    private void SkipShortcut()
    {
        if (capturedShortcuts.Count >= ShortcutNames.Length) return;
        capturedShortcuts.Add(0);
        shortcutsWait = true;
        shortcutDeadline = interfaceClock.Elapsed.TotalSeconds + 30;
    }

    private void EndShortcutMapping(bool save)
    {
        mappingShortcuts = false;
        string message = "Pad button mapping canceled.";
        if (save && shortcutDevice is { } key)
        {
            if (capturedShortcuts.All(code => code == 0)) shortcutBindings.Remove(key);
            else shortcutBindings[key] = capturedShortcuts.ToArray();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ShortcutProfilePath)!);
                File.WriteAllText(ShortcutProfilePath, JsonSerializer.Serialize(shortcutBindings));
                message = "Pad menu buttons saved. Repeat for a second pad if needed.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { message = "Mapped for this session; Windows could not save the settings."; }
        }
        else if (save) message = "No pad selected. Nothing changed.";
        OpenOptions();
        Footer.Text = CurrentMenuControls;
        UpdateOptions(OptionPadShortcuts);
        ResetPadMenus();
        PadHelp.Text = message;
    }

    private void ResetPadMenus()
    {
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
    }

    private bool RoutePadButtons(PadShortcut actions, int player)
    {
        if (actions == PadShortcut.None) return false;
        if (inStage && !confirmingExit)
        {
            if (!actions.HasFlag(PadShortcut.Back)) return false;
            OpenExitConfirm();
            return true;
        }
        if (actions.HasFlag(PadShortcut.Back)) BackSelection(player);
        else if (actions.HasFlag(PadShortcut.Start)) ActivateSelection();
        else if (actions.HasFlag(PadShortcut.Scores))
        {
            if (TrackSelectOpen || Results.IsVisible) OpenSongScores(player);
            else if (ScoreOverlay.IsVisible && scoreEntry is null) CloseScoreScreen(save: false);
        }
        else if (actions.HasFlag(PadShortcut.Mods))
        {
            if (ModifiersOpen) CloseModifiers(play: false);
            else if (TrackSelectOpen) OpenModifiers();
        }
        return true;
    }
}
