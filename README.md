# Kaiju Beat City

You are Womp, a very heavy beast with loudspeakers growing out of its back.
You wreck a neon city in time with whatever music your computer is playing.

![Womp in the city](docs/design/unity-city.jpg)

A Windows game made in Unity. See it on
[its website](https://kaiju-beat-city.tal-goodman.workers.dev).

## How to start it

1. Download the installer, the file ending in `Setup.exe`, from the
   [latest release](https://github.com/TalGoodman/kaiju-beat-city/releases/latest).
2. Double-click it and follow the steps. You don't need an administrator's
   password.
3. Start the game from the Start menu. The very first start takes longer than
   later ones, about 20 seconds.

**To update it,** run the installer of the newer version. Your scores stay.

**To remove it,** open Windows **Settings > Apps > Installed apps** and uninstall
Kaiju Beat City. It asks whether to keep your scores and settings.

**Don't want to install anything?** Download the zip from the same page. Unzip
the whole folder, because the game does not start from inside the zip, and
double-click `KaijuBeatCity.exe`.

**Windows will probably warn you.** It says "Windows protected your PC", because
the game is not signed with a paid certificate. If you got the file from the link
above, choose **More info**, then **Run anyway**. On a computer with Smart App
Control switched on, Windows may block the game completely, and it has no button
to allow just one program.

## How to play

**Survive the song. Smash everything.**

| Key | What it does |
|---|---|
| `A` / `D` or the arrow keys | Steer |
| `Space` | Smash. On the beat it is a full-power hit and your combo grows. Off the beat it is weak and the combo is lost |
| `B` | Start or end a Commercial Break |
| `Enter` | End the round |
| `R` | Play again |
| `Esc` | Pause, or go back one page in the menus |

Womp walks by itself. Tanks and helicopters shoot, and more of them come during
quiet parts. A long combo heals you faster. If you are still standing when the
song ends, you win and get a rank. The rank comes from destruction per minute,
so short and long songs count the same. Walking through buildings counts for
much less than smashing them.

**Two ways to play**

- **Play with my music:** start any music on your computer, in any program, and
  the city follows it. The round ends when the music stops for 4 seconds, when
  you press `Enter`, or after 5 minutes.
- **Play a built-in song:** the city already knows these, so the tallest tower
  stands exactly where the biggest drop hits.

**What the music does**

- The beat brings Womp's foot down, and strong bass makes a bigger shockwave.
- A big peak in the middle of the sound fires the laser.
- High sounds make windows and neon signs flicker.
- A drop starts 8 seconds of rage: bigger, faster and double score.
- Calm music builds suburbs ahead, and heavy music builds skyscrapers.

**Adverts in your music?** Press `B`. Billboards rise, Womp gets furious, the
army holds its fire, and smashing billboards scores double. A break lasts up to
60 seconds. The next one is ready after as long as the last one took, but at
least 10 seconds. A countdown under Womp's health shows how long is left.

**Flashing lights:** the game has bright lights that move with the music. It
never flashes the whole screen more than 3 times a second. **Settings** has a
**Reduce flashing** switch, which dims the flashes and keeps the lights in the
windows still. Falling buildings and the moving camera still change the picture.

## Feedback

Press **Send feedback** on the title screen or after a round, or open the
[feedback page](https://kaiju-beat-city.tal-goodman.workers.dev/feedback). You
don't need an account. Please don't write anything private.

## Privacy

To follow your music, the game listens to the sound your computer is playing.
It does not use the microphone.

- The sound stays in memory for less than 3 seconds, and is then wiped.
- It is never saved, logged or sent anywhere.
- It also listens on the title screen and in the menus, because the city already
  moves with your music there. It does not listen during a built-in song.
- When your music seems to stop, the game looks at the volume meters of other
  programs, to tell a pause from a fault such as a change of headphones.
- The game makes no network connections of its own. On the very first start,
  Windows itself may check a certificate online.
- **Send feedback** opens the game's website in your browser. The link contains
  the game's version and nothing else. The page says what happens to a message.

It leaves its own sounds out, so Womp's roars do not set Womp off.

## What you need

- 64-bit Windows 11. On older versions the game cannot leave its own sounds out
  of what it hears, so it plays its effects very quietly and tells you why. That
  part was tried on Windows 11 by forcing it, not on an older Windows. The
  installer only runs on Windows 11.
- A graphics card. It was built and tested on an NVIDIA RTX 4060 Laptop.
- 400 MB of free disk space. The game itself takes 300 MB.

## How to build it

1. Install Unity `6000.7.1f1` with Windows Build Support.
2. Open the `KaijuBeatCity` folder as a project in Unity.
3. Choose **File > Build Profiles > Windows > Build**, and build into
   `Builds\KaijuBeatCity`.
4. To pack the zip and the installer for players, get
   [Inno Setup](https://jrsoftware.org/isinfo.php) 7 and run
   `release\make-downloads.ps1 -InnoSetup <its folder>`.

The parts below are already built and in the repo. You only need these steps to
change them.

- **Listening code** (`native/`): install [Zig](https://ziglang.org), close
  Unity, and run `native\build.ps1 -Zig <path to zig.exe>`.
- **Letters:** choose **Kaiju Beat City > Rebuild font** in Unity.
- **Models and textures** (`art/`) and **songs** (`music/`): Python scripts run
  with [Blender](https://www.blender.org) 5.2.

To test the music analyzer without Unity, with the .NET SDK:

```bash
cd analyzer-tests
dotnet run -c Release
```

See [CREDITS.md](CREDITS.md) for what the game is made of.
