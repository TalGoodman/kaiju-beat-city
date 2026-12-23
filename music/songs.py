"""The game's own songs, composed for it and made entirely in code.

Run with Blender, which brings numpy and an audio writer:
    blender --background --factory-startup --python music/songs.py -- <output folder> [song ...]
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from synth import *  # noqa: E402,F403


def moon_tea():
    """104 BPM. A late drive with the windows down: dreamy chords, then a big singing chorus."""
    s = Song("Moon Tea", 104, 64, tail=3.5)
    chords = [("A3 C4 E4", "A1"), ("A3 C4 F4", "F1"), ("G3 C4 E4", "C2"), ("G3 B3 D4", "G1"),
              ("A3 C4 E4", "A1"), ("A3 C4 F4", "F1"), ("A3 D4 F4", "D2"), ("G#3 B3 E4", "E2")]
    theme = ("A4:4 C5:4 E5:6 D5:2  C5:8 A4:4 C5:4  G5:6 E5:2 D5:4 C5:4  D5:10 B4:2 C5:2 D5:2 "
             "E5:4 C5:4 E5:4 G5:4  A5:8 G5:4 F5:4  F5:6 E5:2 D5:4 F5:4  E5:8 G#4:4 B4:4")
    harmony = ("r:4 E4:4 A4:8  A4:8 F4:8  E4:8 G4:8  B4:8 G4:8 "
               "C5:8 A4:8  C5:8 A4:8  A4:8 F4:4 A4:4  B4:8 E4:8")
    dream = ("E5:8 C5:8  A4:12 r:4  G4:6 E5:10  D5:12 r:4  E5:8 A5:8  C5:12 r:4  F5:8 D5:8  B4:12 r:4")

    def tones(bar, up):
        names, root = chords[bar % 8]
        return [pitch(x) + up for x in names.split()], pitch(root) + up

    def harmonies(first, bars, up=0, bass="eights", chord=None, arp=None, pads=0.0):
        for bar in range(first, first + bars):
            notes, root = tones(bar - first, up)
            if pads:
                s.add("pad", bar, 0, pad(notes + [notes[0] + 12], s.seconds(16)), pads)
            if bass == "eights":
                for i in range(8):
                    s.add("bass", bar, i * 2, pulse_bass(root + (12 if i % 4 == 3 else 0), s.seconds(1.7)), 1.0 if i % 2 == 0 else 0.85)
            elif bass == "gallop":
                for i in range(16):
                    if i % 4 != 0:
                        s.add("bass", bar, i, pulse_bass(root + (12 if i % 8 in (3, 6) else 0), s.seconds(0.9), 2100.0), 0.95 if i % 2 == 0 else 0.75)
                s.add("bass", bar, 0, pulse_bass(root, s.seconds(0.9), 2100.0))
            elif bass == "long":
                s.add("bass", bar, 0, sub(root if root >= 31 else root + 12, s.seconds(15)), 0.8)
            if chord:
                for step, long in chord:
                    s.add("chords", bar, step, wall(notes + [notes[1] + 12], s.seconds(long)))
            if arp:
                ladder = notes + [n + 12 for n in notes] + [notes[0] + 24]
                for i, k in enumerate((0, 2, 4, 3, 5, 4, 2, 3, 1, 3, 5, 4, 6, 5, 3, 2)):
                    s.add("arp", bar, i, pluck(ladder[k], s.seconds(1), arp(bar + i / 16)), 0.9 if i % 4 == 0 else 0.65, 0.35 if i % 2 else -0.35)

    def drums(first, bars, kicks, snares, hats, open_hats="", loud=1.0):
        s.hits("kick", first, kicks, kick(46), loud, bars=bars)
        if snares:
            s.hits("snare", first, snares, snare(175, 0.4), loud, bars=bars)
        s.hits("hats", first, hats, hat(0.045), loud, 0.15, bars=bars)
        if open_hats:
            s.hits("hats", first, open_hats, hat(0.22), loud * 0.8, -0.1, bars=bars)

    def fill(bar, notes=("D3", "B2", "G2", "E2")):
        for i, note in enumerate(notes):
            s.add("toms", bar, 8 + i * 2, tom(note), 1, 0.5 - i * 0.33)
            s.add("toms", bar, 9 + i * 2, tom(note), 0.6, 0.5 - i * 0.33)

    # Intro: the beat is there from the first moment, so the game can find it.
    harmonies(0, 4, bass="", arp=lambda at: 500 + 700 * at, pads=0.8)
    drums(0, 4, "x...x...x...x...", "", "..x...x...x...x.", loud=0.8)
    # Verse
    s.add("fx", 4, 0, crash(), 0.7)
    harmonies(4, 8, arp=lambda at: 2400, pads=0.6)
    drums(4, 8, "X...x...X.x.x...", "....X.......X...", "x.o.x.o.x.o.x.oo")
    fill(11)
    # Theme
    s.add("fx", 12, 0, crash(), 0.9)
    harmonies(12, 8, arp=lambda at: 3000, pads=0.7)
    drums(12, 8, "X...x...X.x.x...", "....X.......X...", "x.o.x.o.x.o.x.oo", "..............x.")
    s.line("lead", 12, theme, lead, 0.85, slide=True, short=0.96)
    # Break: moonlight and bells
    s.add("fx", 20, 0, boom(), 0.7)
    harmonies(20, 8, bass="long", pads=1.0)
    s.line("bell", 20, dream, bell)
    s.hits("rim", 20, "x...o...x...o.o.", rim(), 0.8, 0.3, bars=6)
    s.hits("hats", 20, "o.o.o.o.o.o.o.o.", hat(0.04), 0.7, bars=6)
    s.hits("kick", 24, "o...o...o...o...", kick(46), 0.7, bars=2)
    s.hits("kick", 26, "x...x...x...x...x.x.x.x.x.......", kick(46), 0.8)
    s.hits("snare", 26, "o...o...o...o...o.o.o.x.xxxx....", snare(175, 0.3), 0.9)
    s.add("fx", 24, 0, riser(s.seconds(60)), 0.9)
    s.quiet(27, 12, 28)
    # Chorus
    for first, up in ((28, 0), (36, 0), (52, 2)):
        s.add("fx", first, 0, crash(), 1.0)
        s.add("fx", first, 0, boom(), 0.9)
        harmonies(first, 8, up, "gallop", ((0, 5), (6, 5), (12, 3.6)), lambda at: 4200, 0.5)
        drums(first, 8, "X...X...X...X...", "....X.......X...", "xoxoxoxoxoxoxoxo", "..x...x...x...x.")
        s.hits("clap", first, "....x.......x...", clap(), bars=8)
        s.line("lead", first, theme, lead, 1.0, up, True, 0.96)
        s.line("lead", first, theme, lead, 0.4, up + 12, True, 0.96)
        s.line("second", first, harmony, lead, 0.8, up, short=0.96, pan=-0.3)
        fill(first + 7)
        s.add("fx", first + 4, 0, crash(), 0.5)
    # Bridge: breathe before the last chorus, one tone higher
    s.add("fx", 44, 0, crash(), 0.6)
    harmonies(44, 8, bass="eights", arp=lambda at: 900 + 420 * (at - 44), pads=0.9)
    s.hits("kick", 44, "x...o...x...o...", kick(46), 0.7, bars=6)
    s.hits("hats", 44, "..x...x...x...x.", hat(0.05), 0.8, bars=6)
    s.line("bell", 44, dream, bell, 0.8)
    s.hits("kick", 50, "x...x...x...x...x.x.x.x.x.......", kick(46), 0.8)
    s.hits("snare", 50, "o...o...o...o...o.o.o.x.xxxx....", snare(175, 0.3), 0.9)
    s.add("fx", 48, 0, riser(s.seconds(60)), 0.9)
    s.quiet(51, 12, 52)
    # Goodbye
    s.add("fx", 60, 0, crash(), 0.8)
    harmonies(60, 4, 2, "eights", arp=lambda at: 3000 - 550 * (at - 60), pads=0.9)
    drums(60, 4, "X...x...X...x...", "....x.......x...", "x.o.x.o.x.o.x.o.", loud=0.8)
    s.add("pad", 64, 0, pad([pitch(x) + 2 for x in ("A2", "E3", "A3", "C4", "E4")], 2.6), 1.0)
    s.add("bell", 64, 0, bell("B5", 2.4), 0.8)
    s.add("kick", 64, 0, kick(46), 0.9)

    for bar, level, over in ((0, -2, 0), (4, -2.5, 0), (12, -1, 0), (20, -4, 0), (26, -10, 2), (28, 0, 0), (44, -4, 0), (50, -10, 2), (52, 0, 0), (60, -3, 0)):
        s.scene(bar, level, over)
    return s, s.mix(
        dict(kick=-18.5, snare=-20, clap=-26, hats=-28, toms=-24, rim=-35, fx=-25, bass=-18, pad=-25, chords=-20.5, arp=-25, lead=-18, second=-25, bell=-21),
        dict(bass=0.55, pad=0.7, chords=0.65, arp=0.35, second=0.4, lead=0.15),
        dict(snare=0.35, clap=0.3, toms=0.3, rim=0.4, fx=0.3, pad=0.35, chords=0.2, arp=0.3, lead=0.3, second=0.4, bell=0.6),
        dict(lead=0.4, arp=0.5, bell=0.5), 2.3, -12)


def traffic_jam_disco():
    """124 BPM. Everyone is stuck, so everyone dances. The hook is played on car horns."""
    s = Song("Traffic Jam Disco", 124, 72, tail=2.0, swing=0.14)
    chords = [("F3 A3 C4 E4", "D2"), ("F3 A3 Bb3 D4", "Bb1"), ("F3 Bb3 D4 A4", "G1"), ("G3 C#4 E4 A4", "A1")]
    violins = ("A5:6 G5:2 F5:4 E5:4  D5:6 F5:2 A5:8  Bb5:6 A5:2 G5:4 F5:4  E5:8 C#5:4 E5:4 "
               "F5:6 E5:2 D5:4 E5:4  F5:6 A5:2 D6:8  C6:4 Bb5:4 A5:4 G5:4  A5:6 G5:2 E5:4 C#5:4")

    def section(first, bars, bright=3000.0, stabs=True, bass=True, soft=False):
        for bar in range(first, first + bars):
            names, root = chords[(bar - first) % 4]
            names, root = names.split(), pitch(root)
            if stabs:
                size = bright(bar) if callable(bright) else bright
                for step, long in ((0, 2), (3, 2), (6, 3), (10, 2), (13, 2)):
                    s.add("stabs", bar, step, stab(names, s.seconds(long), size), 1.0 if step in (0, 6) else 0.8)
            if soft:
                s.add("keys", bar, 0, keys(names, s.seconds(9)))
                s.add("keys", bar, 10, keys(names, s.seconds(5)), 0.7)
            if bass:
                line = ((0, 0, 1.6), (2, 12, 1.2), (4, 0, 1.6), (6, 12, 1.2), (7, 12, 0.8), (8, 0, 1.6), (10, 12, 1.2), (11, 7, 0.8), (12, 0, 1.6), (14, 12, 1.0), (15, 9 if root == pitch("Bb1") else 10, 0.8))
                for step, up, long in line:
                    s.add("bass", bar, step, disco_bass(root + up, s.seconds(long)), 1.0 if step % 4 == 0 else 0.85)

    def horns(first, bars, gain=1.0, bus="horns"):
        """Beep beep, beeeep. And someone further down the street answers."""
        for bar in range(first, first + bars):
            notes = ("E4", "G4") if (bar - first) % 4 == 3 else ("F4", "A4")
            if (bar - first) % 2 == 0:
                for step, long in ((0, 1.6), (3, 1.6), (6, 4.5)):
                    s.add(bus, bar, step, honk(notes, s.seconds(long)), gain)
            else:
                up = ("D5", "F5") if (bar - first) % 4 == 1 else ("A4", "C#5")
                for step, long in ((2, 1.4), (4, 1.4), (7, 1.4), (10, 3.6)):
                    s.add(bus, bar, step, honk(up if step == 10 else notes, s.seconds(long)), gain * 0.8, 0.45)

    def drums(first, bars, snap=True, open_hat=True, busy=False, loud=1.0):
        s.hits("kick", first, "X...X...X...X...", kick(50, 0.36), loud, bars=bars)
        s.hits("hats", first, "x.oxx.oxx.oxx.ox" if busy else "x..ox..ox..ox..o", hat(0.04), loud, 0.2, bars=bars)
        if open_hat:
            s.hits("hats", first, "..X...X...X...X.", hat(0.17), loud, -0.1, bars=bars)
        if snap:
            s.hits("clap", first, "....X.......X...", clap(), loud, bars=bars)
            s.hits("snare", first, "....x.......x..o", snare(210, 0.22), loud, bars=bars)
        if busy:
            s.hits("shaker", first, "xoxoxoxoxoxoxoxo", shaker(), loud, -0.4, bars=bars)
            s.hits("cowbell", first, "x..x..x...x.x...", cowbell(), 0.9, 0.35, bars=bars)

    # Intro
    drums(0, 4, snap=False, open_hat=False, loud=0.85)
    section(0, 4, lambda bar: 500 + 350 * bar, bass=False)
    s.add("fx", 2, 0, riser(s.seconds(32)), 0.5)
    # Verse
    s.add("fx", 4, 0, crash(), 0.8)
    drums(4, 8)
    section(4, 8, 1900)
    horns(8, 4, 0.5, "far")
    # Violins
    s.add("fx", 12, 0, crash(), 0.9)
    drums(12, 8)
    section(12, 8, 2600)
    s.line("strings", 12, violins, strings, short=1.0)
    # Break: the engine is off
    s.add("fx", 20, 0, boom(), 0.6)
    section(20, 8, stabs=False, bass=False, soft=True)
    s.hits("rim", 20, "x...x...x...x.o.", rim(), 0.8, 0.2, bars=6)
    s.hits("shaker", 20, "xoxoxoxoxoxoxoxo", shaker(), 0.6, bars=8)
    horns(20, 4, 0.6, "far")
    s.hits("kick", 24, "x...x...x...x...", kick(50, 0.36), 0.6, bars=2)
    s.hits("kick", 26, "x...x...x...x...x.x.x.x.x.......", kick(50, 0.36), 0.8)
    s.hits("clap", 24, "....o.......o...", clap(), 0.8, bars=2)
    s.hits("clap", 26, "..o...o...o...o.o.o.o.o.xxxx....", clap(), 0.9)
    s.add("fx", 24, 0, riser(s.seconds(60)), 0.9)
    s.quiet(27, 12, 28)
    for i, step in enumerate((12, 14)):
        s.add("horns", 27, step, honk(("F4", "A4"), s.seconds(1.3)), 0.8)
    # First jam
    for first, full in ((28, False), (36, True), (52, True), (60, True)):
        s.add("fx", first, 0, crash(), 1.0)
        s.add("fx", first, 0, boom(), 0.8)
        drums(first, 8, busy=True)
        section(first, 8, 4600)
        horns(first, 8)
        if full:
            s.line("strings", first, violins, strings, 1.0 if first > 50 else 0.7)
        if first == 60:
            s.line("strings", first, violins, strings, 0.5, up=12)
        s.hits("snare", first + 7, "............xxXX", snare(210, 0.22), 0.8)
        s.add("fx", first + 4, 0, crash(), 0.5)
    # A quiet side street
    s.add("fx", 44, 0, boom(), 0.6)
    section(44, 8, stabs=False, bass=True, soft=True)
    s.hits("shaker", 44, "xoxoxoxoxoxoxoxo", shaker(), 0.7, bars=8)
    s.hits("rim", 44, "x...x...x...x.o.", rim(), 0.8, 0.2, bars=6)
    s.hits("kick", 48, "x...x...x...x...", kick(50, 0.36), 0.6, bars=2)
    s.hits("kick", 50, "x...x...x...x...x.x.x.x.x.......", kick(50, 0.36), 0.8)
    s.hits("clap", 50, "..o...o...o...o.o.o.o.o.xxxx....", clap(), 0.9)
    s.add("fx", 48, 0, riser(s.seconds(60)), 0.9)
    s.quiet(51, 12, 52)
    for step in (12, 14):
        s.add("horns", 51, step, honk(("F4", "A4"), s.seconds(1.3)), 0.8)
    # The light turns green
    s.add("fx", 68, 0, crash(), 0.8)
    drums(68, 4, snap=False, loud=0.85)
    section(68, 4, lambda bar: 2200 - 450 * (bar - 68))
    s.add("horns", 72, 0, honk(("F4", "A4"), 0.12), 0.8)
    s.add("horns", 72, 2, honk(("F4", "A4"), 0.5), 0.8)
    s.add("kick", 72, 0, kick(50, 0.36), 0.9)

    for bar, level, over in ((0, -3, 0), (4, -3.5, 0), (12, -2, 0), (20, -6, 0), (26, -10, 2), (28, 0, 0), (44, -6, 0), (50, -10, 2), (52, 0, 0), (68, -4, 0)):
        s.scene(bar, level, over)
    return s, s.mix(
        dict(kick=-18, snare=-24, clap=-23, hats=-27, shaker=-32, cowbell=-30, rim=-35, fx=-26, bass=-17.5, stabs=-20.5, keys=-20, strings=-21, horns=-19.5, far=-28),
        dict(bass=0.5, stabs=0.6, keys=0.3, strings=0.45, horns=0.2, far=0.3),
        dict(snare=0.15, clap=0.25, cowbell=0.2, rim=0.3, fx=0.3, stabs=0.18, keys=0.3, strings=0.4, horns=0.18, far=1.4),
        dict(stabs=0.18, far=0.6, keys=0.3), 1.6, -11.5)


def big_womp():
    """140 BPM. The kaiju's own song: dark plucks, long climbs, and a bass that chews."""
    s = Song("Big Womp", 140, 80, tail=2.5)
    chords = [("F3 Ab3 C4", "F1"), ("F3 Ab3 Db4", "Db2"), ("Eb3 Ab3 C4", "Ab1"), ("Eb3 G3 Bb3", "Eb2")]
    turns = {"F1": "F4 C5 Ab4 C5 G4 C5 F4 C5", "Db2": "F4 Db5 Ab4 Db5 C5 Db5 F4 Db5", "Ab1": "Eb4 C5 Ab4 C5 Bb4 C5 Eb4 C5", "Eb2": "Eb4 Bb4 G4 Bb4 F4 Bb4 G4 Bb4"}
    dream = "C5:6 Db5:2 C5:4 Ab4:4  F4:12 r:4  Eb5:6 C5:2 Ab4:4 Bb4:4  G4:12 r:4  C5:6 Db5:2 C5:4 F5:4  Ab5:12 r:4  G5:6 F5:2 Eb5:4 C5:4  Bb4:8 G4:8"
    # Start, length in sixteenths, note, turns per beat, voice
    riff = [
        [(0, 6, "F1", 2, "wob"), (6, 2, "F2", 2, "yoi"), (10, 3, "F1", 3, "wob"), (13, 3, "Ab1", 3, "wob")],
        [(0, 4, "F1", 1, "wob"), (4, 4, "F1", 4, "wob"), (10, 2, "Gb1", 2, "growl"), (12, 4, "F1", 2, "growl")],
        [(0, 6, "F1", 2, "wob"), (6, 2, "F2", 2, "yoi"), (10, 3, "C2", 3, "wob"), (13, 3, "Bb1", 3, "wob")],
        [(0, 3, "F1", 1.33, "growl"), (3, 3, "F1", 1.33, "yoi"), (6, 2, "F1", 2, "growl"), (10, 6, "Db2", 4, "wob")],
    ]
    second = [
        [(0, 3, "F1", 1.33, "yoi"), (3, 3, "F1", 1.33, "growl"), (6, 2, "Ab1", 2, "yoi"), (8, 4, "F1", 4, "wob"), (12, 4, "F1", 2, "growl")],
        [(0, 6, "F1", 2, "wob"), (6, 2, "Gb1", 2, "yoi"), (8, 4, "F1", 3, "wob"), (12, 2, "Eb2", 2, "yoi"), (14, 2, "F2", 2, "yoi")],
        [(0, 3, "F1", 1.33, "yoi"), (3, 3, "F1", 1.33, "growl"), (6, 2, "C2", 2, "yoi"), (8, 4, "Bb1", 4, "wob"), (12, 4, "Ab1", 2, "growl")],
        [(0, 4, "Db2", 3, "wob"), (4, 4, "Db2", 4, "wob"), (8, 4, "C2", 3, "growl"), (12, 4, "C2", 6, "wob")],
    ]

    def plucks(first, bars, bright, gain=1.0, up=0):
        for bar in range(first, first + bars):
            names, root = chords[(bar - first) % 4]
            for i, note in enumerate(turns[root].split()):
                s.add("plucks", bar, i * 2, pluck(pitch(note) + up, s.seconds(2), bright(bar + i / 8)), gain * (1 if i % 2 == 0 else 0.7), -0.3 if i % 2 else 0.3)

    def dark(first, bars, gain=1.0, bass=True):
        for bar in range(first, first + bars):
            names, root = chords[(bar - first) % 4]
            s.add("pad", bar, 0, pad(names.split(), s.seconds(16), 800.0), gain)
            if bass:
                s.add("sub", bar, 0, sub(root, s.seconds(15)), 0.7 * gain)

    def drop(first, lines, bars, stomp):
        for bar in range(first, first + bars):
            for step, long, note, speed, voice in lines[(bar - first) % 4]:
                s.add("womp", bar, step, womp(note, s.seconds(long) * 0.97, speed / s.beat, voice))
                s.add("sub", bar, step, sub(note, s.seconds(long) * 0.95), 1.0)
        s.hits("kick", first, stomp, kick(47, 0.4), bars=bars)
        s.hits("hats", first, "x.o.x.o.x.o.x.oo", hat(0.045), 1.0, 0.15, bars=bars)
        s.hits("hats", first, "..x...x...x...x.", hat(0.16), 0.7, -0.15, bars=bars)

    def climb(first, bars):
        """The drums run faster and faster, and then nothing."""
        s.add("fx", first, 0, riser(s.seconds(bars * 16 - 4)), 1.0)
        s.hits("snare", first, "x...x...x...x...", snare(200, 0.25), 0.6, bars=bars - 2)
        s.hits("kick", first, "x...x...x...x...", kick(47, 0.4), 0.8, bars=bars - 1)
        s.hits("snare", first + bars - 2, "x.x.x.x.x.x.x.x.xxxxxxxxXXXX....", snare(200, 0.25), 0.75)
        s.quiet(first + bars - 1, 12, first + bars)
        s.add("womp", first + bars - 1, 12, womp("F2", s.seconds(3.6), 1 / s.beat, "yoi"), 0.8)

    # Something is walking towards the city
    plucks(0, 8, lambda at: 500 + 260 * at)
    dark(0, 8, 0.8, bass=False)
    s.hits("kick", 0, "X...x...x...x...", kick(47, 0.4), 0.8, bars=8)
    s.hits("hats", 4, "..x...x...x...x.", hat(0.05), 0.8, bars=4)
    for bar in (0, 4):
        s.add("fx", bar, 0, boom(), 0.8)
    # It is closer
    s.add("fx", 8, 0, crash(), 0.8)
    plucks(8, 8, lambda at: 2800)
    dark(8, 8)
    s.hits("kick", 8, "X...x...x...x.x.", kick(47, 0.4), 0.95, bars=8)
    s.hits("snare", 8, "........X.......", snare(180, 0.4), bars=8)
    s.hits("hats", 8, "x.o.x.o.x.o.x.oo", hat(0.045), 0.9, bars=8)
    # Look up
    plucks(16, 8, lambda at: 900 + 420 * (at - 16), 0.9)
    dark(16, 8, 1.0, bass=False)
    s.hits("rim", 16, "x...x...x...x...", rim(), 0.8, 0.2, bars=2)
    climb(18, 6)
    # First drop: half as many snares, twice as heavy
    for first in (24, 32):
        s.add("fx", first, 0, crash(), 1.0)
        s.add("fx", first, 0, boom(), 1.0)
        drop(first, riff, 8, "X...x...o.x.x...")
        s.hits("snare", first, "........X.......", snare(180, 0.42), bars=8)
        s.hits("clap", first, "........X.......", clap(), bars=8)
        for bar in range(first + 1, first + 8, 2):
            s.add("screech", bar, 8, screech("F5" if bar % 4 == 1 else "Ab5", s.seconds(1.8)), 0.8, 0.3)
    plucks(32, 8, lambda at: 3200, 0.6, 12)
    # Dust settles
    s.add("fx", 40, 0, boom(), 0.9)
    dark(40, 12)
    s.line("bell", 40, dream, bell)
    s.hits("rim", 40, "x...x...x...x.o.", rim(), 0.8, 0.3, bars=6)
    s.hits("hats", 42, "o.o.o.o.o.o.o.o.", hat(0.04), 0.7, bars=4)
    plucks(44, 8, lambda at: 700 + 380 * (at - 44), 0.9)
    climb(46, 6)
    # Second drop: a kick on every beat
    for first in (52, 60, 68):
        s.add("fx", first, 0, crash(), 1.0)
        s.add("fx", first, 0, boom(), 1.0)
        drop(first, riff if first == 60 else second, 8, "X...X...X...X...")
        s.hits("snare", first, "....X.......X...", snare(180, 0.36), bars=8)
        s.hits("clap", first, "....X.......X...", clap(), bars=8)
        plucks(first, 8, lambda at: 3600, 0.7, 12)
        for bar in range(first, first + 8):
            s.add("chords", bar, 0, wall(chords[bar % 4][0].split(), s.seconds(3), 5200.0), 0.8)
            s.add("chords", bar, 6, wall(chords[bar % 4][0].split(), s.seconds(3), 5200.0), 0.6)
        s.hits("snare", first + 7, "............xxXX", snare(180, 0.25), 0.8)
        for bar in range(first + 3, first + 8, 4):
            s.add("screech", bar, 14, screech("C6", s.seconds(1.8)), 0.8, -0.3)
    # It walks away
    s.add("fx", 76, 0, crash(), 0.9)
    s.add("fx", 76, 0, boom(), 0.9)
    plucks(76, 4, lambda at: 2600 - 500 * (at - 76))
    dark(76, 4)
    s.hits("kick", 76, "X...x...x...x...", kick(47, 0.4), 0.85, bars=4)
    s.add("womp", 80, 0, womp("F1", 1.3, 1.6, "wob"), 0.8)
    s.add("sub", 80, 0, sub("F1", 1.3))
    s.add("kick", 80, 0, kick(47, 0.4), 1.0)

    for bar, level, over in ((0, -4, 0), (8, -3, 0), (16, -6, 0), (22, -12, 2), (24, 0, 0), (40, -5, 0), (50, -12, 2), (52, 0, 0), (76, -3, 0)):
        s.scene(bar, level, over)
    return s, s.mix(
        dict(kick=-18, snare=-20.5, clap=-26, hats=-28, rim=-35, fx=-24.5, sub=-20, womp=-16.5, screech=-26, chords=-24, pad=-25, plucks=-24, bell=-21),
        dict(sub=0.6, womp=0.5, pad=0.6, plucks=0.35, chords=0.6),
        dict(snare=0.22, clap=0.3, rim=0.5, fx=0.35, womp=0.04, screech=0.4, chords=0.2, pad=0.4, plucks=0.35, bell=0.7),
        dict(plucks=0.5, bell=0.5, screech=0.4), 2.4, -11)


SONGS = {"MoonTea": moon_tea, "TrafficJamDisco": traffic_jam_disco, "BigWomp": big_womp}


def picture(path, sound):
    """A spectrogram, to check the song by eye: time across, pitch up, 30 Hz to 18 kHz."""
    import struct
    import zlib
    wide, tall, size = 1500, 420, 4096
    mono = np.concatenate([sound.mean(axis=0), np.zeros(size)])
    starts = np.linspace(0, len(mono) - size - 1, wide).astype(int)
    level = np.abs(np.fft.rfft(np.stack([mono[a:a + size] for a in starts]) * np.hanning(size), axis=1))
    rows = np.geomspace(18000, 30, tall) / (RATE / size)
    lower = np.floor(rows).astype(int)
    shown = level[:, lower] * (1 - rows % 1) + level[:, lower + 1] * (rows % 1)
    v = np.clip((20 * np.log10(shown * np.sqrt(np.maximum(rows, 1)) + 1e-9) - 5) / 75, 0, 1).T
    rgb = np.stack([np.clip(v * 2.2 - 0.5, 0, 1), np.clip(v * 2.2 - 1.1, 0, 1), np.clip(np.sin(v * 2.4), 0, 1)], axis=2)
    raw = b"".join(b"\0" + row.tobytes() for row in (rgb * 255).astype(np.uint8))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    with open(path, "wb") as file:
        file.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", wide, tall, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def main(folder, names):
    import aud
    os.makedirs(folder, exist_ok=True)
    for name in names or SONGS:
        song, sound = SONGS[name]()
        sound[:, -int(0.4 * RATE):] *= np.linspace(1, 0, int(0.4 * RATE))
        path = os.path.join(folder, name + ".ogg")
        aud.Sound.buffer(np.ascontiguousarray(sound.T.astype(np.float32)), RATE).write(path, RATE, 2, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 256000, 4096)
        four = loudness(sound, 16 * song.beat)
        print(f"SONG {song.title}: {sound.shape[1] / RATE:.1f} s, {song.bpm} BPM, peak {np.abs(sound).max():.2f}, {os.path.getsize(path) / 1e6:.1f} MB")
        print("  loudness of every 4 bars:", " ".join(f"{x:.0f}" for x in four))
        bands = balance(sound)
        print("  octaves 31 Hz to 16 kHz:", " ".join(f"{x - bands.max():.0f}" for x in bands), "| usual:", " ".join(f"{x:.0f}" for x in USUAL))
        if os.environ.get("SONG_PICTURES"):
            picture(os.path.join(os.environ["SONG_PICTURES"], name + ".png"), sound)


if __name__ == "__main__":
    extra = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    main(extra[0] if extra else ".", extra[1:])
