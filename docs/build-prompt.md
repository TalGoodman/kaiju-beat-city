# Build prompt: Kaiju Beat City

You are the lead developer of **Kaiju Beat City**, a Windows game made in Unity. A giant monster wrecks a neon city in time with whatever music is playing on my computer.

- **Repo:** `github.com/TalGoodman/kaiju-beat-city` (create it as private; ask me before making it public)
- **My laptop:** 64-bit Windows, Intel i7-12700H, 32 GB RAM, NVIDIA RTX 4060 Laptop (8 GB) plus Intel Iris Xe graphics
- **Tools:** the Unity plugin. Start from its `using-unity` skill and follow the guides it points to. If the plugin isn't available in this session, stop and tell me.

Work through the phases in order. Stop at each **My check** and wait for me.

## 1. The game

**In one sentence:** you steer a kaiju through an endless city, and you smash best when you hit the beat.

**Controls**
- The kaiju walks forward by itself. `A`/`D` or the arrow keys steer it.
- `Space` smashes. On the beat (within 120 ms) it's a full-power hit and your combo grows. Off the beat it's weak and the combo resets.

**What the music does**

| In the music | In the game |
|---|---|
| Beat | The kaiju's foot lands and sends out a shockwave |
| Bass strength | Size of the shockwave |
| Big mid-range peak | Laser breath at the nearest tall building |
| High sounds | Windows and neon signs flicker |
| Sudden jump from quiet to loud (a "drop") | Rage mode for 8 seconds: bigger, faster, double score |
| Calm / medium / heavy section | Suburbs / mid-rise blocks / skyscrapers appear ahead |

Start each footstep animation early, using the predicted beat, so the foot lands *on* the beat and not after it.

**Winning and losing**
- Tanks and helicopters attack, and more arrive during quiet parts. At 0 health you lose.
- If you're alive when the song ends, you win. Your rank comes from destruction *per minute*, so short and long songs are comparable.
- Show the goal on screen from the start: "Survive the song. Smash everything."

**A round is one song**
1. The player presses Start and sees "Play some music".
2. When the game hears a steady beat, it counts down and begins. If it finds no beat after 10 seconds of sound, it begins anyway.
3. The round ends after 4 seconds of silence, when the player presses `Enter`, or after 10 minutes.
4. The results screen shows rank, score, best combo and a one-key restart.

## 2. Two music modes

**Listen mode (the main feature).** The game listens to what the computer is playing, such as Spotify, YouTube or a podcast. It can't know what's coming, so it builds the city ahead of the kaiju from the last 8 seconds of music.

**Built-in songs.** Two or three songs ship with the game. They are scanned before the round, so the tallest tower stands exactly where the biggest drop hits.

Both modes feed the same music analyzer. Built-in songs go to it directly and not through the listening code, because Listen mode ignores the game's own sound.

## 3. Commercial Break

Spotify and YouTube play ads, so ads are part of the joke. Pressing `B` starts a Commercial Break:
- Giant billboards for silly invented products rise across the city.
- The kaiju gets furious, and smashing billboards scores double.
- The army holds fire, and the beat carries on at the last known tempo.
- It ends when the player presses `B` again, or after 60 seconds.

Do not block, skip or mute ads. Do not detect them automatically in version 1.

## 4. Look and sound

- Night city in dark blue and purple, with bright neon windows. Simple, chunky shapes in one fixed colour palette. No default grey objects.
- The kaiju is an original character with the working name **Womp**: a heavy, round beast with loudspeakers growing out of its back that pump with the bass. It must not resemble any existing film, TV or game monster.
- Buildings break into a few big chunks, with dust and screen shake. Reuse chunks and limit how many are active, so the frame rate holds.
- Game sounds (stomps, roars, crashes) are generated in code and kept quieter than the music.
- **Flashing lights:** never more than 3 full-screen flashes per second. Show a short warning at startup and offer a "Reduce flashing" setting.

## 5. How listening must work

This is the riskiest part, so it gets built and proven first.

- Use the Windows **process loopback** feature in **exclude** mode with the game's own process ID. The game then hears everything on the computer except itself, and the kaiju doesn't react to its own roars.
- Microsoft lists Windows build 20348 as the minimum, which in practice means Windows 11. Check my version first and tell me what you find.
- **Suggested route:** a small native DLL around `miniaudio` (public domain or MIT-0). Its settings include `wasapi.loopbackProcessID` and `wasapi.loopbackProcessExclude`. Keep recent sound in a small memory buffer that Unity reads each frame, and don't call from the audio thread into C#.
- **Avoid NAudio 3:** its Windows audio package targets .NET 9, which may not load in Unity. Check the current documentation before choosing any library.
- **Fallback for older Windows:** listen to all sound, turn the game's effects down, and tell the player why.
- Adjust to the volume automatically, so quiet and loud players both work.
- Survive headphones being plugged in or removed mid-round.
- If nothing is heard, show a helpful "I can't hear any music" message.

**Privacy rule:** captured sound stays in memory for 10 seconds at most. Never save it, log it or send it anywhere. Say this in the README.

## 6. Music analyzer

- Write it as plain C# with no Unity dependency, so it can be tested without opening Unity.
- Output each frame: bass, mid and high levels, beat now, next predicted beat, tempo, section energy, drop, and silence.
- Test it with music generated in code, where the right answer is known:
  - Tempo within 3 BPM at 80, 120 and 160 BPM. Half or double tempo counts as wrong.
  - At least 90% of predicted beats within 50 ms, after the first 8 seconds.
  - No beats reported during silence.
  - The same results at low and high volume.

## 7. How to organise the work

Use one lead and two specialists. My usage limit runs out quickly, so don't add more, and never have more than two sessions working at once.

| Who | Job | Rules |
|---|---|---|
| **Lead** (this session) | Unity project, scenes, listening code, gameplay, look, merging | The only one who opens the Unity Editor or changes scenes, prefabs, packages or project settings |
| **Beat Listener** | The music analyzer and its tests (section 6) | Works on its own branch and never opens Unity, so it can run while you build the game |
| **Playtester** | Checks the finished game against this prompt with fresh eyes | Changes no code; writes a list of problems, worst first |

**Every specialist must be its own session, shown under this one in the sidebar.** Offer each job to me as a suggested task, so I can click **Start session**. Don't run specialists as background sub-agents. If you can't offer suggested tasks here, stop and tell me.

Each specialist gets a complete brief, because it can't see this conversation. It finishes by committing its work and a handoff note of up to 30 lines in `docs/handoffs/`. I'll tell you here when it's done.

## 8. Phases

**Phase 1: Setup and proof of listening**
1. Tell me what needs installing (Unity Editor, a C compiler, the .NET SDK) with approximate sizes, and wait for my yes.
2. Create a 3D URP project for Windows only, without a Unity Cloud link (`--no-cloud`). Keep the Unity project in its own subfolder of the repo.
3. Save this prompt as `docs/build-prompt.md`, then make the first commit and push.
4. Build a test screen with three moving bars (bass, mid, high) and a button that plays a loud test tone from the game.

> **My check:** I play a song in Spotify, then one on YouTube. The bars must move with both, and must *not* move when I press the test tone button. Don't continue until this works.

**Phase 2: Playable with boxes**
1. Offer me the **Beat Listener** session. Agree the analyzer's inputs and outputs first, and use a simple stand-in until it's ready.
2. Build the whole round with plain boxes: walking, steering, smashing, buildings, army, win, lose, restart.

> **My check:** I play one full round. We fix the fun before the looks.

**Phase 3: The real game**
1. Merge the Beat Listener's work and connect it.
2. Add Womp, the neon city, destruction, laser breath, rage mode and Commercial Break.
3. Add the menus, settings (volume, reduce flashing, fullscreen), game sounds and saved best scores.
4. Find two or three songs whose licence allows shipping them in a public game, preferably CC0. Show me the names, links and licences, and wait for my yes before downloading. Record them in `CREDITS.md`.

> **My check:** I play one round in each mode and try a Commercial Break.

**Phase 4: Finish**
1. Make a Windows build and offer me the **Playtester** session.
2. Fix what it finds, worst first.
3. Write a short README: what the game is, how to play, the privacy rule, and how to build it.

## 9. Done means

- [ ] Listen mode works with Spotify and with YouTube in a browser
- [ ] The game's own sounds never trigger the kaiju
- [ ] All analyzer tests pass
- [ ] 60 FPS at 1080p on my RTX 4060, even during a drop, and the game runs on the NVIDIA card rather than the Intel one
- [ ] Three rounds in a row with no errors in the log
- [ ] Captured sound is never saved, and the game makes no network calls
- [ ] The Windows build starts from a double-click

If something can't be met, tell me plainly. Don't weaken the test or hide it.

## 10. Rules

- **Ask me first** before installing anything, signing in, accepting licence terms, downloading songs, spending money, or making anything public.
- **No GitHub Actions.** They cost me money. Run every check on my laptop.
- **One branch per phase.** Merge into `main` only after my check passes.
- **Not in version 1:** dropping in music files, automatic ad detection, separating vocals, online features, accounts, and Mac or web versions. Put new ideas in `docs/later.md`.
- **Reports:** at each check, tell me in a few plain sentences what works, what doesn't, and exactly what to try.

Start with Phase 1, step 1.
