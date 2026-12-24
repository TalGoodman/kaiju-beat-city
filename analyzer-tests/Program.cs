using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace KaijuBeatCity.Analysis.Tests
{
    /// <summary>The checks from docs/analyzer-contract.md, one printed line each with the measured number.</summary>
    static class Program
    {
        static readonly Style[] Styles = { Style.Rock, Style.House, Style.Funk, Style.HipHop };
        static readonly Style[] StylesAndKick = Styles.Append(Style.KickOnly).ToArray();
        static readonly double[] RequiredTempos = { 80, 120, 160 };
        static readonly double[] OtherTempos = { 70, 90, 100, 110, 128, 140, 150, 174 };

        static int failed;

        static int Main()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var watch = Stopwatch.StartNew();

            // Speed goes first, while nothing else is running.
            Song longSong = Song.Make(Style.Rock, 120, 40, chordsOnlyFromBar: 8, chordsOnlyUntilBar: 12);
            string limits = MeasureLimits(longSong, out bool limitsPassed);

            var required = Play(from tempo in RequiredTempos from style in StylesAndKick select (Func<Song>)(() => Song.Make(style, tempo)));
            var others = Play(from tempo in OtherTempos from style in StylesAndKick select (Func<Song>)(() => Song.Make(style, tempo, seed: 2)));
            var cd = Play(from tempo in RequiredTempos select (Func<Song>)(() => Song.Make(Style.Funk, tempo, sampleRate: 44100, seed: 3)));
            var loose = Play(from style in Styles select (Func<Song>)(() => Song.Make(style, 104, hitWobble: 0.01, tempoWobble: 0.01, noise: 0.02, seed: 4)));
            var breaks = Play(from style in Styles select (Func<Song>)(() => Song.Make(style, 120, seed: 5, chordsOnlyFromBar: 8, chordsOnlyUntilBar: 12)));

            Tempo(required, others, cd, loose);
            PredictedBeats(required, others, cd, loose, breaks);
            ChangingFeel();
            Silence();
            Volume(longSong);
            BlockSize(longSong);
            Drops(required, others, loose);
            SongScans();
            Check("7 Limits", limitsPassed, limits);
            OutputRules(required.Concat(others).Concat(cd).Concat(loose).ToList(), breaks);
            BeyondTheContract();

            Console.WriteLine();
            Console.WriteLine(failed == 0 ? $"All checks passed in {watch.Elapsed.TotalSeconds:0} s." : $"{failed} checks FAILED.");
            return failed == 0 ? 0 : 1;
        }

        static void Check(string name, bool passed, string measured)
        {
            if (!passed) failed++;
            Console.WriteLine($"{(passed ? "pass" : "FAIL")}  {name}: {measured}");
        }

        static List<Recording> Play(IEnumerable<Func<Song>> songs, int block = 800)
        {
            return songs.AsParallel().AsOrdered().Select(make => Recording.Play(make(), block)).ToList();
        }

        // ---- 1 and 2: the beat ----

        static void Tempo(List<Recording> required, List<Recording> others, List<Recording> cd, List<Recording> loose)
        {
            foreach (double tempo in RequiredTempos)
                TempoLine($"1 Tempo at {tempo} BPM", required.Where(r => r.Song.Tempo == tempo));
            TempoLine("1 Tempo at 70 to 174 BPM", others);
            TempoLine("1 Tempo at 44100 Hz", cd);
            TempoLine("1 Tempo with loose playing and more noise", loose);
        }

        static void TempoLine(string name, IEnumerable<Recording> songs)
        {
            Recording worst = songs.OrderByDescending(r => r.TempoError()).First();
            int wrong = songs.Count(r => r.TempoError() > 3);
            Check(name, wrong == 0, $"at most {worst.TempoError():0.0} BPM off in {songs.Count()} songs after 8 s (limit 3), worst in {worst.Song.Name}"
                + (wrong > 0 ? $", {wrong} songs wrong" : ""));
        }

        /// <summary>
        /// Many songs play half time in the verse and full time in the chorus. People keep tapping the same
        /// beat, so the tempo may be put right once, and must not go back and forth after that.
        /// </summary>
        static void ChangingFeel()
        {
            var pairs = new[]
            {
                (Style.Rock, Style.HalfTime), (Style.HalfTime, Style.Rock), (Style.House, Style.HalfTimeBusyHats),
                (Style.HalfTimeBusyHats, Style.House), (Style.HipHop, Style.DoubleTime), (Style.DoubleTime, Style.Rock)
            };
            var songs = Play(from pair in pairs from tempo in new double[] { 72, 90, 140, 160 }
                select (Func<Song>)(() => Song.Make(pair.Item1, tempo, 80, seed: 6, otherFeel: pair.Item2)));
            Recording worst = songs.OrderByDescending(r => r.OctaveJumps()).First();
            Check("1 Tempo stays put when the drums change feel", worst.OctaveJumps() <= 1,
                $"at most {worst.OctaveJumps()} change between half and double in {songs.Count} songs of 80 s (limit 1), "
                + $"{songs.Count(r => r.OctaveJumps() == 0)} songs without any, worst in {worst.Song.Name}");
        }

        static void PredictedBeats(List<Recording> required, List<Recording> others, List<Recording> cd, List<Recording> loose, List<Recording> breaks)
        {
            foreach (double tempo in RequiredTempos)
                PredictionLine($"2 Predicted beats at {tempo} BPM", required.Where(r => r.Song.Tempo == tempo));
            PredictionLine("2 Predicted beats at 70 to 174 BPM", others);
            PredictionLine("2 Predicted beats at 44100 Hz", cd);
            PredictionLine("2 Predicted beats with loose playing and more noise", loose);
            PredictionLine("2 Predicted beats through 8 s without drums", breaks);
        }

        static void PredictionLine(string name, IEnumerable<Recording> songs)
        {
            Recording worst = songs.OrderBy(r => r.PredictionScore()).First();
            double latest = songs.Max(r => r.WorstMilliseconds());
            int wrong = songs.Count(r => r.PredictionScore() < 0.9);
            Check(name, wrong == 0, $"at least {worst.PredictionScore():P0} within 50 ms (limit 90 %), worst in {worst.Song.Name}, hits at most {latest:0} ms off, started footsteps move by at most {songs.Max(r => r.WorstShiftMilliseconds()):0} ms"
                + (wrong > 0 ? $", {wrong} songs wrong" : ""));
        }

        // ---- Built-in songs ----

        static void SongScans()
        {
            int found = 0;
            double farthest = 0;
            foreach (Style style in Styles)
            {
                Song plain = Song.Make(style, 120, seed: 21, chordsOnlyFromBar: 8, chordsOnlyUntilBar: 12);
                Song big = plain.QuietUntil(plain.DrumsReturn, 9);
                foreach (bool bigFirst in new[] { true, false })
                {
                    Song song = bigFirst ? big.Then(1, plain) : plain.Then(1, big);
                    double expected = plain.DrumsReturn + (bigFirst ? 0 : plain.Seconds + 1);
                    double off = SongScan.FindBiggestDrop(song.Samples, song.SampleRate) - expected;
                    farthest = Math.Max(farthest, Math.Abs(off));
                    if (off >= 0 && off <= 0.5) found++;
                }
            }
            Check("Built-in songs: the scan picks the bigger of two drops", found == 8, $"{found} of 8 songs, at most {farthest:0.00} s late (limit 0.5)");
            Song steady = Song.Make(Style.House, 128, 40, seed: 22);
            double none = SongScan.FindBiggestDrop(steady.Samples, steady.SampleRate);
            Check("Built-in songs: no drop in a steady song", double.IsNaN(none), double.IsNaN(none) ? "none found" : $"found one at {none:0.0} s");
        }

        // ---- 3: silence ----

        static void Silence()
        {
            Recording nothing = Recording.Play(Song.Silence(30));
            Check("3 Silence from the start", nothing.Beats().Count == 0 && nothing.Frames.All(f => f.Silent && double.IsNaN(f.NextBeatTime)),
                $"{nothing.Beats().Count} beats in 30 s");

            int beats = 0, predictions = 0;
            double slowestToStop = 0, slowestToStart = 0;
            bool keptTempo = true;
            // Stopping at different moments, so that some stops come just before a beat.
            for (int i = 0; i < 8; i++)
            {
                Song song = Song.Make(Styles[i % 4], 120, 15 + i * 0.07, seed: 10 + i, start: 0.001);
                Recording r = Recording.Play(song.Then(10, song), 100);
                double stop = song.Seconds, start = stop + 10;
                var gap = r.Frames.Where(f => f.Time > stop + 0.002 && f.Time <= start).ToList();
                beats += gap.Count(f => f.Beat);
                predictions += gap.Count(f => f.Silent && !double.IsNaN(f.NextBeatTime));
                keptTempo &= gap.All(f => Math.Abs(f.Tempo - 120) < 3);
                slowestToStop = Math.Max(slowestToStop, gap.First(f => f.Silent).Time - stop);
                slowestToStart = Math.Max(slowestToStart, r.Frames.First(f => f.Time > start && !f.Silent).Time - start);
            }
            Check("3 Silence after music stops", beats == 0 && predictions == 0 && keptTempo,
                $"{beats} beats and {predictions} predictions in 8 gaps of 10 s, tempo {(keptTempo ? "kept" : "LOST")}");
            Check("3 Silence is noticed", slowestToStop <= 0.5 && slowestToStart <= 0.1,
                $"{slowestToStop:0.00} s after stopping (limit 0.5), {slowestToStart:0.00} s after starting (limit 0.1)");
        }

        // ---- 4 and 5: the same results however the sound arrives ----

        static void Volume(Song song)
        {
            Recording loud = Recording.Play(song), quiet = Recording.Play(song, volume: 0.02);
            List<double> a = loud.Beats(), b = quiet.Beats();
            bool sameCount = a.Count == b.Count && loud.Drops().SequenceEqual(quiet.Drops());
            double beats = sameCount ? a.Zip(b, (x, y) => Math.Abs(x - y) * 1000).Max() : double.PositiveInfinity;
            double levels = 0, tempo = 0;
            int sections = 0;
            for (int i = 0; i < loud.Frames.Count; i++)
            {
                MusicFrame x = loud.Frames[i], y = quiet.Frames[i];
                levels = Math.Max(levels, Math.Max(Math.Abs(x.Bass - y.Bass), Math.Max(Math.Abs(x.Mid - y.Mid), Math.Abs(x.High - y.High))));
                levels = Math.Max(levels, Math.Abs(x.SectionEnergy - y.SectionEnergy));
                tempo = Math.Max(tempo, Math.Abs(x.Tempo - y.Tempo));
                if (x.Section != y.Section || x.Silent != y.Silent) sections++;
            }
            Check("4 Volume 2% and 100%", sameCount && beats < 1 && levels < 0.01 && tempo < 0.1 && sections == 0,
                $"{a.Count} and {b.Count} beats, times differ by {beats:0.000} ms, levels by {levels:0.0000}, tempo by {tempo:0.000} BPM, sections in {sections} frames");
        }

        static void BlockSize(Song song)
        {
            Recording reference = Recording.Play(song, 256);
            var byTime = reference.Frames.ToDictionary(f => f.Time);
            int compared = 0, different = 0;
            bool sameEvents = true;
            foreach (int block in new[] { 800, 4096, 131072, 7 })
            {
                Recording other = Recording.Play(song, block);
                foreach (MusicFrame f in other.Frames)
                {
                    if (!byTime.TryGetValue(f.Time, out MusicFrame r)) continue;
                    compared++;
                    if (!SameState(f, r)) different++;
                }
                if (block > 4096) continue;         // several beats fall in one call, so they can't be counted
                sameEvents &= other.Beats().SequenceEqual(reference.Beats());
                sameEvents &= other.Drops().Count == reference.Drops().Count
                    && other.Drops().Zip(reference.Drops(), (x, y) => Math.Abs(x - y)).All(d => d <= 4096.0 / song.SampleRate);
            }
            Check("5 Block size 256, 800, 4096 and others", sameEvents && different == 0 && compared > 100,
                $"{different} of {compared} moments differ, beats and drops {(sameEvents ? "identical" : "DIFFERENT")}");
        }

        static bool SameState(MusicFrame a, MusicFrame b)
        {
            return a.Bass == b.Bass && a.Mid == b.Mid && a.High == b.High && a.Tempo == b.Tempo
                && a.LastBeatTime.Equals(b.LastBeatTime) && a.NextBeatTime.Equals(b.NextBeatTime)
                && a.SectionEnergy == b.SectionEnergy && a.Section == b.Section && a.Silent == b.Silent;
        }

        // ---- 6: drops ----

        static void Drops(List<Recording> required, List<Recording> others, List<Recording> loose)
        {
            var jumps = new List<Func<Song>>();
            foreach (Style style in Styles)
                foreach (double tempo in RequiredTempos)
                {
                    jumps.Add(() => Song.Make(style, tempo, 30, seed: 6, chordsOnlyFromBar: 0, chordsOnlyUntilBar: 6));
                    jumps.Add(() => Song.Make(style, tempo, 30, seed: 7).QuietUntil(15.2, 12));
                }
            var drops = Play(jumps);
            int found = drops.Count(r => r.Drops().Count == 1 && r.Drops()[0] >= r.Song.DrumsReturn && r.Drops()[0] <= r.Song.DrumsReturn + 0.5);
            double slowest = drops.Where(r => r.Drops().Count > 0).Select(r => r.Drops()[0] - r.Song.DrumsReturn).DefaultIfEmpty(double.NaN).Max();
            Check("6 Drop on a quiet-to-loud jump", found == drops.Count,
                $"{found} of {drops.Count} found exactly once, at most {slowest:0.00} s late (limit 0.5)");

            var steady = required.Concat(others).Concat(loose).ToList();
            int wrong = steady.Sum(r => r.Drops().Count);
            Check("6 No drop in steady music", wrong == 0, $"{wrong} drops in {steady.Sum(r => r.Song.Seconds) / 60:0} minutes, song starts included");

            Song first = Song.Make(Style.House, 120, 12, seed: 8), second = Song.Make(Style.Rock, 100, 12, seed: 9);
            int atStart = Recording.Play(first.QuietUntil(12, 15).Then(3, second)).Drops().Count;
            Check("6 No drop when a loud song follows a quiet one", atStart == 0, $"{atStart} drops after a 3 s gap");
        }

        // ---- 7: limits ----

        static string MeasureLimits(Song song, out bool passed)
        {
            const int block = 800, rounds = 6;
            int calls = song.Samples.Length / block;
            var fastest = new double[calls];
            Array.Fill(fastest, double.PositiveInfinity);
            var buffer = new float[block];
            var analyzer = new MusicAnalyzer(song.SampleRate);
            long allocated = 0;

            // Each call is timed in several rounds and its fastest time counts. That leaves out moments
            // when Windows was busy with something else, but not calls that are slow every time.
            for (int round = 0; round < rounds; round++)
            {
                analyzer.Reset();
                for (int call = 0; call < calls; call++)
                {
                    Array.Copy(song.Samples, call * block, buffer, 0, block);
                    long memory = GC.GetAllocatedBytesForCurrentThread();
                    long start = Stopwatch.GetTimestamp();
                    analyzer.Process(buffer, block);
                    long end = Stopwatch.GetTimestamp();
                    allocated += GC.GetAllocatedBytesForCurrentThread() - memory;
                    fastest[call] = Math.Min(fastest[call], (end - start) * 1000.0 / Stopwatch.Frequency);
                }
            }
            passed = fastest.Max() < 1 && allocated == 0;
            return $"an 800-sample call takes {fastest.Average():0.000} ms on average and {fastest.Max():0.000} ms at most (limit 1), {allocated} bytes allocated";
        }

        // ---- The rules in the contract's output table ----

        static void OutputRules(List<Recording> steady, List<Recording> breaks)
        {
            var swelling = Play(from style in Styles select (Func<Song>)(() => Song.Make(style, 110, 60, seed: 14).Swelling(3, 11)));
            var all = steady.Concat(breaks).Concat(swelling).ToList();
            int frames = 0, broken = 0;
            foreach (Recording r in all)
                for (int i = 0; i < r.Frames.Count; i++)
                {
                    MusicFrame f = r.Frames[i];
                    frames++;
                    bool good = f.NextBeatTime > f.Time || double.IsNaN(f.NextBeatTime);
                    good &= !(f.Silent && (f.Beat || !double.IsNaN(f.NextBeatTime)));
                    good &= InRange(f.Bass) && InRange(f.Mid) && InRange(f.High) && InRange(f.SectionEnergy);
                    good &= i == 0 || f.Tempo > 0 || r.Frames[i - 1].Tempo == 0;
                    if (!good) broken++;
                }
            Check("Output rules", broken == 0, $"{broken} of {frames} frames break a rule");

            Song song = steady[0].Song;
            var used = new MusicAnalyzer(song.SampleRate);
            used.Process(steady[1].Song.Samples, 1000000);
            used.Reset();
            var fresh = new MusicAnalyzer(song.SampleRate);
            used.Process(song.Samples, 700000);
            fresh.Process(song.Samples, 700000);
            Check("Reset starts again from nothing", SameState(used.Current, fresh.Current) && used.Current.Time == fresh.Current.Time,
                $"a used and a new analyzer {(SameState(used.Current, fresh.Current) ? "agree" : "DIFFER")}");

            // The volume swells by 3 dB up and down here, which keeps the energy moving around.
            int flickers = steady.Concat(swelling).Sum(Flickers);
            Check("Section does not flicker", flickers == 0, $"{flickers} times back within 8 s, in {steady.Count} steady and {swelling.Count} swelling songs");

            Recording intro = Recording.Play(Song.Make(Style.Rock, 120, 60, seed: 11, chordsOnlyFromBar: 0, chordsOnlyUntilBar: 10));
            MusicSection quiet = SectionAt(intro, intro.Song.DrumsReturn), loud = SectionAt(intro, intro.Song.DrumsReturn + 8);
            int breaksHeard = breaks.Count(r => SectionAt(r, r.Song.DrumsReturn) == MusicSection.Calm && SectionAt(r, r.Song.DrumsReturn + 8) == MusicSection.Heavy);
            Check("Section follows the music", loud == MusicSection.Heavy && quiet != MusicSection.Heavy && breaksHeard == breaks.Count,
                $"{loud} 8 s after the drums start, Calm then Heavy around {breaksHeard} of {breaks.Count} parts without drums");
        }

        static MusicSection SectionAt(Recording r, double time) => r.Frames.Last(f => f.Time <= time).Section;

        /// <summary>How often a section came back within 8 seconds of being left.</summary>
        static int Flickers(Recording r)
        {
            var left = new Dictionary<MusicSection, double>();
            int flickers = 0;
            for (int i = 1; i < r.Frames.Count; i++)
            {
                MusicFrame f = r.Frames[i];
                MusicSection before = r.Frames[i - 1].Section;
                if (f.Section == before) continue;
                if (left.TryGetValue(f.Section, out double time) && f.Time - time < 8) flickers++;
                left[before] = f.Time;
            }
            return flickers;
        }

        static bool InRange(float level) => level >= 0f && level <= 1f;

        // ---- Harder music, to show where the limits are ----

        static void BeyondTheContract()
        {
            Console.WriteLine();
            Console.WriteLine("Beyond the contract, for information. These lines do not count as checks:");
            Info("Random rhythms with drums, 68 to 178 BPM", Play(from seed in Enumerable.Range(100, 40) select (Func<Song>)(() => RandomRhythm.Make(seed))));
            Info("Waltzes, 70 to 174 BPM", Play(from tempo in OtherTempos select (Func<Song>)(() => Song.Make(Style.Waltz, tempo, 24))));
            Info("Piano and bass without drums, 70 to 174 BPM", Play(from tempo in OtherTempos select (Func<Song>)(() => Song.Make(Style.NoDrums, tempo, 24))));

            var speech = Play(from seed in Enumerable.Range(1, 8) select (Func<Song>)(() => Song.Speech(30, seed)));
            double share = speech.Average(r => r.Frames.Count(f => !double.IsNaN(f.NextBeatTime)) / (double)r.Frames.Count);
            Console.WriteLine($"info  Speech-like sound without a beat: a beat is claimed {share:P0} of the time");

            Song first = Song.Make(Style.House, 124, 25, seed: 12), second = Song.Make(Style.Rock, 96, 25, seed: 13);
            Recording change = Recording.Play(first.Then(0, second));
            double wrongUntil = change.Frames.Last(f => Math.Abs(f.Tempo - 96) > 3).Time - first.Seconds;
            Console.WriteLine($"info  Song change without a gap, 124 to 96 BPM: new tempo found after {wrongUntil:0.0} s");
        }

        static void Info(string name, List<Recording> songs)
        {
            int right = songs.Count(r => r.TempoError() <= 3 && r.PredictionScore() >= 0.9);
            int octave = songs.Count(r => IsRatio(r, 2) || IsRatio(r, 0.5));
            Console.WriteLine($"info  {name}: {right} of {songs.Count} right, {octave} at half or double tempo");
        }

        static bool IsRatio(Recording r, double ratio) =>
            Math.Abs(r.Frames[r.Frames.Count - 1].Tempo / r.Song.Tempo / ratio - 1) < 0.03;
    }
}
