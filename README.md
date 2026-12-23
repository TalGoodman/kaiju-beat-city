# Kaiju Beat City

You are Womp, a very heavy beast with loudspeakers growing out of its back.
You wreck a neon city in time with whatever music your computer is playing.

![Womp in the city](docs/design/unity-city.jpg)

A Windows game made in Unity.

## How to play

**Survive the song. Smash everything.**

| Key | What it does |
|---|---|
| `A` / `D` or the arrow keys | Steer |
| `Space` | Smash. On the beat it is a full-power hit and your combo grows. Off the beat it is weak and the combo is lost |
| `B` | Start or end a Commercial Break |
| `Enter` | End the round |
| `R` | Play again |
| `Esc` | Pause |

Womp walks by itself. Tanks and helicopters shoot, and more of them come during
quiet parts. If you are still standing when the song ends, you win. Your rank
comes from destruction per minute, so short and long songs count the same.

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
army holds its fire, and smashing billboards scores double.

**Flashing lights:** the game has bright lights that move with the music. It
never flashes the whole screen more than 3 times a second, and **Settings** has
a **Reduce flashing** switch.

## Privacy

To follow your music, the game listens to the sound your computer is playing.
It does not use the microphone.

- The sound stays in memory for less than 3 seconds, and is then overwritten.
- It is never saved, logged or sent anywhere.
- The game makes no network connections of its own.

It leaves its own sounds out, so Womp's roars do not set Womp off.

## What you need

- 64-bit Windows 11. On older versions the game cannot leave its own sounds out
  of what it hears, so it turns its effects down and tells you why.
- A graphics card. It was built and tested on an NVIDIA RTX 4060 Laptop.

## How to build it

1. Install Unity `6000.7.1f1` with Windows Build Support.
2. Open the `KaijuBeatCity` folder as a project in Unity.
3. Choose **File > Build Profiles > Windows > Build**.

The parts below are already built and in the repo. You only need these steps to
change them.

- **Listening code** (`native/`): install [Zig](https://ziglang.org), close
  Unity, and run `native\build.ps1 -Zig <path to zig.exe>`.
- **Models and textures** (`art/`) and **songs** (`music/`): Python scripts run
  with [Blender](https://www.blender.org) 5.2.

To test the music analyzer without Unity, with the .NET SDK:

```bash
cd analyzer-tests
dotnet run -c Release
```

See [CREDITS.md](CREDITS.md) for what the game is made of.
