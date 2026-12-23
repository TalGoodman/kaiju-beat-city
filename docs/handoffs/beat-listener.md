# Handoff: Beat Listener

**Status:** every contract check passes, but only on a cloud Linux machine (.NET SDK 8.0.428). **Please run them once on the laptop:** `dotnet run -c Release --project analyzer-tests` (about 30 s, exit code 0).

## How it works
Every 10 ms of sound: `OnsetDetector` measures what is new per frequency band, `BeatTracker` searches the last 9 s for the tempo where hits line up and keeps the grid on them, `BeatJudge` settles half or double tempo and on-beat or off-beat from snare, kick and hats, and `SectionTracker` does energy, section and drop. Results depend only on samples received.

## Measured
| Check | Result |
|---|---|
| 1 Tempo at 80, 120, 160 (limit 3 BPM) | 0.4, 0.7, 1.1 BPM off at most. 70 to 174 BPM: 1.0 |
| 2 Predicted beats (limit 90% within 50 ms) | 100% in every song, 25 ms off at most. Loose playing: 40 ms |
| 3 Silence | 0 beats. Noticed after 0.40 s, sound noticed after 0.01 s |
| 4 Volume, 5 Block size | Identical results |
| 6 Drop | 24 of 24 found, 0.20 s late at most. 0 false drops in 39 minutes |
| 7 Limits | 0.06 ms average, 0.11 ms worst (up to 0.18 in other runs). 0 bytes allocated |

## Weak spots
- All test music is generated. **It has never heard a real song**, so try several in Listen mode.
- Without drums it often picks half, double or off-beat (5 of 8 test songs right). Slow waltzes can come out double (6 of 8), and so does a bare ticking hi-hat below 100 BPM. The test program prints these as information; they do not count as checks.
- The first beat comes 3.5 to 8 s after a song starts. A song change without a gap took 4 s to follow.
- Speech without music gives a false beat about 3% of the time.
- One very loud hit in quiet music can count as a drop.

## For the Lead
- Use `new MusicAnalyzer(sampleRate)`. Unity needs `.meta` files for the 7 new scripts in `Analysis/`.
- `NextBeatTime` can move by a few ms after a footstep starts (6 ms at most in the tests). Treat a change under 50 ms as the same beat. It keeps going through parts without drums.
- `Section` stays `Medium` for the first 8 s, and a section returns no sooner than 8 s after it ended.
- After a gap in the music, the beat carries on for up to 4 s of silence and is then searched for again.
- Speed was measured on .NET 8. Unity's Mono is slower, so check the Profiler once.
