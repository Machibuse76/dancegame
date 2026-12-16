# PAC Dancegame · Arcade Mix

A Windows WPF, single-player four-panel rhythm game. The arcade skin and timing are original; no DDR graphics, music, or branding are bundled.

## Play

1. On Windows, unzip the Windows build and run `PacDancegameDemo.exe`, or install .NET 8 and run `dotnet run --project pac-dancegame-demo.csproj`.
2. Pick **Neon Circuit**, the included practice track, or a track from your existing song folders.
3. Press Enter to start. Hit the four arrows as they reach the fixed targets at the top. For simultaneous steps, press both; for a hold, keep the lane down through the tail.
4. The groove meter drops on misses. The results screen shows accuracy, score, grade, maximum combo, and completed holds.

| Control | Keyboard | XInput controller 1 |
|---|---|---|
| Choose song / chart | ↑ ↓ / ← → | D-pad |
| Play / leave results | Enter, Space, or 1 | Start |
| Step | ← ↓ ↑ → or A S W D | D-pad or X A Y B |
| Return to track select | Esc | Back |
| Toggle fullscreen / quit | F11 / Q | — |

Keyboard-emulating dance pads can send the four arrow keys. Opposite-direction jumps require a pad/controller that actually sends both inputs at once. DirectInput-only devices aren't handled natively.

## Existing songs and charts

Keep one folder per track under `Assets/Songs`, next to the executable or in the source checkout. An MP3 or PCM WAV is required. A `title.png`, `title.jpg` or `title.jpeg` is optional; other images cycle during play. An optional MP4 plays muted over the stage.

Add one StepMania `.sm` file alongside that track for authored four-panel `dance-single` charts. If there are multiple audio files, use the same basename for the music and chart. The importer handles measure subdivisions, BPM changes, offsets, stops, taps, jumps and holds. Mines and other non-step symbols are ignored; rolls, SSC and multiplayer charts aren't supported.

Without a chart, Practice generates repeatable Basic, Difficult and Expert patterns (not automatic beat detection). Difficulty changes the steps and scroll approach, not the tempo. Set BPM and first beat in optional `song.settings.json`:

```json
{ "bpm": 128, "firstBeatSeconds": 0.58 }
```

You can also adjust Practice BPM with +/− and the first beat with [ / ] before playing. These in-menu adjustments are for the current selection and aren't saved.

## Timing checks

Run `dotnet run --project tests/PacDancegame.TimingTests.csproj` for the timing, chart parser, holds, and scoring checks. For a Windows smoke test: launch the executable, play Neon Circuit, hit a jump and a hold, fail or finish a stage, then return to the menu. Verify controller input and audio timing on the actual cabinet separately.
