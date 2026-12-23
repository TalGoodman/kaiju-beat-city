"""A small synthesizer for the game's own music. Every sound is computed here; there are no samples."""

import functools

import numpy as np

RATE = 44100
rng = np.random.default_rng(11)

STEPS = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def pitch(note):
    """"A4" is 69, "Bb3" is 58. Numbers pass through."""
    if not isinstance(note, str):
        return note
    return STEPS[note[0]] + {"#": 1, "b": -1}.get(note[1], 0) + 12 * (int(note[-1]) + 1)


def hz(note):
    return 440.0 * 2.0 ** ((pitch(note) - 69) / 12)


def clock(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def once(maker):
    """Remembers finished sounds, because songs repeat a lot of notes."""
    known = {}

    @functools.wraps(maker)
    def wrapped(*args, **options):
        key = (repr(args), repr(sorted(options.items())))
        if key not in known:
            known[key] = maker(*args, **options)
        return known[key]
    return wrapped


# ---------------------------------------------------------------- waves

def saw(freq, n, phase=0.0):
    """A sawtooth with smoothed corners, so high notes don't whistle."""
    step = np.broadcast_to(np.asarray(freq, float) / RATE, n)
    at = (phase + np.cumsum(step)) % 1.0
    out = 2 * at - 1
    low = at < step
    t = at[low] / step[low]
    out[low] -= t + t - t * t - 1
    high = at > 1 - step
    t = (at[high] - 1) / step[high]
    out[high] -= t * t + t + t + 1
    return out


def pulse(freq, n, width=0.5, phase=0.0):
    return (saw(freq, n, phase) - saw(freq, n, phase + width)) * 0.7


def sine(freq, n, phase=0.0):
    return np.sin(2 * np.pi * (phase + np.cumsum(np.broadcast_to(np.asarray(freq, float) / RATE, n))))


def noise(n):
    return rng.uniform(-1, 1, n)


def envelope(n, attack=0.004, release=0.02, decay=0.0, sustain=1.0):
    """Up, optionally down to a held level, and out at the very end."""
    t = np.arange(n) / RATE
    out = np.minimum(1, t / attack)
    if decay:
        out = out * (sustain + (1 - sustain) * np.exp(-t * decay))
    return out * np.clip((n / RATE - t) / release, 0, 1)


# ---------------------------------------------------------------- filters

def low(cutoff, peak=0.0, order=4):
    def gain(f, t):
        r = np.maximum(f, 1) / (cutoff(t) if callable(cutoff) else cutoff)
        return 1 / np.sqrt(1 + r ** (2 * order)) + peak * np.exp(-(np.log2(r) / 0.3) ** 2)
    return gain


def high(cutoff, order=4):
    def gain(f, t):
        return 1 / np.sqrt(1 + ((cutoff(t) if callable(cutoff) else cutoff) / np.maximum(f, 1)) ** (2 * order))
    return gain


def band(middle, width=0.6):
    def gain(f, t):
        return np.exp(-(np.log2(np.maximum(f, 1) / (middle(t) if callable(middle) else middle)) / width) ** 2)
    return gain


VOWELS = {"oo": (300, 870, 2240), "oh": (450, 900, 2500), "ah": (750, 1250, 2700), "eh": (530, 1840, 2480), "ee": (290, 2250, 3000)}


def mouth(first, second, moving):
    """Two vowels and a curve from 0 to 1 between them. This is what makes a bass talk."""
    def gain(f, t):
        k = moving(t)
        out = 0.12 / (1 + (f / 5000) ** 4)
        for a, b, size in zip(VOWELS[first], VOWELS[second], (1.0, 0.8, 0.45)):
            out = out + size * np.exp(-(np.log2(np.maximum(f, 1) / (a * (b / a) ** k)) / 0.28) ** 2)
        return out + 0.7 / (1 + (f / 180) ** 6)
    return gain


def shaped(sound, *gains, size=1024):
    """Filters in short overlapping pieces, so that a filter can move while the note plays."""
    if sound.ndim == 2:
        return np.stack([shaped(side, *gains, size=size) for side in sound])
    hop, half = size // 4, size // 2
    x = np.concatenate([np.zeros(size), sound, np.zeros(2 * size)])
    pieces = np.lib.stride_tricks.sliding_window_view(x, size)[::hop]
    window = np.hanning(size + 1)[:-1] / 2
    f = np.fft.rfftfreq(2 * size, 1 / RATE)[None, :]
    blocks = np.zeros((len(pieces) + 8, hop))
    for start in range(0, len(pieces), 1500):
        part = pieces[start:start + 1500]
        wide = np.zeros((len(part), 2 * size))
        wide[:, half:half + size] = part * window
        t = np.maximum(0, ((start + np.arange(len(part))) * hop + half - size) / RATE)[:, None]
        spectrum = np.fft.rfft(wide, axis=1)
        for gain in gains:
            spectrum *= gain(f, t)
        wide = np.fft.irfft(spectrum, axis=1)
        for k in range(8):
            blocks[start + k:start + k + len(part)] += wide[:, k * hop:(k + 1) * hop]
    begin = size + half
    return blocks.ravel()[begin:begin + len(sound)]


def still(sound, *gains):
    """The same for a filter that does not move, over the whole sound at once."""
    n = sound.shape[-1]
    size = 2 ** int(np.ceil(np.log2(n + 4096)))
    f = np.fft.rfftfreq(size, 1 / RATE)
    spectrum = np.fft.rfft(sound, size, axis=-1)
    for gain in gains:
        spectrum = spectrum * gain(f, 0.0)
    return np.fft.irfft(spectrum, size, axis=-1)[..., :n]


def drive(sound, amount):
    return np.tanh(sound * amount) / np.tanh(amount)


# ---------------------------------------------------------------- drums

@once
def kick(deep=48.0, seconds=0.42, click=0.3):
    t = clock(seconds)
    body = sine(deep + 130 * np.exp(-t * 34) + 900 * np.exp(-t * 300), len(t)) * np.exp(-t * 5.5)
    top = still(noise(len(t)), high(2500)) * np.exp(-t * 420) * click
    return drive((body + top) * envelope(len(t), 0.0008, 0.06), 2.2)


@once
def snare(tone=190.0, seconds=0.34, hiss=1.0):
    t = clock(seconds)
    body = sine(tone + 90 * np.exp(-t * 70), len(t)) * np.exp(-t * 20) + 0.5 * sine(tone * 1.74, len(t)) * np.exp(-t * 28)
    fizz = still(noise(len(t)), high(1600, 2)) * (np.exp(-t * 15) + 1.4 * np.exp(-t * 160)) * hiss
    return drive((body + 0.8 * fizz) * envelope(len(t), 0.0008, 0.05), 1.7)


@once
def clap(seconds=0.3):
    t = clock(seconds)
    bursts = sum(np.where(t >= d, np.exp(-(t - d) * 230), 0) for d in (0.0, 0.011, 0.021))
    tail = np.where(t >= 0.03, np.exp(-(t - 0.03) * 19), 0) * 0.75
    return np.stack([still(noise(len(t)), band(1700, 0.95), high(700)) for _ in range(2)]) * (bursts + tail) * 2.4 * envelope(len(t), 0.0008, 0.05)


METAL = (205.3, 304.4, 369.6, 522.7, 540.0, 800.0)


@once
def hat(seconds=0.06, bright=7600.0, ring=1.0):
    n = int((seconds * 2 + 0.03) * RATE)
    t = np.arange(n) / RATE
    metal = sum(np.sign(sine(f * 4.1, n, i * 0.17)) for i, f in enumerate(METAL)) / 4 * ring
    return still(metal + noise(n) * 0.9, high(bright)) * np.exp(-t * 3.2 / seconds) * envelope(n, 0.0006, 0.02)


@once
def shaker(seconds=0.09):
    t = clock(seconds)
    return still(noise(len(t)), band(6500, 0.7)) * np.sin(np.pi * t / seconds) ** 2


@once
def crash(seconds=2.6):
    t = clock(seconds)
    metal = sum(np.sign(sine(f * 5.3, len(t), i * 0.13)) for i, f in enumerate(METAL)) / 6
    sides = [still(noise(len(t)) + metal * 0.5, high(3200, 2)) for _ in range(2)]
    return np.stack(sides) * (np.exp(-t * 2.1) + 0.6 * np.exp(-t * 14)) * envelope(len(t), 0.002, 0.4)


@once
def tom(note, seconds=0.4):
    t = clock(seconds)
    f = hz(note)
    return drive(sine(f + f * 0.9 * np.exp(-t * 30), len(t)) * np.exp(-t * 8) * envelope(len(t), 0.001, 0.05), 1.6)


@once
def rim(seconds=0.07):
    t = clock(seconds)
    return (0.5 * sine(1720, len(t)) + 0.4 * sine(820, len(t)) + still(noise(len(t)), band(2600, 0.8))) * np.exp(-t * 110) * envelope(len(t), 0.0006, 0.01)


@once
def cowbell(seconds=0.28):
    t = clock(seconds)
    ring = pulse(587, len(t)) + pulse(845, len(t))
    return still(ring, band(1500, 1.0)) * (np.exp(-t * 14) + np.exp(-t * 90)) * envelope(len(t), 0.0008, 0.04)


@once
def riser(seconds, top=9500.0):
    n = int(seconds * RATE)
    wind = np.stack([shaped(noise(n), band(lambda t: 350 * (top / 350) ** np.clip(t / seconds, 0, 1), 0.7)) for _ in range(2)])
    t = np.arange(n) / RATE
    return wind * (t / seconds) ** 2.2 * envelope(n, 0.01, 0.01) * 2


@once
def boom(seconds=2.4):
    t = clock(seconds)
    deep = sine(34 + 70 * np.exp(-t * 7), len(t)) * np.exp(-t * 1.9)
    rumble = still(noise(len(t)), low(260, 0, 2)) * np.exp(-t * 3.2)
    return drive((deep + rumble) * envelope(len(t), 0.002, 0.5), 1.5)


# ---------------------------------------------------------------- instruments

def supersaw(notes, n, voices=7, spread=0.011, wide=1.0):
    """Many slightly different saws at once, from left to right."""
    out = np.zeros((2, n))
    for note in notes:
        for i in range(voices):
            offset = 2 * i / (voices - 1) - 1
            voice = saw(hz(note) * (1 + spread * offset * rng.uniform(0.8, 1.1)), n, rng.random())
            pan = (0.5 + 0.5 * wide * offset * (1 if i % 2 else -1)) * np.pi / 2
            out += voice * np.array([[np.cos(pan)], [np.sin(pan)]])
    return out / np.sqrt(len(notes) * voices)


@once
def pad(notes, seconds, bright=1100.0):
    n = int((seconds + 0.35) * RATE)
    return shaped(supersaw(notes, n, 5, 0.009), low(lambda t: bright * (1 + 0.35 * np.sin(t * 0.9)), 0.1)) * envelope(n, 0.3, 0.45)


@once
def stab(notes, seconds, bright=3200.0, snap=9.0):
    n = int((seconds + 0.05) * RATE)
    return shaped(supersaw(notes, n), low(lambda t: 300 + bright * np.exp(-t * snap), 0.25), high(140, 2)) * envelope(n, 0.003, 0.06)


@once
def wall(notes, seconds, bright=7000.0):
    """The big chord of a chorus."""
    n = int((seconds + 0.06) * RATE)
    return shaped(supersaw(notes, n, 7, 0.014), low(lambda t: bright * (0.55 + 0.45 * np.exp(-t * 3))), high(170, 2)) * envelope(n, 0.005, 0.07, 5, 0.75)


@once
def pluck(note, seconds, bright=3600.0, width=0.28):
    n = int((seconds + 0.12) * RATE)
    t = np.arange(n) / RATE
    wave = pulse(hz(note), n, width) + 0.5 * saw(hz(note) * 1.004, n, 0.3)
    return shaped(wave, low(lambda t: 350 + bright * np.exp(-t * 15), 0.35)) * np.exp(-t * 6.5) * envelope(n, 0.002, 0.05)


@once
def bell(note, seconds):
    n = int((seconds + 0.9) * RATE)
    t = np.arange(n) / RATE
    f = hz(note)
    ring = np.sin(2 * np.pi * f * t + 1.9 * np.exp(-t * 3.5) * np.sin(2 * np.pi * 3.5 * f * t))
    return (ring + 0.35 * np.sin(2 * np.pi * 2.003 * f * t) * np.exp(-t * 4)) * np.exp(-t * 2.1) * envelope(n, 0.002, 0.3)


@once
def keys(notes, seconds):
    """A soft electric piano."""
    n = int((seconds + 0.25) * RATE)
    t = np.arange(n) / RATE
    out = np.zeros(n)
    for note in notes:
        f = hz(note)
        out += np.sin(2 * np.pi * f * t + (0.25 + 1.1 * np.exp(-t * 5)) * np.sin(2 * np.pi * f * t))
        out += 0.16 * np.sin(2 * np.pi * f * 7 * t) * np.exp(-t * 22)
    turn = 0.22 * np.sin(2 * np.pi * 4.3 * t)
    return np.stack([out * (1 + turn), out * (1 - turn)]) / np.sqrt(len(notes)) * np.exp(-t * 1.4) * envelope(n, 0.003, 0.2)


@once
def lead(note, seconds, bright=4200.0, before=None):
    """The singing voice. It slides up from `before` and gets vibrato when held."""
    n = int((seconds + 0.09) * RATE)
    t = np.arange(n) / RATE
    f = hz(note) * (1 + 0.0055 * np.sin(2 * np.pi * 5.6 * t) * np.clip((t - 0.18) / 0.3, 0, 1))
    if before is not None:
        f = f * (hz(before) / hz(note)) ** np.exp(-t * 55)
    voices = [saw(f * d, n, p) for d, p in ((0.995, 0.1), (1.0, 0.45), (1.005, 0.8))]
    middle = voices[1] + 0.55 * pulse(f, n, 0.42, 0.2) + 0.3 * saw(f / 2, n)
    both = np.stack([middle + voices[0], middle + voices[2]]) / 2.6
    return shaped(both, low(lambda t: bright * (0.6 + 0.6 * np.exp(-t * 7)), 0.2), high(220, 2)) * envelope(n, 0.006, 0.09, 4, 0.8)


@once
def strings(note, seconds):
    n = int((seconds + 0.12) * RATE)
    t = np.arange(n) / RATE
    out = supersaw([note], n, 7, 0.008) + 0.5 * supersaw([pitch(note) - 12], n, 5, 0.008)
    return shaped(out, high(380, 2), low(6500, 0, 2)) * envelope(n, 0.045, 0.12) * (1 + 0.06 * np.sin(2 * np.pi * 5.8 * t))


@once
def honk(notes, seconds):
    """A car horn, in tune."""
    n = int((seconds + 0.03) * RATE)
    t = np.arange(n) / RATE
    bend = 1 - 0.035 * np.exp(-t * 45)
    out = sum(saw(hz(x) * bend * d, n, p) + 0.7 * pulse(hz(x) * bend * d, n, 0.35, p) for x in notes for d, p in ((0.998, 0.1), (1.003, 0.6)))
    return drive(still(out / len(notes), band(1150, 1.35), high(300)), 1.4) * envelope(n, 0.007, 0.03)


@once
def sub(note, seconds, warm=0.25):
    n = int((seconds + 0.02) * RATE)
    f = hz(note)
    return (sine(f, n) + warm * sine(2 * f, n) + warm * 0.5 * sine(3 * f, n)) * envelope(n, 0.004, 0.025)


@once
def pulse_bass(note, seconds, bright=1500.0):
    """The steady bass of eighties night drives."""
    n = int((seconds + 0.01) * RATE)
    f = hz(note)
    wave = saw(f * 0.997, n, 0.2) + saw(f * 1.003, n, 0.7) + 0.6 * pulse(f, n)
    top = shaped(wave, low(lambda t: 170 + bright * np.exp(-t * 13), 0.35), high(70, 2))
    return drive(top * 0.5 * envelope(n, 0.003, 0.02) + 0.75 * sub(note, seconds + 0.01, 0.1)[:n], 1.3)


@once
def disco_bass(note, seconds):
    n = int((seconds + 0.01) * RATE)
    f = hz(note)
    wave = saw(f, n, 0.2) + 0.5 * pulse(f, n, 0.4)
    top = shaped(wave, low(lambda t: 260 + 2300 * np.exp(-t * 24), 0.45), high(75, 2)) * np.exp(-np.arange(n) / RATE * 3)
    return drive(0.6 * top * envelope(n, 0.002, 0.025) + 0.8 * sub(note, seconds + 0.01, 0.15)[:n], 1.5)


@once
def womp(note, seconds, turns, kind="wob"):
    """A bass that opens and closes `turns` times a second."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    f = hz(note)
    while f < 60:
        f *= 2

    def opening(t):
        return (0.5 + 0.5 * np.cos(2 * np.pi * turns * t)) ** 1.2

    if kind == "growl":
        wave = np.sin(2 * np.pi * f * t + (1.2 + 3.2 * opening(t)) * np.sin(2 * np.pi * f * t + 0.6 * np.sin(4 * np.pi * f * t))) + 0.6 * saw(f * 1.004, n)
        voice = drive(shaped(drive(wave, 2.5), mouth("oo", "ah", opening), high(110, 2)), 2.4)
    elif kind == "yoi":
        wave = saw(f, n) + saw(f * 1.007, n, 0.4) + saw(f * 2.003, n, 0.2)
        voice = drive(shaped(drive(wave, 1.8), mouth("oo", "ee", opening), high(110, 2)), 2.6)
    else:
        wave = saw(f * 0.994, n, 0.1) + saw(f * 1.006, n, 0.5) + 0.8 * pulse(f, n, 0.45)
        voice = drive(shaped(drive(wave, 1.5), low(lambda t: 130 * 2 ** (4.6 * opening(t)), 0.9, 3), high(110, 2)), 1.9)
    side = still(voice, high(500, 2))
    late = np.concatenate([np.zeros(430), side[:-430]]) * 0.35
    return np.stack([voice + late, voice - late]) * envelope(n, 0.003, 0.012)


@once
def screech(note, seconds):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    f = hz(note) * 2 ** (0.5 * np.exp(-t * 22) - 0.25 * (t / seconds) ** 2)
    wave = drive(saw(f, n) + saw(f * 1.5, n, 0.3) * 0.6 + saw(f * 1.01, n, 0.6), 2)
    return drive(shaped(wave, band(lambda t: 1300 + 1500 * np.sin(np.pi * np.clip(t / seconds, 0, 1)), 0.7)), 2) * envelope(n, 0.003, 0.02)


# ---------------------------------------------------------------- space

def room(sound, seconds=1.8, bright=5000.0, before=0.02):
    """Reverb: the sound repeated by a cloud of fading echoes."""
    if sound.ndim == 1:
        sound = np.stack([sound, sound])
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    cloud = np.stack([still(noise(n), low(bright, 0, 1), high(220, 2)) for _ in range(2)]) * np.exp(-t * 6.9 / seconds)
    cloud = np.concatenate([np.zeros((2, int(before * RATE))), cloud], axis=1)
    cloud /= np.sqrt((cloud ** 2).sum(axis=1, keepdims=True))
    size = 2 ** int(np.ceil(np.log2(sound.shape[1] + cloud.shape[1])))
    return np.fft.irfft(np.fft.rfft(sound, size) * np.fft.rfft(cloud, size), size)[:, :sound.shape[1]]


def echo(sound, seconds, again=0.45, times=6):
    """Echoes that jump from side to side."""
    if sound.ndim == 1:
        sound = np.stack([sound, sound])
    out, step = np.zeros_like(sound), int(seconds * RATE)
    part = still(sound.mean(axis=0), high(300, 2), low(4200, 0, 2))
    for i in range(1, times + 1):
        if i * step >= len(part):
            break
        size = again ** i
        out[i % 2, i * step:] += part[:-i * step] * size
        out[1 - i % 2, i * step:] += part[:-i * step] * size * 0.25
    return out


# ---------------------------------------------------------------- mixing

def ear(sound):
    """Roughly how loud each part of the spectrum seems to a person."""
    def gain(f, t):
        return 1 / np.sqrt(1 + (60 / np.maximum(f, 1)) ** 4) * (1 + 0.58 / (1 + (1700 / np.maximum(f, 1)) ** 4))
    return still(sound, gain)


def loudness(sound, seconds=2.0, heard=True):
    """Level in dB of every stretch of the song."""
    x = ear(sound) if heard else sound
    size = int(seconds * RATE)
    count = max(1, x.shape[1] // size)
    power = [(x[:, i * size:(i + 1) * size] ** 2).mean() * 2 for i in range(count)]
    return 10 * np.log10(np.array(power) + 1e-12)


class Song:
    def __init__(self, title, bpm, bars, tail=2.5, swing=0.0):
        self.title, self.bpm, self.bars, self.swing = title, bpm, bars, swing
        self.beat = 60.0 / bpm
        self.length = int((bars * 4 * self.beat + tail) * RATE)
        self.buses, self.kicks, self.scenes = {}, [], []

    def seconds(self, steps):
        """How long this many sixteenths last."""
        return steps * self.beat / 4

    def place(self, bar, step):
        late = self.swing if int(step) % 2 == 1 and step == int(step) else 0.0
        return int((bar * 16 + step + late) * self.beat / 4 * RATE)

    def bus(self, name):
        if name not in self.buses:
            self.buses[name] = np.zeros((2, self.length))
        return self.buses[name]

    def add(self, bus, bar, step, sound, gain=1.0, pan=0.0):
        at = self.place(bar, step)
        out = self.bus(bus)
        if sound.ndim == 1:
            sound = np.stack([sound, sound])
        n = min(sound.shape[1], self.length - at)
        if n > 0:
            out[0, at:at + n] += sound[0, :n] * gain * min(1, 1 - pan)
            out[1, at:at + n] += sound[1, :n] * gain * min(1, 1 + pan)
        if bus == "kick" and gain > 0.3:
            self.kicks.append(at)

    def hits(self, bus, bar, pattern, sound, gain=1.0, pan=0.0, bars=None):
        """One letter per sixteenth: X loud, x normal, o soft. Repeats over `bars`."""
        long = len(pattern) // 16
        for i in range(0, bars or long, long):
            for step, letter in enumerate(pattern):
                if letter != ".":
                    self.add(bus, bar + i + step // 16, step % 16, sound, gain * {"X": 1.0, "x": 0.72, "o": 0.42}[letter], pan)

    def line(self, bus, bar, notes, maker, gain=1.0, up=0, slide=False, short=1.0, pan=0.0):
        """Notes as "A4:6 r:2", with lengths in sixteenths."""
        step, before = 0, None
        for word in notes.split():
            name, long = word.split(":")
            long = float(long)
            if name != "r":
                note = pitch(name) + up
                extra = {"before": before} if slide and before is not None else {}
                self.add(bus, bar + int(step // 16), step % 16, maker(note, self.seconds(long) * short, **extra), gain, pan)
                before = note
            step += long

    def fade(self, bus, start, end, first, last):
        """Turns a bus up or down between two bars."""
        a, b = self.place(start, 0), self.place(end, 0)
        self.bus(bus)[:, a:b] *= np.linspace(first, last, b - a)

    def quiet(self, start_bar, start_step, end_bar, keep=()):
        """A gap just before a drop."""
        a, b = self.place(start_bar, start_step), self.place(end_bar, 0)
        edge = int(0.012 * RATE)
        for name, bus in self.buses.items():
            if name not in keep:
                bus[:, a:a + edge] *= np.linspace(1, 0, edge)
                bus[:, a + edge:b] = 0

    def scene(self, bar, level, over=0.0):
        """From this bar on, the whole song is this many dB louder or softer. The change can take some bars."""
        at = self.place(bar, 0)
        self.scenes.append((at, max(int(0.03 * RATE), int(over * 4 * self.beat * RATE)), level))

    def pump(self, depth, seconds):
        """Everything ducks under the kick, which gives dance music its breathing."""
        out = np.ones(self.length)
        n = int(seconds * RATE)
        dip = 1 - depth * (1 - np.linspace(0, 1, n)) ** 1.6
        for at in self.kicks:
            end = min(self.length, at + n)
            out[at:end] = np.minimum(out[at:end], dip[:end - at])
        return out

    def mix(self, levels, ducked, sends, echoes=(), space=1.9, target=-11.5):
        """Sets every bus to its own loudness, adds space, and finishes the song."""
        total = np.zeros((2, self.length))
        wet = np.zeros((2, self.length))
        for name, sound in self.buses.items():
            size = 10 ** ((levels[name] - np.percentile(loudness(sound), 97)) / 20)
            if name in ducked:
                sound = sound * self.pump(ducked[name], self.beat * 0.62)
            if name in echoes:
                sound = sound + echo(sound, self.beat * 0.75) * echoes[name]
            total += sound * size
            if name in sends:
                wet += sound * size * sends[name]
        total += room(wet, space) * self.pump(0.5, self.beat * 0.6)
        if self.scenes:
            at, ramps, level = zip(*sorted(self.scenes))
            points = [x for a, ramp in zip(at[1:], ramps[1:]) for x in (a - ramp, a)]
            values = [x for one, two in zip(level, level[1:]) for x in (one, two)]
            total = total * 10 ** (np.interp(np.arange(self.length), points, values) / 20)
        return master(total, target)


# Octave bands from 31 Hz to 16 kHz, in dB: how dance music is usually balanced.
BANDS = (31.5, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000)
USUAL = np.array([-9, 0, -2, -5.5, -8, -10, -12, -15, -19, -27.0])


def balance(sound):
    spectrum = np.abs(np.fft.rfft(sound.mean(axis=0))) ** 2
    f = np.fft.rfftfreq(sound.shape[1], 1 / RATE)
    power = [spectrum[(f >= b / 1.414) & (f < b * 1.414)].sum() for b in BANDS]
    return 10 * np.log10(np.array(power) + 1e-12)


def master(sound, target):
    # A gentle correction towards the usual balance, never more than 4 dB.
    off = USUAL - balance(sound)
    off = np.clip(off - np.median(off), -4, 4) * 0.7
    sound = still(sound, high(27, 4), low(12500, 0, 2), lambda f, t: 10 ** (np.interp(np.log2(np.maximum(f, 20)), np.log2(BANDS), off) / 20))
    # Glue: loud moments are held back a little.
    size = 256
    n = sound.shape[1] // size
    level = np.sqrt((sound[:, :n * size].reshape(2, n, size) ** 2).mean(axis=(0, 2)))
    line = np.percentile(level, 80)
    held, gains = 1.0, np.ones(n + 1)
    for i in range(n):
        want = min(1.0, (max(level[i], 1e-9) / line) ** -0.25)
        held += (want - held) * (0.35 if want < held else 0.035)
        gains[i + 1] = held
    sound = sound * np.interp(np.arange(sound.shape[1]), np.arange(n + 1) * size, gains)
    for _ in range(3):
        sound = sound * 10 ** ((target - np.percentile(loudness(sound), 90)) / 20)
        sound = limit(np.where(np.abs(sound) > 0.7, np.sign(sound) * (0.7 + 0.35 * np.tanh((np.abs(sound) - 0.7) / 0.35)), sound))
    return sound


def limit(sound, top=0.93):
    """Turns the level down just before a peak that would be too high."""
    size = 64
    n = int(np.ceil(sound.shape[1] / size))
    padded = np.zeros(n * size)
    padded[:sound.shape[1]] = np.abs(sound).max(axis=0)
    peak = padded.reshape(n, size).max(axis=1)
    want = np.minimum(1, top / np.maximum(peak, 1e-9))
    ahead = np.lib.stride_tricks.sliding_window_view(np.concatenate([np.ones(4), want, np.ones(4)]), 9).min(axis=1)
    held, gains = 1.0, np.empty(n)
    for i in range(n):
        held = min(ahead[i], held + (1 - held) * 0.02)
        gains[i] = held
    smooth = np.convolve(np.concatenate([np.full(2, gains[0]), gains, np.full(2, gains[-1])]), np.ones(5) / 5, "valid")
    curve = np.minimum(np.interp(np.arange(sound.shape[1]), (np.arange(n) + 0.5) * size, smooth), 1)
    return np.clip(sound * curve, -0.97, 0.97)
