# Music analyzer contract

Agreed between the Lead and the Beat Listener. The code side is `IMusicAnalyzer` and `MusicFrame` in
`KaijuBeatCity/Assets/Scripts/Analysis/`. Neither side changes those two files or this page alone.

## Input
- Mono `float` samples from -1 to 1. The sample rate is given to the constructor: normally 48000 Hz,
  and 44100 Hz must work too, because built-in songs may use it.
- `Process(samples, count)` runs once per game frame with 0 to 131072 samples, usually about 800.
  Results must not depend on how the sound is cut into calls, apart from which call reports an event.
- Listen mode keeps sending samples during silence, as zeros.
- Built-in songs are scanned before the round by calling `Process` as fast as possible, so the
  analyzer must never read a clock.

## Output
| Field | Rule |
|---|---|
| `Time` | Samples processed since `Reset`, divided by the sample rate |
| `Bass`, `Mid`, `High` | 0 to 1, smoothed enough to drive a moving bar. Roughly below 150 Hz, 300 to 2500 Hz, above 5000 Hz |
| `Beat` | True when at least one beat fell inside this call. Never true while `Silent` |
| `LastBeatTime` | Time of the latest beat, NaN before the first |
| `NextBeatTime` | Always later than `Time`. NaN while `Silent` or when no steady beat is known |
| `Tempo` | 0 until a steady beat is found. After that it keeps the last known tempo, even in silence, until `Reset` |
| `SectionEnergy`, `Section` | The last 8 seconds compared with the rest of the song. `Section` must not flicker between two values |
| `Drop` | True for one call when quiet music turns loud. Not for a song simply starting, and at most once every 8 seconds |
| `Silent` | True within 0.5 s of the sound stopping, false within 0.1 s of it starting |

## Limits
- C# 9 and .NET Standard 2.1, no Unity, no packages, no threads.
- No memory allocation in `Process` after construction.
- Under 1 ms for an 800-sample call on the laptop, in a Release build.
- Keeps at most 10 seconds of sound, in memory only. Never saves, logs or sends samples.

## Tests
Run with `dotnet run -c Release --project analyzer-tests`. It uses only music generated in code, needs
no packages, prints one line per check with the measured number, and returns a non-zero exit code if
any check fails.

1. **Tempo:** within 3 BPM at 80, 120 and 160 BPM. Half or double tempo counts as wrong.
   When the drums change between half time and full time but the tempo stays, `Tempo` may change
   between half and double at most once in a song.
2. **Predicted beats:** at least 90% within 50 ms, after the first 8 seconds. The prediction that
   counts is the `NextBeatTime` held 200 ms before the real beat, because footsteps start that early.
   Extra predictions with no real beat near them count as misses.
3. **Silence:** no beats while nothing plays, both from the start and after music stops.
4. **Volume:** the same results for the same music at 2% and 100% volume.
5. **Block size:** the same results in blocks of 256, 800 and 4096 samples.
6. **Drop:** found within 0.5 s on a quiet-to-loud jump, and not found in steady music.
7. **Limits:** the speed and no-allocation rules above.

If a target can't be met, the test stays as it is and fails, and the handoff note says so.
