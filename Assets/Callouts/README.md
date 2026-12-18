# Announcer voice pack

Drop MP3 clips directly in this folder and run the game. If using the packaged build, create this folder beside the executable at `Assets/Callouts`. The game rescans before each stage and when opening Cabinet Options or selecting **Test announcer**.

| Event | Filename |
|---|---|
| Step judgments | `marvelous.mp3`, `perfect.mp3`, `great.mp3`, `good.mp3`, `miss.mp3` |
| Hold completed | `hold-ok.mp3` |
| Any exact combo count (2+) | `combo-20.mp3`, `combo-75.mp3`, etc. |
| Any exact streak count (2+) | `streak-10.mp3`, `streak-25.mp3`, `streak-50.mp3`, `streak-100.mp3`, etc. |
| Miss after a chain of at least ten hits | `combo-broken.mp3` |
| Countdown / chart start | `stage-ready.mp3`, `stage-go.mp3` |
| Song passed / failed | `stage-clear.mp3`, `stage-failed.mp3` (also `song-success.mp3` / `song-failed.mp3`) |

| Low life / recovery | `danger.mp3`, `comeback.mp3` |
| Four Full Combo tiers | `full-combo.mp3`, `great-full-combo.mp3`, `perfect-full-combo.mp3`, `marvelous-full-combo.mp3` |
| Personal best beaten on a clear | `new-record.mp3` |
| Full marathon lap cleared | `grand-champion.mp3` |

The new run cues have original cabinet jingles even without a voice pack. Results use a single voice when several awards land together.

Clips are optional and missing ones are silent. Case, spaces, and underscores in filenames are accepted. Use one file per event. Keep judgments short (under one second is ideal). Only one voice plays at a time, independently of the song. Higher-priority clips can interrupt lower-priority ones, and judgments are spaced out. At the same count, the streak clip takes priority over the combo clip. Custom audio-only milestones don't change the four visual streak thresholds.

In **Cabinet Options**, use **Announcer volume** to adjust or mute the voice independently of the song, and **Test announcer** to play a recognized clip. The volume is saved locally.
