using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>
    /// Finds the beat in a stream of onset strengths and predicts the next one.
    ///
    /// Search: every candidate tempo is tried by folding the last few seconds on top of themselves,
    /// one beat per layer. At the right tempo the drum hits pile up in one place. One search is
    /// spread over many steps so that no single game frame pays for it. The search can't tell a tempo
    /// from its half or double, so <see cref="BeatJudge"/> decides that.
    ///
    /// Follow: once a beat is known, the hits near the expected beats nudge its timing and tempo,
    /// so the prediction moves smoothly. It is only replaced when another beat fits clearly better
    /// for a while.
    /// </summary>
    internal sealed class BeatTracker
    {
        // Listeners rarely follow a slower or faster beat than this. The range is wider than an octave,
        // so 80 and 160 are both possible answers and have to be told apart.
        const double SlowestTempo = 62, FastestTempo = 195;
        const double TempoStep = 0.005;          // candidates are 0.5% apart
        const int StepsPerSearch = 20;
        const double MemorySeconds = 9.0;        // under the 10 seconds allowed
        const double HalfLifeSeconds = 3.5;      // recent hits count more
        const double FirstSearchSeconds = 3.0;

        // A gentle preference for ordinary tempos. The middle lies between 80 and 160, so neither
        // is favoured.
        const double UsualTempo = 113, UsualTempoSpread = 1.4;     // the spread is in octaves

        const float MidShare = 1.2f, HighShare = 0.25f;            // hats usually play faster than the beat
        const float HalfwayShare = 0.6f, HalfwayScale = 1.166f;    // the scale keeps chance at the same height

        const float ChanceFit = 4f;              // even random noise fits some grid this well
        const float WeakFit = 4.5f;              // below this the beat is being lost
        const float SteadyFit = 5.5f;            // needed to announce a beat
        const double ProofNeeded = 2;            // fit above chance, times seconds, before the first beat
        const double PatienceSeconds = 12;       // how long a lost beat is carried on, for breakdowns

        const double SwitchMargin = 1.15;        // how much better a different beat must fit
        const double SwitchSeconds = 1.0, SwitchSecondsWhenSettled = 2.4;
        const double SettledSeconds = 8;
        const double Stubbornness = 0.7;         // how sure the judge must be to change a settled beat

        // Verses often have half as many drum hits as choruses, though the beat stays the same. So the
        // choice between half and double follows the judge's average opinion over a while. It can be put
        // right once. After that the song keeps its tempo unless the opinion is strong and lasting.
        const double OpinionSeconds = 8, OpinionSecondsLater = 25;
        const double SureOfSecondJump = 2.5;
        const double FirstGuessSeconds = 5;      // a change this early in a song is not held against it
        const double SameSongHabit = 1.5;        // how much a beat found again leans to the tempo before

        const double NearBeatSeconds = 0.06;     // hits this close to a beat adjust it
        const double FaintHitShare = 0.4;        // hits much weaker than usual do not
        const double MostUncertainty = 0.04;     // how much further to look after a part without drums
        const double AverageSeconds = 15;

        readonly double hop;                     // seconds per onset value
        readonly BeatJudge judge;
        readonly int memory;                     // onset values remembered
        readonly float[] onsets;                 // ring buffer
        readonly float[] recent, weight, weighted;  // snapshot, newest first
        readonly float[] folded;                 // the fit at every place within one beat
        readonly double[] periods;               // candidate beat lengths, in hops
        readonly float[] prior;

        long steps;                              // onset values received
        int heard;                               // onset values that can be used, up to memory
        int searchStep;
        int snapshotCount;
        double snapshotTime;
        float mean, deviation;

        Candidate best;                          // of everything tried in this search
        Candidate bestNear;                      // of those close to the current beat
        Candidate rival;                         // a different beat that may take over
        double usualHits;                        // strength of the hits on a typical beat
        double averagePeriod, sinceClearHit, uncertainty;          // seconds
        double proof, rivalSeconds, strongSeconds, weakSeconds, lockedSeconds;
        double opinion, opinionSeconds;          // the judge's average answer, above 0 for the faster beat
        double songPeriod;                       // the beat length this song settled on, or 0
        double songSeconds;                      // since this song's beat was first found
        int jumps;                               // between half and double, after the first guess

        struct Candidate
        {
            public float Fit;
            public double Period;                // seconds
            public double Beat;                  // time of one of its beats
        }

        public BeatTracker(double hopSeconds)
        {
            hop = hopSeconds;
            memory = (int)(MemorySeconds / hop);
            judge = new BeatJudge(hop, memory);
            onsets = new float[memory];
            recent = new float[memory];
            weight = new float[memory];
            weighted = new float[memory];
            for (int i = 0; i < memory; i++) weight[i] = (float)Math.Pow(0.5, i * hop / HalfLifeSeconds);

            int count = (int)(Math.Log(FastestTempo / SlowestTempo) / TempoStep) + 1;
            folded = new float[(int)Math.Ceiling(60 / SlowestTempo / hop) + 1];
            periods = new double[count];
            prior = new float[count];
            for (int i = 0; i < count; i++)
            {
                double tempo = SlowestTempo * Math.Exp(i * TempoStep);
                periods[i] = 60 / tempo / hop;
                double octaves = Math.Log(tempo / UsualTempo, 2) / UsualTempoSpread;
                prior[i] = (float)Math.Exp(-0.5 * octaves * octaves);
            }
            Reset();
        }

        public bool Locked { get; private set; }
        public double Period { get; private set; }

        /// <summary>Time of one beat of the current grid. Others are whole periods away.</summary>
        public double GridBeat { get; private set; }

        /// <summary>How well the current beat fits what was heard lately. Around 4 is chance.</summary>
        public float Fit { get; private set; }

        public void Reset()
        {
            Unlock();
            steps = 0;
        }

        /// <summary>Forgets the song: its beat and everything heard, but not the time.</summary>
        public void Unlock()
        {
            LoseBeat();
            songPeriod = songSeconds = 0;
            jumps = 0;
        }

        /// <summary>Starts looking for the beat again, in what may still be the same song.</summary>
        void LoseBeat()
        {
            Array.Clear(onsets, 0, memory);
            judge.Clear();
            Locked = false;
            Period = 0;
            GridBeat = 0;
            Fit = 0;
            heard = 0;
            searchStep = 0;
            usualHits = sinceClearHit = uncertainty = 0;
            averagePeriod = 0;
            proof = rivalSeconds = strongSeconds = weakSeconds = lockedSeconds = 0;
            opinion = opinionSeconds = 0;
        }

        /// <param name="time">The moment the latest onset values describe.</param>
        public void Add(OnsetDetector latest, double time)
        {
            judge.Add(latest, time);
            onsets[(int)(steps % memory)] = latest.Low + MidShare * latest.Mid + HighShare * latest.High;
            steps++;
            if (heard < memory) heard++;
            if (Locked) lockedSeconds += hop;
            songSeconds += hop;
            if (heard * hop < FirstSearchSeconds) return;

            if (searchStep == 0) TakeSnapshot(time);
            int from = periods.Length * searchStep / StepsPerSearch;
            int to = periods.Length * (searchStep + 1) / StepsPerSearch;
            for (int i = from; i < to; i++) TryPeriod(i);
            if (++searchStep < StepsPerSearch) return;

            searchStep = 0;
            Decide();
            if (Locked) Follow(time, StepsPerSearch * hop);
        }

        void TakeSnapshot(double time)
        {
            snapshotTime = time;
            snapshotCount = heard;
            best = default;
            bestNear = default;

            for (int age = 0; age < snapshotCount; age++)
                recent[age] = Smoothed(age);

            double sum = 0, squares = 0, total = 0;
            for (int age = 0; age < snapshotCount; age++)
            {
                weighted[age] = recent[age] * weight[age];
                total += weight[age];
                sum += weighted[age];
                squares += weighted[age] * recent[age];
            }
            mean = (float)(sum / total);
            deviation = (float)Math.Sqrt(Math.Max(1e-12, squares / total - (double)mean * mean));
        }

        float At(int age)
        {
            if (age < 0 || age >= heard) return 0f;
            return onsets[(int)((steps - 1 - age) % memory)];
        }

        // Blurs over about 20 ms, so hits played slightly early or late still pile up.
        float Smoothed(int age)
        {
            return (3f * At(age) + 2f * (At(age - 1) + At(age + 1)) + At(age - 2) + At(age + 2)) / 9f;
        }

        void TryPeriod(int index)
        {
            double period = periods[index];
            int phases = (int)Math.Ceiling(period);
            float top = 0f, topNear = 0f;
            int topPhase = 0, topNearPhase = 0;

            bool near = Locked && Math.Abs(period * hop / Period - 1) < 0.02;

            for (int phase = 0; phase < phases; phase++)
            {
                float sum = 0f, total = 0f, squares = 0f;
                for (double at = phase + 0.5; at < snapshotCount; at += period)
                {
                    int age = (int)at;
                    float w = weight[age];
                    sum += weighted[age];
                    total += w;
                    squares += w * w;
                }
                // How far above average the hits on this grid are, counting more beats as more proof.
                folded[phase] = (sum / total - mean) / deviation * total / (float)Math.Sqrt(squares);
            }

            for (int phase = 0; phase < phases; phase++)
            {
                // Music divides beats in two, so hits halfway between beats are more proof. This rules
                // out grids that only catch a cross rhythm.
                float halfway = folded[(int)(phase + period / 2) % phases];
                float fit = (folded[phase] + HalfwayShare * halfway) / HalfwayScale;
                if (fit > top)
                {
                    top = fit;
                    topPhase = phase;
                }
                if (near && fit > topNear && Math.Abs(OffGrid(snapshotTime - phase * hop, GridBeat, Period)) < 0.07)
                {
                    topNear = fit;
                    topNearPhase = phase;
                }
            }

            Consider(ref best, top * prior[index], period, topPhase);
            if (near) Consider(ref bestNear, topNear * prior[index], period, topNearPhase);
        }

        void Consider(ref Candidate candidate, float fit, double period, int phase)
        {
            if (fit <= candidate.Fit) return;
            candidate.Fit = fit;
            candidate.Period = period * hop;
            candidate.Beat = snapshotTime - phase * hop;
        }

        /// <summary>Signed distance in seconds from a time to the nearest beat of a grid.</summary>
        static double OffGrid(double time, double beat, double period)
        {
            double beats = (time - beat) / period;
            return (beats - Math.Round(beats)) * period;
        }

        void Decide()
        {
            double elapsed = StepsPerSearch * hop;
            Candidate found = Judged(best);
            if (!Locked)
            {
                Fit = best.Fit;
                // A clear beat is accepted at once. A vague one has to stay the same for longer.
                proof = SameAs(found, rival) ? proof + (best.Fit - ChanceFit) * elapsed : 0;
                rival = found;
                if (best.Fit >= SteadyFit && proof >= ProofNeeded) LockTo(found);
                return;
            }

            Fit = bestNear.Fit;
            if (Fit >= SteadyFit) strongSeconds += elapsed;
            weakSeconds = Fit < WeakFit ? weakSeconds + elapsed : 0;
            // The longer a beat was clear, the longer it is carried on, for quiet parts without drums.
            if (weakSeconds > Math.Min(PatienceSeconds, 2 + strongSeconds))
            {
                LoseBeat();
                return;
            }

            var current = new Candidate { Period = Period, Beat = GridBeat };
            bool better = best.Fit >= SteadyFit && !SameAs(found, current)
                && (Related(found, current) || best.Fit > bestNear.Fit * SwitchMargin);
            if (!better)
            {
                rivalSeconds = 0;
                return;
            }
            rivalSeconds = SameAs(found, rival) ? rivalSeconds + elapsed : 0;
            rival = found;
            bool settled = lockedSeconds > SettledSeconds && Fit >= WeakFit;
            if (rivalSeconds >= (settled ? SwitchSecondsWhenSettled : SwitchSeconds)) LockTo(found);
        }

        /// <summary>The same hits, but with the judge's opinion on which of them are the beats.</summary>
        Candidate Judged(Candidate candidate)
        {
            if (candidate.Fit <= 0) return candidate;
            double stubbornness = Stubbornness * Math.Min(1, lockedSeconds / SettledSeconds);

            bool canBeFaster = candidate.Period / 2 >= 60 / FastestTempo;
            bool canBeSlower = candidate.Period * 2 <= 60 / SlowestTempo;
            if (canBeFaster || canBeSlower)
            {
                double slow = canBeFaster ? candidate.Period : candidate.Period * 2;
                double doubt = judge.TwiceAsFast(candidate.Beat, slow);
                if (Locked && Related(candidate, new Candidate { Period = Period }))
                    candidate.Period = Faster(doubt, Period < slow * 0.75, stubbornness) ? slow / 2 : slow;
                else
                {
                    if (Locked) doubt += Period < slow * 0.75 ? stubbornness : -stubbornness;
                    else if (songPeriod > 0 && Related(candidate, new Candidate { Period = songPeriod }))
                        doubt += songPeriod < slow * 0.75 ? SameSongHabit : -SameSongHabit;
                    candidate.Period = doubt > 0 ? slow / 2 : slow;
                }
            }

            double onBeat = judge.OnTheBeat(candidate.Beat, candidate.Period);
            if (Locked && Math.Abs(candidate.Period / Period - 1) < 0.03)
                onBeat += Math.Abs(OffGrid(candidate.Beat, GridBeat, Period)) < Period / 4 ? stubbornness : -stubbornness;
            if (onBeat < 0) candidate.Beat += candidate.Period / 2;
            return candidate;
        }

        /// <summary>Whether the beat should be the faster one of half and double, given what it is now.</summary>
        bool Faster(double doubt, bool isFaster, double stubbornness)
        {
            double elapsed = StepsPerSearch * hop;
            opinionSeconds = Math.Min(jumps == 0 ? OpinionSeconds : OpinionSecondsLater, opinionSeconds + elapsed);
            opinion += (doubt - opinion) * elapsed / opinionSeconds;
            double against = isFaster ? -opinion : opinion;
            bool jump = jumps == 0 ? against > stubbornness
                : jumps == 1 && opinionSeconds >= OpinionSecondsLater && against > SureOfSecondJump;
            return jump ? !isFaster : isFaster;
        }

        /// <summary>True when one grid has the same, half or double the tempo of the other.</summary>
        static bool Related(Candidate a, Candidate b)
        {
            double ratio = a.Period > b.Period ? a.Period / b.Period : b.Period / a.Period;
            return ratio < 1.03 || Math.Abs(ratio / 2 - 1) < 0.03;
        }

        static bool SameAs(Candidate a, Candidate b)
        {
            return b.Period > 0 && Math.Abs(a.Period / b.Period - 1) < 0.03
                && Math.Abs(OffGrid(a.Beat, b.Beat, b.Period)) < 0.06;
        }

        void LockTo(Candidate candidate)
        {
            bool sameSong = songPeriod > 0 && Related(candidate, new Candidate { Period = songPeriod });
            if (!sameSong)
            {
                jumps = 0;
                songSeconds = 0;
            }
            else if (Math.Abs(candidate.Period / songPeriod - 1) > 0.3)
            {
                if (songSeconds > FirstGuessSeconds) jumps++;
                opinionSeconds = 0;
            }
            songPeriod = candidate.Period;
            Locked = true;
            Period = candidate.Period;
            GridBeat = candidate.Beat;
            Fit = candidate.Fit;
            usualHits = sinceClearHit = uncertainty = 0;
            averagePeriod = Period;
            proof = rivalSeconds = strongSeconds = weakSeconds = lockedSeconds = 0;
        }

        // Fits a straight line through the hits near each expected beat: its height is how late the
        // grid is, and its slope is how wrong the tempo is.
        void Follow(double time, double elapsed)
        {
            double latest = GridBeat + Math.Floor((time - GridBeat) / Period) * Period;
            double near = Math.Min(NearBeatSeconds + uncertainty, Period / 4);
            int reach = (int)Math.Round(near / hop);

            double sw = 0, sk = 0, skk = 0, sd = 0, skd = 0, all = 0;
            sinceClearHit += elapsed;
            for (int k = 0; ; k++)
            {
                double age = (time - (latest - k * Period)) / hop;
                int centre = (int)Math.Round(age);
                if (centre + reach >= heard) break;
                double hits = 0, late = 0;
                for (int i = -reach; i <= reach; i++)
                {
                    double off = (age - (centre + i)) * hop;       // positive when after the beat
                    double w = Math.Max(0, 1 - Math.Abs(off) / (near + hop)) * Math.Max(0, At(centre + i) - mean);
                    hits += w;
                    late += w * off;
                }
                all += weight[centre];
                if (hits <= usualHits * FaintHitShare) continue;
                sinceClearHit = Math.Min(sinceClearHit, age * hop);
                double trust = hits * weight[centre];
                sw += trust;
                sk -= trust * k;
                skk += trust * k * k;
                sd += trust * (late / hits);
                skd -= trust * k * (late / hits);
            }

            // In a part without drums there is nothing to follow. Carry on at the song's average
            // tempo, and get ready to look further around the beat when the drums return.
            if (sinceClearHit > 2 * NearBeatSeconds + 2 * Period)
            {
                uncertainty = Math.Min(MostUncertainty, uncertainty + 0.005 * elapsed);
                GridBeat = latest;
                Period += (averagePeriod - Period) * 0.2;
                return;
            }
            uncertainty = Math.Max(0, uncertainty - 0.02 * elapsed);
            if (sw <= 0) return;
            if (usualHits <= 0) usualHits = sw / all;
            else if (Fit >= SteadyFit) usualHits += (sw / all - usualHits) * 0.1;

            // Some doubt, so that a few stray hits cannot bend the grid.
            double expected = usualHits * all;
            double a = sw + expected * 0.05, d = skk + expected * 4;
            double determinant = a * d - sk * sk;
            double lateBy = (sd * d - sk * skd) / determinant;
            double slower = (a * skd - sk * sd) / determinant;

            GridBeat = latest + Limit(lateBy * 0.5, 0.01 + uncertainty);
            Period += Limit(slower * 0.5, Period * 0.005);
            Period = Math.Max(60 / FastestTempo, Math.Min(60 / SlowestTempo, Period));
            averagePeriod += (Period - averagePeriod) * elapsed / AverageSeconds;
        }

        static double Limit(double value, double most)
        {
            return Math.Max(-most, Math.Min(most, value));
        }
    }
}
