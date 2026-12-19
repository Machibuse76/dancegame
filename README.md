# Four-panel rhythm game

The cabinet uses an original comic-book skin: candy-color sticker arrows, burst judgments, and a vector sneaker mascot on the attract marquee and on tracks without cover art. The skin is shared by Solo, 2P, and autoplay demos; background video brightness is still adjustable in Cabinet Options.

A Windows WPF, one- or two-player four-panel rhythm game. The arcade skin and timing are original; no DDR graphics, music, or branding are bundled. Gameplay uses one full-width music-video canvas behind both decks, lightly drawn lane guides, bright outlined arrows, and slim gold cabinet trim. Versus keeps life meters up top. Both modes show colored scores along the bottom and a large pink combo count with a cyan label directly below the judgment. The score, judgments, and callouts use the game’s original block-letter alphabet, with no fonts to install. Cabinet and player background settings still control dimming.

## Play

1. On Windows, unzip the Windows build and run `PacDancegameDemo.exe`, or install .NET 8 and run `dotnet run --project pac-dancegame-demo.csproj`.
2. Spin the curved **Song Wheel** with ↑/↓ (or the mouse wheel) and pick **Neon Circuit** or a track from your library. The active card shows BPM and chart count, with large P1/P2 difficulty cards, level meters, and any saved local best. Use ←/→ on each player's pad or the card's mouse buttons to change that player's chart. Stay on a song to hear a preview that loops about every 30 seconds. The selected jacket swings to the front and the lettering catches a quick shine; disabling Windows animations keeps the curve without the movement.
3. Press Enter to start. Hit the four arrows as they reach the fixed targets at the top. For simultaneous steps, press both; for a hold, keep the lane down through the tail. Holds have a trail of smaller lane-colored arrows instead of a solid bar. The trail shimmers on approach, glows brighter while held, and ends in a pale outlined arrow. Turning off Windows animations leaves a static glow and sparkle pattern.
4. The groove meter drops on misses. The results screen shows accuracy, score, grade, maximum combo, and completed holds.

Hits build your streak. During an active streak, scrolling arrows shimmer and leave lane-colored echoes (disabled if Windows animations are off). The rails light up and a short banner appears at **10, 25, 50, and 100**. Each milestone has a short edge effect: cyan sparks, violet lightning, rising flames, then a gold-and-pink confetti burst. The effects run behind the arrows, with static art when Windows animations are off. A miss clears the effect and starts the streak over. Toggle **Streak effects** in Cabinet Options to keep the counter without the light or pop-up. The effects don't change scoring.

For a visual smoke test on Windows, play a track with a looping MP4 (and one that cycles images), cross a streak threshold, then miss. The video may change, but the lane boundaries and receptors should stay put. Turning streak effects off shouldn't change the track, note positions, or scoring.

## Play with a USB dance pad

The four panels can operate the whole game without separate Start/Back buttons:

| Screen | Tap | Hold |
|---|---|---|
| Track select | ↑↓ song, ←→ chart | → play, ← cabinet options |
| Cabinet options | ↑↓ select, ←→ adjust | → choose, ← close |
| Stage | Four panels hit notes and hold tails | Hold ← for 2.2 seconds **between notes** to open the leave-stage prompt; tap ← to resume or → to return |
| Results | — | ← or → returns to track select |

Hold ← on track select to find **Map USB pad panels**, **Background visibility**, practice tempo/offset, fullscreen/windowed, and **Exit game**. A generic pad that sends unrecognized buttons opens mapping when you first press one. Step off, then press and release LEFT, DOWN, UP, RIGHT as prompted. Mappings are saved locally. Inactive calibration returns to track select after 15 seconds.

**GAMR extra menu buttons (USB or Bluetooth):** In orange Rhythm mode, use **Map USB pad panels** first for each pad. Then open **Cabinet Options → Map pad menu buttons** and press an extra button on that pad for each role: **Start / Confirm**, **Back / Options**, **Player Mods**, and **High Scores**. Press → or Enter to skip a role if your pad has fewer than four extras. Repeat on the second pad. In versus, choose **USB GAME CONTROLLERS** under **2P input** if Auto chooses another device type. Only buttons Windows reports separately are mappable; the four arrows and their hold shortcuts still work. Start confirms even on initials/results; Back opens the exit confirmation during play and resumes if tapped again there.

Keyboard-emulating pads can send the arrow keys. XInput pads use D-pad or X/A/Y/B and their optional Start/Back buttons. Generic USB devices are supported when Windows exposes the pad as a game controller through WinMM; POV hats, X/Y axes and independent buttons are read. A single axis/hat cannot report opposing directions at once; for opposite-panel jumps choose the pad's independent-button mode if it has one.

For keyboard testing, tap the arrow keys to browse and select a chart, then press Enter to start and play with ← ↓ ↑ →. WASD mirrors the four lanes. Long left/right holds simulate the corresponding pad actions. Escape goes back, F11 toggles fullscreen, and Q quits. Tapping a key again requires releasing it first; Windows key-repeat is intentionally ignored during play.

## Local two-player

At Track Select on a new session, step on the second detected controller to join, then release to arm P2 controls. For keyboard testing, press **J/K/I/L** once to join. **F2** and **Players → 2 PLAYER** still toggle the mode manually. Two USB pads that both type the same arrow keys still need the one-time session assignment in Cabinet Options. Both players share the song and video, but choose their own chart and have independent notes, timing, combo, score, and life. Either player can continue if the other fails. Left/right on Player 2's pad adjusts their chart; either player can change the song. For keyboard testing, P1 uses arrow keys or WASD and P2 uses **J/K/I/L** (left/down/up/right).

For two USB game controllers, connect both and start with **2P input → AUTO**. The game selects two distinct controller slots from one input API to avoid counting the same pad twice. Pad-to-join uses two distinct devices discovered on the same controller interface. If Auto picks the wrong interface, use **XInput** or **USB Game Controllers**. **Swap pad assignments** flips the two sides. For two mats that both emulate the arrow keys, choose **Assign two USB keyboard pads** and step on each in turn. These Raw Input assignments last until the app closes and can be redone after unplugging. A legacy pad that sends plain numbered buttons can be mapped via **Map USB pad panels**; equivalent ports are mapped separately. Opposing-direction jumps still depend on the pad's hardware reporting both panels at once.

For **GAMR Play Pads**, connect both over USB and set each to Rhythm mode. Use **USB Game Controllers** and map each pad separately; they are gamepads, not keyboard pads. See the [GAMR Windows USB guide](https://support.getgamr.com/support/solutions/articles/68000042280-stepmania-on-a-windows-pc-or-laptop-via-usb-cable). Then try both pads independently and test an opposite-panel jump on each.

This is two-player versus, not one-player Double or Pump's separate five-panel play style.

## Cabinet session, calibration and records

- **Calibrate timing:** Tap a panel in time with the audible clicks. The game measures a cabinet-wide timing correction; you can also adjust it manually in 5 ms steps. Positive values compensate for late input. Both players use the same setting.
- **Scroll speed:** 0.5× to 3× changes arrow travel only. Song tempo and hit windows are unchanged. Judgments show early/late when the timing error is at least 25 ms.
- **Neon Circuit:** The included original track now has three authored Basic, Difficult and Expert charts; MP3s without charts still use practice patterns.
- **First Step:** On the song wheel, hold ← to open Cabinet Options, then hold → on the first row, **First Step**. You can also press **F6** or click **First Step**. The shelf includes **Bubble Boulevard** for taps and holds, **Skate Parade** for jumps, and the Basic chart of **Neon Circuit**. Switch back with **All Songs**. The new original songs have hand-authored charts and need no downloads.
- **Player modifiers:** From the song wheel, hold ↑, press **M**, or click **Player Mods**. Each pad selects its own row with ↑/↓ and changes it with ←/→. Hold → to play or hold ← to return to the wheel. The normal hold-→ start skips this screen. Saved settings control each player's scroll speed, up/down direction, and how much video shows through their lane area. They don't change step timing, scores, or the video outside the lanes.
- **Chart radar:** The wheel shows P1 and P2 chart profiles as they choose difficulties. Jumps counts rows with simultaneous panels; Holds counts hold arrows; Speed is the peak step rows per second over a two-second window; Stamina is the longest run with gaps of 0.5 seconds or less. Generated practice charts show an illustrative 30-second sample.
- **Marathon (default):** Choose your first song and chart. After the grade and any high-score prompts, the game highlights a random unplayed song on the wheel. Press Start to play it, or wait for the selection clock. The first lap raises the chart one step after each third of the library where harder charts exist. Clear every playable song to see the **Grand Champion** ranked total and start a new lap on each song's hardest chart. Versus advances if at least one player clears and shows each player's cleared-stage total. A failed run ends; per-song scores still work. Use **Cabinet Options → End current marathon** between songs to pick freely again, or **Play mode → Single Song** to turn off progression. First Step remains a practice shelf.
- **Three-song arcade set:** Choose it under Cabinet Options → Play mode, then choose a song between rounds. A failed round still counts. If the same player clears all three stages with **AA or better** (95%+), the cabinet unlocks one **Extra Stage**. Pick any song for the bonus round; it counts toward the final totals and cannot unlock another bonus.
- **Cabinet presentation:** The opening card announces the stage before the countdown. Results land with a drumroll and separate P1/P2 grades, combos, and judgment counts. High-score initials entry follows the reveal. The sneaker dances to chart timing during video-free play and demos, and reacts to clears, full combos, and fails at results. Songs with background video keep it unobstructed.
- **Hit particles:** Good hits kick up dust, Great hits throw shards, Perfect hits burst into stars, Marvelous hits spray prisms, and completed holds get a gold halo. Cleaner timing within the same grade gives a denser burst. Jumps light both lanes at once. The effect works in solo, versus, and autoplay; it stays behind the arrows, respects Windows' animation preference, and can be switched off under **Cabinet Options → Hit particles** independently of streak effects.
- **Cabinet streak show:** At 10, 25, 50, and 100 hits, bulbs sweep up the edge of each player’s field. Moving arrows and hold tails leave longer, brighter sparkling wakes as the combo grows, with more sparks at higher tiers. Behind the lanes, drifting particles grow denser with the live combo count, including between milestones and past 100. The colors progress from cyan motes to violet shards, orange embers, and gold-and-pink confetti. The lanes also take on a see-through tint in their arrow colors. Both switch off when the combo breaks; reduced motion keeps the tint still and disables drifting particles. Reaching 100 triggers **Combo Fever**, with confetti and a brighter chime. The effects stay behind the arrows, follow the **Streak effects** toggle, and the bulbs remain still when Windows animations are off. Cabinet sounds volume controls the chimes.
- **Music LED bars:** The full-height left rail follows bass and the right follows the overall song level in play and autoplay demos. They read the soundtrack actually in use (MP4 or fallback audio), not the microphone or Windows desktop output. Turn them off under **Music LED bars** in Cabinet Options. Windows reduced-motion settings leave a steady pilot light.
- **Cabinet sounds:** Original wheel clicks, P2 join, stage jingles, and result cues are included. Adjust **Cabinet sounds** in Cabinet Options independently of the MP3 announcer and attract demo audio. The stage and results animations respect Windows' animation setting.
- **Arcade score bonuses:** Every player has their own combo multiplier. At 10/25/50/100 consecutive hits, subsequent hits (including the milestone hit) get ×1.25/×1.5/×1.75/×2. A miss resets the multiplier but doesn't take back earned points. A completed full combo adds 50,000. Each player's active multiplier appears in a large plaque above the playfield, and results show the ranked score and bonus breakdown. Grades, Extra Stage qualification, set totals, and high-score tables still use the original accuracy-based scoring.
- **Danger and Comeback:** Each live player's groove meter warns at 25% or below. Get back to 42% to earn the gold “YOU'RE BACK!” cue. The warning is local to the meter, with no pulsing when Windows animations are off.
- **Stage results:** Clear and fail share a wide report with a large grade, ranked score and song jacket. The step table shows max combo, each judgment, completed holds, and FAST/SLOW hits 25 ms or more off the beat. Arcade bonuses, pad-accessible high scores, and both versus scorecards remain separate from ranked scoring.
- **Four Full Combo finishes:** Results distinguish Full Combo (Good or better), Great Full Combo, Perfect Full Combo, and Marvelous Full Combo. Holds must be completed and every step judged. The strongest result gets the cabinet jingle, and a Marvelous card gets its own star shower if Windows animations are enabled. These awards don't change the ranked score.
- **Personal-best chase:** Set **P1/P2 initials** in Cabinet Options. Once those initials have a clear on a chart, each player's pace compares their ranked points with that personal best's average at the same number of judged steps. The first clear sets the comparison score; only a higher clear earns the **NEW RECORD** stamp. These personal records are tracked separately from the public cabinet top ten.
- **Song high scores:** Clear a chart and place in its local top 10 to enter initials. Use ↑/↓ to change the letter, ←/→ to move, hold → to save, or hold ← to skip. Both players can qualify in versus and enter initials in turn. The cabinet stores a separate table for each song and chart; practice difficulties have their own tables, and existing single best clears are carried forward when their chart matches.
- **View a table:** On the song wheel, **hold ↓** on either pad to open that player's selected song and chart. Tap ←/→ to switch charts and hold either side to return. You can also click **Scores**, press **F4**, or tap ← or ↓ on either pad after a clear or a fail. No demo scores are recorded.
- The cabinet opens in **Attract Mode**. When idle attract is enabled, it also returns after 35 seconds without a fresh selection. Attract mode alternates the cabinet marquee with autoplay excerpts from the song library. **F3** or **Run attract demo now** starts it immediately. Tap a panel or pad button, press a key, or click the screen to stop the demo and enter Track Select with a fresh 60-second countdown. The wake press never selects a song.

The Select Music countdown allows 60 seconds once you start browsing or leave attract mode. It pauses while the window is inactive and while an options panel or scores is open. If time runs out, the selected playable song and chart start after the controls are released. The countdown stays idle on an untouched cabinet so the normal attract loop can start.

## Attract Mode excerpts

An **11-second How to Play** shows a tap, a hold, and a jump at the start of the attract loop and once per rotation. Step on any panel to leave it. Windows reduced-motion settings show static examples instead.

Demos play **about 40 seconds** by default. If any songs have playable video, the attract loop rotates through only those songs. When none can play with video, it falls back to audio-only demos with artwork. Autoplay doesn't award records, change the selected song, or count toward an arcade set. **Idle attract loop** and **Attract volume** are saved independently in Cabinet Options.

Attract uses the configured preview start or `#SAMPLESTART` when available, otherwise it picks a playable section near the first third. Override individual demos without changing song-wheel previews:

```json
{ "attractStartSeconds": 48.5, "attractLengthSeconds": 45 }
```

Demos can be set to 5–60 seconds where the media permits. Videos with a separate soundtrack are limited by the shorter file. Song-wheel previews use a separate 30-second default and loop until you leave the selection. Use `previewStartSeconds` and `previewLengthSeconds` to override the hook. StepMania `#SAMPLESTART` sets the cue when no override is provided; a `#SAMPLELENGTH` longer than 30 seconds can extend it. Screen fades and visual demo fades respect the Windows animation setting and don't delay controls or scoring.

## Existing songs and charts

Keep one folder per track under `Assets/Songs`, next to the executable or in the source checkout. A single MP4 with an audio track is enough. When a folder contains both video and standalone audio, the game tries the MP4 soundtrack first and falls back to the MP3 or PCM WAV if the MP4 is silent (no audio stream), missing, or unreadable. A `title.png`, `title.jpg` or `title.jpeg` takes priority as jacket art. If none exists, the song wheel asks Windows for a frame from the MP4 in the background. If no frame is available, the original mascot art stays in place. No song files are changed. Other images cycle during play. When using the MP4 soundtrack, its picture and audio share one player and playback clock. If standalone audio is used, the MP4 can still play muted behind the lanes. Cabinet Options offers three background visibility levels. An unreadable MP4 falls back to the song images.

Add one StepMania `.sm` file alongside that track for authored four-panel `dance-single` charts. If there are multiple audio files, use the same basename for the music and chart. The importer handles measure subdivisions, BPM changes, offsets, stops, taps, jumps and holds. Mines and other non-step symbols are ignored; rolls, SSC and multiplayer charts aren't supported.

Without a chart, Practice estimates BPM and the first beat from the soundtrack it actually plays (MP4 first, then standalone audio). Estimated BPM is marked with a ~. If audio analysis does not find a steady beat, Practice uses 120 BPM and a zero offset unless you've entered values. This is tempo detection, not automatic authored choreography. Difficulty changes the generated steps and scroll approach, not the tempo. A StepMania chart keeps its own timing: the MP4 and backup MP3 should be the same edit and start at the same point. Override BPM and/or first beat in optional `song.settings.json`:

```json
{ "bpm": 128, "firstBeatSeconds": 0.58 }
```

You can also adjust Practice BPM with +/− and the first beat with [ / ] before playing. These in-menu adjustments are for the current selection and aren't saved.

## Optional MP3 announcer

Put your own short MP3s in [`Assets/Callouts`](Assets/Callouts/README.md). Use names such as `great.mp3`, `combo-20.mp3`, `streak-25.mp3`, `stage-failed.mp3`, and `stage-clear.mp3`. In Visual Studio, use the folder next to the project file; in the packaged build, use `Assets/Callouts` beside the executable. You only need to add the cues you want. Use **Test announcer** and **Announcer volume** in Cabinet Options to audition the pack and adjust its volume without affecting the song.

## Timing checks

Run `dotnet run --project tests/PacDancegame.TimingTests.csproj` for the chart parser, timing, hold, scoring, and USB input routing checks. For a Windows smoke test: launch the executable, play Neon Circuit, hit a jump and a hold, fail or finish a stage, then return to the menu. Verify controller input and audio timing on the actual cabinet separately.

Windows-only layout smoke test: `dotnet run --project tests/windows/StageLayoutSmoke.csproj`. It exercises the actual WPF view at several widths, changing the score, streak banner, song title, and video visibility while checking that the playfield and all four receptors keep the same coordinates.
