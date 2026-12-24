# Handoff: Playtester
**Tested:** build `Builds\Playtester`, commit `a50c85a`, on the user's laptop, mostly at 1080p. A small tool read the beat marks and pressed the keys; the user started the music and judged the sound.
## Problems, worst first
1. **Text breaks at random.** In 3 of 21 starts: many letters missing on Settings, score and results until the game was closed; no text at all, only empty buttons; giant scrambled letters over the title. Two of these were full-screen starts, the third showed after switching to full screen. I couldn't repeat it on purpose, and the log shows nothing. *Seen.*
2. **A round ended by itself while the song played on.** YouTube in Chrome: "You survived!" after 1:25, with a 0.7 s freeze at that moment, while Chrome played for another minute. The user was trying to connect Bluetooth headphones, which had not connected yet. *Seen once, cause unknown.* `MusicFeed` counts "no sound arriving" as silence, so 4 s of broken listening also ends a round as a win. *Read in the code.*
3. **Tempo jumps between half and double.** One Spotify song showed 75, 151, 74, 150, 72 BPM in one round, and 180 for the same part in another. The prompt counts half or double as wrong. *Seen; the song's true tempo is unknown.*
4. **Sound can stay in memory for more than 10 s.** After a freeze, `SystemAudioListener.Samples` keeps up to 2.7 s of sound, because later reads only overwrite its start. This breaks the privacy rule, and the README says the sound is overwritten. *Read in the code.*
5. **Commercial Break has no real limit.** Pressing `B` right after a break gives another full 60 s without attacks. Doing nothing for one break gave about 45,000 points and full health. If a built-in song ends during a break, the round goes on until the break ends. *Seen.*
6. **Rank and difficulty feel wrong.** A lost round showed "S", "The army got you" and "New best!"; 40 s without a key press gave a C. Nearly perfect beats (combo 123) still died 4 s before the end of Moon Tea. My tool steers but doesn't dodge. *Seen.*
7. **Game sounds can be louder than the music.** With the slider at 100%, or with a very quiet player, although Settings says "always quieter". At the default 80% with Spotify the user heard them as always quieter. *Calculated from the code.*
8. **Hard to read.** Tempo and key hints lie over Womp in small type, the time left overlaps bright signs, and buildings can hide Womp completely. On some starts the title camera passes through signs that cover the title or buttons. *Seen.*
9. **"Reduce flashing" changes little.** Parts of the screen flashing more than 3 times a second: at worst 12-14% of it with the setting off, 8-17% with it on. The whole screen never passed 1 flash a second, but no code enforces the limit of 3. *Measured from pictures; the last part read in the code.*
10. **Menu gaps.** "Play some music" never appears; without music you get "I can't hear any music", with no hint that `Esc` opens the menu. `Esc` does nothing on the title's Settings and songs pages. `Alt+Enter` on the title also starts a round. *Seen.*
11. **Older Windows:** the game and README say the effects are turned down, but nothing does that. *Read in the code.*
12. **README:** besides 4 and 11, it doesn't say how to get or start the game, or that the game also listens on the title and during built-in songs. What it says about playing is right. *Read.*
## Done means
- Spotify and YouTube: **partly met.** Both were followed, Spotify for a full 5:00 and through a song change, but see 2 and 3.
- Own sounds never trigger the kaiju: **met, as far as seen.** A YouTube round ended after 4 s of silence, at about the song's end, while a building crashed and the army fired.
- Analyzer tests: **met.** All passed on the laptop.
- 60 FPS at 1080p on NVIDIA: **met.** About 109, slowest second 98 with drops, 80 when headphones connected.
- Three rounds in a row, clean log: **met.** One listen round and all three built-in songs, no errors.
- Never saved, no network calls: **met, one doubt.** No sound files and no such code. The very first start made one connection to `crl3.digicert.com`, probably Windows checking a certificate; every later check showed none.
- Starts from a double-click: **met.** The first start took 17 s, later ones about 1 s.
**Also works:** all three songs to the end, winning, losing, pause, `R`, `Enter`, the 5-minute limit, settings and best scores after a restart, quitting by menu, `Alt+F4` and X, and connecting headphones mid-round (0.4 s gap, the round went on).
**Not checked:** headphones removed during a running round (they were only removed between rounds, and hearing came back within 1 s); whether the beat marks match the music by ear (the user couldn't tell); older Windows and other computers, because I had only this laptop.
**Idea:** a volume setting for the built-in songs.
