using System;
using System.Collections.Generic;

namespace KaijuBeatCity.Analysis.Tests
{
    /// <summary>A rhythm, written as one bar of sixteenth notes per instrument: 'X' loud, 'x' normal, '.' soft, '-' nothing.</summary>
    sealed class Style
    {
        public string Name, Kick, Snare, ClosedHat, OpenHat, Bass, Chords = "";
        public double Swing;            // how late every second sixteenth is, as a share of a sixteenth

        public double KickLevel = 1, SnareLevel = 1, HatLevel = 1, BassLevel = 1, PadLevel = 1;

        public static readonly Style Rock = new Style
        {
            Name = "rock",
            Kick = "X-----x-X-x-----", Snare = "----X-------X---", ClosedHat = "x-x-x-x-x-x-x-x-", OpenHat = "--------------x-",
            Bass = "x--x--x---xx--x-"
        };
        public static readonly Style House = new Style
        {
            Name = "house",
            Kick = "X---X---X---X---", Snare = "----x-------x---", ClosedHat = ".-..-.-..-..-.-.", OpenHat = "--x---x---x---x-",
            Bass = "--xx--x---xx--x-"
        };
        public static readonly Style Funk = new Style
        {
            Name = "funk",
            Kick = "X--x------x-----", Snare = "----X--.-.--X--.", ClosedHat = "x.x.x.x.x.x.x.x.", OpenHat = "------x---------",
            Bass = "x--x--x-x--x--x-"
        };
        public static readonly Style HipHop = new Style
        {
            Name = "hip-hop", Swing = 0.25,
            Kick = "X------x--X-----", Snare = "----X-------X---", ClosedHat = "x-x-x-xxx-x-x-x-", OpenHat = "----------------",
            Bass = "x------x--x---x-"
        };
        public static readonly Style KickOnly = new Style
        {
            Name = "kick only",
            Kick = "X---X---X---X---", Snare = "----------------", ClosedHat = "----------------", OpenHat = "----------------",
            Bass = "----------------"
        };
        public static readonly Style Waltz = new Style
        {
            Name = "waltz",
            Kick = "X-----------", Snare = "----x---x---", ClosedHat = "x-x-x-x-x-x-", OpenHat = "------------",
            Bass = "x-----x---x-"
        };
        public static readonly Style HalfTime = new Style
        {
            Name = "half time",
            Kick = "X---------x-----", Snare = "--------X-------", ClosedHat = "x-x-x-x-x-x-x-x-", OpenHat = "----------------",
            Bass = "x-----x---x-----"
        };
        public static readonly Style HalfTimeBusyHats = new Style
        {
            Name = "half time, busy hats",
            Kick = "X-----x---X-----", Snare = "--------X-------", ClosedHat = "xxxxxxxxxxxxxxxx", OpenHat = "----------------",
            Bass = "x---x-----x-x---"
        };
        public static readonly Style DoubleTime = new Style
        {
            Name = "double time",
            Kick = "X---X---X---X---", Snare = "--X---X---X---X-", ClosedHat = "x-x-x-x-x-x-x-x-", OpenHat = "----------------",
            Bass = "x-x-x-x-x-x-x-x-"
        };
        public static readonly Style NoDrums = new Style
        {
            Name = "no drums",
            Kick = "----------------", Snare = "----------------", ClosedHat = "----------------", OpenHat = "----------------",
            Bass = "x-----x-x-----x-", Chords = "x---x---x---x---"
        };
    }

    /// <summary>Makes up believable rhythms, to check that the analyzer is not tuned to the ones above.</summary>
    static class RandomRhythm
    {
        public static Song Make(int seed, double seconds = 24)
        {
            var random = new Random(seed);
            double tempo = 68 * Math.Pow(178 / 68.0, random.NextDouble());
            return Song.Make(MakeStyle(random, tempo), tempo, seconds, seed: seed);
        }

        static Style MakeStyle(Random random, double tempo)
        {
            // Slow music has more notes between the eighths than fast music.
            double busy = tempo < 105 ? 1 : tempo > 120 ? 0.12 : 0.4;
            bool Chance(double p) => random.NextDouble() < p;
            double Level() => Math.Pow(10, (random.NextDouble() * 10 - 6) / 20);
            string Pattern(Func<int, char> note)
            {
                var steps = new char[16];
                for (int i = 0; i < 16; i++) steps[i] = note(i);
                return new string(steps);
            }

            bool fourToTheFloor = Chance(0.35);
            string kick = fourToTheFloor
                ? "X---X---X---X---"
                : Pattern(i => i == 0 || (i == 8 && Chance(0.65)) ? 'X' : i % 4 != 0 && Chance(i % 2 == 0 ? 0.2 : 0.15 * busy) ? 'x' : '-');
            string snare = fourToTheFloor && Chance(0.25)
                ? "----------------"
                : Pattern(i => i == 4 || i == 12 ? 'X' : !fourToTheFloor && i % 2 == 1 && Chance(0.12 * busy) ? '.' : '-');
            int hats = random.Next(4);
            return new Style
            {
                Name = "random",
                Kick = kick,
                Snare = snare,
                ClosedHat = Pattern(i => hats < 2 && i % 2 == 0 ? 'x' : hats == 2 && (busy == 1 || i % 4 == 0) ? (i % 2 == 0 ? 'x' : '.') : '-'),
                OpenHat = Pattern(i => hats == 3 && i % 4 == 2 ? 'x' : '-'),
                Bass = Pattern(i => Chance(i == 0 ? 0.85 : i % 2 == 0 ? 0.4 : 0.22 * busy) ? 'x' : '-'),
                Chords = Chance(0.25) ? "x-----x---x-----" : "",
                Swing = busy == 1 && Chance(0.2) ? 0.25 : 0,
                KickLevel = Level(), SnareLevel = Level(), HatLevel = Level(), BassLevel = Level(), PadLevel = Level()
            };
        }
    }

    /// <summary>Music made in code, so the time of every beat is known.</summary>
    sealed class Song
    {
        public string Name;
        public int SampleRate;
        public float[] Samples;
        public double Tempo;
        public readonly List<double> Beats = new List<double>();
        public double DrumsReturn = double.NaN;     // when a part with only chords ends, if there is one

        public double Seconds => Samples.Length / (double)SampleRate;

        public static Song Make(Style style, double tempo, double seconds = 40, int sampleRate = 48000, int seed = 1,
            double hitWobble = 0.006, double tempoWobble = 0.005, double noise = 0.003, double start = 0.3,
            int chordsOnlyFromBar = 0, int chordsOnlyUntilBar = 0, Style otherFeel = null, int barsPerFeel = 8)
        {
            var song = new Song
            {
                Name = $"{style.Name}{(otherFeel != null ? " and " + otherFeel.Name : "")} {tempo:0.#}",
                SampleRate = sampleRate,
                Samples = new float[(int)(seconds * sampleRate)],
                Tempo = tempo
            };
            var band = new Band(song.Samples, sampleRate, seed);
            double beat = 60 / tempo;
            // The tempo itself drifts up and down over 20 seconds, like people playing.
            double sway = tempoWobble * 20 / (2 * Math.PI);
            double TimeOf(double beats) => start + beats * beat + sway * Math.Sin(2 * Math.PI * beats * beat / 20);
            for (int b = 0; TimeOf(b) < seconds; b++) song.Beats.Add(TimeOf(b));

            // Two notes per chord sound at once with a low one, changing every bar.
            double[] roots = { 55.0, 43.65, 65.41, 49.0 };
            int steps = style.Kick.Length;
            Style first = style;
            for (int bar = 0; TimeOf(bar * steps / 4.0) < seconds; bar++)
            {
                // Verse and chorus: the drums change, and the tempo does not.
                if (otherFeel != null) style = bar / barsPerFeel % 2 == 0 ? first : otherFeel;
                double root = roots[bar % roots.Length];
                double barStart = TimeOf(bar * steps / 4.0), barEnd = TimeOf((bar + 1) * steps / 4.0);
                band.Pad(barStart, barEnd - barStart, root * 4, 0.035 * style.PadLevel);
                if (bar >= chordsOnlyFromBar && bar < chordsOnlyUntilBar) continue;
                if (bar == chordsOnlyUntilBar && bar > 0) song.DrumsReturn = barStart;

                for (int s = 0; s < steps; s++)
                {
                    double late = s % 2 == 1 ? style.Swing : 0;
                    double at = TimeOf((bar * steps + s + late) / 4.0);
                    double Hit() => at + band.Wobble(hitWobble);

                    // A drum fill at the end of every eighth bar.
                    if (bar % 8 == 7 && s >= steps - 4 && style.Snare.Contains('X')) band.Snare(Hit(), 0.3 + 0.1 * (s % 4));
                    band.Kick(Hit(), Loudness(style.Kick, s) * 0.6 * style.KickLevel);
                    band.Snare(Hit(), Loudness(style.Snare, s) * 0.4 * style.SnareLevel);
                    band.Hat(Hit(), Loudness(style.ClosedHat, s) * 0.12 * style.HatLevel, 0.03);
                    band.Hat(Hit(), Loudness(style.OpenHat, s) * 0.12 * style.HatLevel, 0.12);
                    int length = 1;
                    while (s + length < steps && style.Bass[s + length] == '-' && length < 3) length++;
                    band.Bass(Hit(), length * beat / 4 * 0.9, root * (s % 8 == 6 ? 2 : 1), Loudness(style.Bass, s) * 0.25 * style.BassLevel);
                    if (style.Chords != "") band.Piano(Hit(), root * 4, Loudness(style.Chords, s) * 0.2);
                }
            }
            band.Hiss(noise);
            for (int i = 0; i < song.Samples.Length; i++) song.Samples[i] = (float)Math.Tanh(song.Samples[i]) * 0.9f;
            return song;
        }

        static double Loudness(string pattern, int step)
        {
            char c = pattern[step];
            return c == 'X' ? 1 : c == 'x' ? 0.75 : c == '.' ? 0.3 : 0;
        }

        /// <summary>A copy that is quieter by the given number of decibels until a moment in the song.</summary>
        public Song QuietUntil(double time, double decibels)
        {
            var copy = new Song { Name = $"{Name}, {decibels:0} dB quieter at first", SampleRate = SampleRate, Tempo = Tempo, Samples = (float[])Samples.Clone(), DrumsReturn = time };
            copy.Beats.AddRange(Beats);
            float volume = (float)Math.Pow(10, -decibels / 20);
            for (int i = 0; i < time * SampleRate; i++) copy.Samples[i] *= volume;
            return copy;
        }

        /// <summary>A copy whose volume keeps going up and down by the given number of decibels.</summary>
        public Song Swelling(double decibels, double period)
        {
            var copy = new Song { Name = $"{Name}, swelling", SampleRate = SampleRate, Tempo = Tempo, Samples = (float[])Samples.Clone() };
            copy.Beats.AddRange(Beats);
            for (int i = 0; i < copy.Samples.Length; i++)
                copy.Samples[i] *= (float)Math.Pow(10, decibels / 20 * Math.Sin(2 * Math.PI * i / SampleRate / period));
            return copy;
        }

        /// <summary>This song, then a silent gap, then another song.</summary>
        public Song Then(double gap, Song next)
        {
            int offset = Samples.Length + (int)(gap * SampleRate);
            var all = new Song
            {
                Name = Name + ", then " + next.Name, SampleRate = SampleRate, Tempo = next.Tempo,
                Samples = new float[offset + next.Samples.Length]
            };
            Samples.CopyTo(all.Samples, 0);
            next.Samples.CopyTo(all.Samples, offset);
            all.Beats.AddRange(Beats);
            foreach (double beat in next.Beats) all.Beats.Add(beat + offset / (double)SampleRate);
            return all;
        }

        public static Song Silence(double seconds, int sampleRate = 48000)
        {
            return new Song { Name = "silence", SampleRate = sampleRate, Samples = new float[(int)(seconds * sampleRate)] };
        }

        /// <summary>Syllable-like bursts at irregular times, like someone talking.</summary>
        public static Song Speech(double seconds, int seed)
        {
            var song = Silence(seconds);
            song.Name = "speech";
            var band = new Band(song.Samples, song.SampleRate, seed);
            double at = 0.2;
            while (at < seconds)
            {
                double length = 0.08 + 0.18 * band.Random();
                band.Syllable(at, length, 100 + 60 * band.Random(), 0.15 + 0.15 * band.Random());
                at += length + 0.02 + 0.12 * band.Random() + (band.Random() < 0.12 ? 0.5 : 0);
            }
            band.Hiss(0.001);
            return song;
        }
    }

    /// <summary>The instruments. Each one adds its sound to the song.</summary>
    sealed class Band
    {
        readonly float[] song;
        readonly int rate;
        uint state;

        public Band(float[] song, int rate, int seed)
        {
            this.song = song;
            this.rate = rate;
            state = (uint)(seed * 7919 + 12345);
        }

        public double Random()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state / 4294967296.0;
        }

        double Noise() => Random() * 2 - 1;

        // A table is several times faster than Math.Sin, and the songs need billions of these.
        static readonly float[] sineTable = MakeSineTable();

        static float[] MakeSineTable()
        {
            var table = new float[65536];
            for (int i = 0; i < table.Length; i++) table[i] = (float)Math.Sin(2 * Math.PI * i / table.Length);
            return table;
        }

        /// <summary>A sine wave that repeats every time <paramref name="turns"/> grows by 1.</summary>
        static double Sine(double turns) => sineTable[(int)(long)(turns * 65536) & 65535];

        /// <summary>A random shift, bell-shaped with the given typical size, never more than 2.5 times it.</summary>
        public double Wobble(double size)
        {
            double sum = 0;
            for (int i = 0; i < 6; i++) sum += Noise();
            return size * Math.Max(-2.5, Math.Min(2.5, sum / Math.Sqrt(2)));
        }

        void Add(double start, double length, Func<double, double> sound)
        {
            int first = (int)Math.Round(start * rate);
            int last = Math.Min(song.Length, first + (int)(length * rate));
            for (int i = Math.Max(0, first); i < last; i++) song[i] += (float)sound((i - first) / (double)rate);
        }

        public void Kick(double start, double loudness)
        {
            if (loudness <= 0) return;
            double phase = 0;
            Add(start, 0.3, t =>
            {
                phase += 2 * Math.PI * (48 + 110 * Math.Exp(-t / 0.025)) / rate;
                double click = t < 0.004 ? Noise() * 0.2 : 0;
                return loudness * Attack(t, 0.001) * (Math.Sin(phase) * Math.Exp(-t / 0.09) + click);
            });
        }

        public void Snare(double start, double loudness)
        {
            if (loudness <= 0) return;
            double last = 0;
            Add(start, 0.25, t =>
            {
                double noise = Noise();
                double bright = noise - 0.5 * last;
                last = noise;
                return loudness * Attack(t, 0.001) * (0.5 * bright * Math.Exp(-t / 0.055) + 0.5 * Sine(190 * t) * Math.Exp(-t / 0.04));
            });
        }

        public void Hat(double start, double loudness, double length)
        {
            if (loudness <= 0) return;
            double a = 0, b = 0;
            Add(start, length * 5, t =>
            {
                double noise = Noise();
                double bright = noise - 2 * a + b;      // removes the low part
                b = a;
                a = noise;
                return loudness * Attack(t, 0.001) * bright * 0.4 * Math.Exp(-t / length);
            });
        }

        public void Bass(double start, double length, double hz, double loudness)
        {
            if (loudness <= 0) return;
            Add(start, length + 0.03, t =>
            {
                double sound = 0;
                for (int n = 1; n <= 6; n++) sound += Sine(hz * n * t) / (n * n * 0.7 + 0.3);
                return loudness * Attack(t, 0.006) * Release(t, length, 0.03) * sound;
            });
        }

        public void Pad(double start, double length, double hz, double loudness)
        {
            double[] notes = { 1, 1.26, 1.498, 2.004 };
            double[] phase = { Random(), Random(), Random(), Random() };
            Add(start, length + 0.4, t =>
            {
                double sound = 0;
                for (int i = 0; i < notes.Length; i++)
                {
                    double at = hz * notes[i] * t + phase[i];
                    sound += Sine(at) + 0.5 * Sine(2 * at) + 0.25 * Sine(3 * at + 0.16 * Sine(5 * t));
                }
                return loudness * Attack(t, 0.25) * Release(t, length, 0.4) * sound;
            });
        }

        public void Piano(double start, double hz, double loudness)
        {
            if (loudness <= 0) return;
            double[] notes = { 1, 1.26, 1.498 };
            Add(start, 1.2, t =>
            {
                double sound = 0;
                foreach (double note in notes)
                    for (int n = 1; n <= 4; n++) sound += Sine(hz * note * n * t) / (n * n);
                return loudness * Attack(t, 0.003) * Math.Exp(-t / 0.35) * sound;
            });
        }

        public void Syllable(double start, double length, double hz, double loudness)
        {
            double vowel = 400 + 1200 * Random();
            double hiss = Random() < 0.4 ? 0.3 : 0;
            Add(start, length, t =>
            {
                double sound = 0;
                double pitch = hz * (1 + 0.1 * Math.Sin(t * 9));
                for (int n = 1; n <= 20; n++)
                {
                    double off = (hz * n - vowel) / 300;
                    sound += Sine(pitch * n * t) * (0.1 + Math.Exp(-off * off));
                }
                if (t < 0.05) sound += Noise() * hiss * 4;
                return loudness * Attack(t, 0.02) * Release(t, length - 0.03, 0.03) * sound * 0.4;
            });
        }

        public void Hiss(double loudness)
        {
            for (int i = 0; i < song.Length; i++) song[i] += (float)(Noise() * loudness);
        }

        static double Attack(double t, double seconds) => t < seconds ? t / seconds : 1;
        static double Release(double t, double length, double seconds) =>
            t < length ? 1 : Math.Max(0, 1 - (t - length) / seconds);
    }
}
