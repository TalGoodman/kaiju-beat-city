using System;
using KaijuBeatCity.Analysis;
using KaijuBeatCity.Listening;
using Unity.Cinemachine;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    public enum RoundState
    {
        Title,
        WaitingForMusic,
        Countdown,
        Playing,
        Won,
        Lost
    }

    /// <summary>Runs one round from start to results. It is the only owner of score, combo and health.</summary>
    public sealed class RoundController : MonoBehaviour
    {
        public const float FullHealth = 100f;
        public const float RageSeconds = 8f;
        public const float LongestBreakSeconds = 60f;
        // The next break has to charge for as long as the last one took, but at least this long.
        const float ShortestRechargeSeconds = 10f;
        // A built-in song has really ended when its clip has, so it needs no long wait for silence.
        const float SongTailSeconds = 1f;
        // Music that plays in a loop never goes quiet, so a round also has a time limit.
        public const float LongestRoundSeconds = 300f;

        public const float BeatWindow = 0.12f;
        const float PressGapSeconds = 0.15f;
        const float WaitForBeatSeconds = 10f;
        const int CountdownBeats = 4;
        const float TrampleDamagePerSecond = 80f;
        const float HurtGapSeconds = 0.4f;
        // After an off-beat smash a press sooner than this many beats is weak too, so hammering Space never pays.
        const float RecoveryBeats = 0.55f;
        // A round ended after a few seconds is ranked as if it had lasted this long.
        const float ShortestRankedSeconds = 30f;
        const float LandmarkAhead = 215f;
        const float LandmarkReach = 11f;
        // Walking alone wrecks things too, but it must not earn a rank.
        const float WalkingShare = 0.3f;
        // Combos up to this one heal more and more, so good rhythm alone can carry you through a song.
        const int HealingCombo = 16;
        const float ShakeWhenReduced = 0.3f;
        const float ChestHeight = 5f;
        const string ListenMode = "listen";

        [SerializeField] MusicFeed music;
        [SerializeField] SongPlayer songs;
        [SerializeField] SongList songList;
        [SerializeField] Kaiju kaiju;
        [SerializeField] City city;
        [SerializeField] Army army;
        [SerializeField] Debris debris;
        [SerializeField] Shockwaves shockwaves;
        [SerializeField] LaserBreath laser;
        [SerializeField] CinemachineImpulseSource shake;

        [Header("Smash")]
        [SerializeField] float fullRadius = 11f;
        [SerializeField] float fullDamage = 100f;
        [SerializeField] float weakRadius = 6f;
        [SerializeField] float weakDamage = 30f;
        [SerializeField] float reachAhead = 6f;
        [SerializeField] float healPerFullHit = 1f, healAtFullCombo = 3f;

        [Header("Laser breath")]
        [SerializeField] float laserRange = 72f;
        [SerializeField] float laserSide = 26f;
        [SerializeField] float laserGapSeconds = 6f, laserRageGapSeconds = 2.5f;
        [SerializeField, Range(0f, 1f)] float laserLevel = 0.6f, laserJump = 0.18f;

        [Header("Rank: destruction per minute")]
        [SerializeField] float rankS = 680f;
        [SerializeField] float rankA = 450f, rankB = 280f, rankC = 140f;

        static readonly Color StepColor = new Color32(70, 200, 255, 255);
        static readonly Color FullColor = new Color32(255, 184, 48, 255);
        static readonly Color RageColor = new Color32(255, 80, 50, 255);
        static readonly Color WeakColor = new Color32(90, 90, 130, 255);

        GameInput input;
        float sinceSmash, sinceHurt, sinceLaser, waited, usualMid, breakTook, rechargeTime;
        Transform eye;
        int countdownStart, resumedFrame = -1;
        bool landmarkPlaced, missed;
        Vector3 landmark;

        public RoundState State { get; private set; } = RoundState.Title;
        public float Health { get; private set; } = FullHealth;
        public float Destruction { get; private set; }
        public float Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public float Seconds { get; private set; }

        /// <summary>Until the round ends by itself: the time limit, or the end of a built-in song if that comes first.</summary>
        public float SecondsLeft
        {
            get
            {
                float limit = LongestRoundSeconds - Seconds;
                return Mathf.Max(0f, Song != null ? Mathf.Min(limit, Song.Clip.length - (float)songs.Position) : limit);
            }
        }

        /// <summary>Seconds of rage mode left.</summary>
        public float RageLeft { get; private set; }

        /// <summary>Seconds of Commercial Break left.</summary>
        public float BreakLeft { get; private set; }
        public bool OnBreak { get; private set; }

        /// <summary>Seconds until the next Commercial Break can start.</summary>
        public float BreakRecharge { get; private set; }

        /// <summary>From 0, just after a break, to 1 when the next one is ready.</summary>
        public float BreakCharge => BreakRecharge > 0f ? 1f - BreakRecharge / rechargeTime : 1f;

        /// <summary>How long the player has been waiting without any music.</summary>
        public float WaitedForMusic { get; private set; }

        /// <summary>A page such as Settings is open, and Escape closes that instead of pausing.</summary>
        public bool PageOpen { get; set; }
        public MusicFeed Music => music;
        public SongList Songs => songList;

        /// <summary>The built-in song of this round. Null when the game listens to the computer.</summary>
        public SongList.Song Song { get; private set; }

        public bool Paused { get; private set; }

        /// <summary>The results screen says so.</summary>
        public bool NewBest { get; private set; }

        /// <summary>Each built-in song has its own best score. Listen mode has one for all music.</summary>
        public int Best => GameSettings.Best(Song != null ? Song.Title : ListenMode);

        public float Multiplier => (1f + Mathf.Min(Combo, 30) * 0.1f) * (RageLeft > 0f ? 2f : 1f);
        public float DestructionPerMinute => Destruction * 60f / Mathf.Max(Seconds, ShortestRankedSeconds);
        public int CountdownNumber => CountdownBeats - 1 - (music.Beat.Index - countdownStart);

        /// <summary>On the beat or not, and by how many seconds. Negative is early.</summary>
        public event Action<bool, float> Smashed;
        public event Action Hurt, Stepped, Raged, LaserFired, ShotFired, BreakStarted, BreakEnded, BreakRefused, Started, Ended;

        /// <summary>How much fell in one hit.</summary>
        public event Action<float> Wrecked;

        public string Rank
        {
            get
            {
                float rate = DestructionPerMinute;
                return rate >= rankS ? "S" : rate >= rankA ? "A" : rate >= rankB ? "B" : rate >= rankC ? "C" : "D";
            }
        }

        void Awake()
        {
            input = new GameInput();
            army.Fired += () => ShotFired?.Invoke();
        }

        void Start()
        {
            eye = Camera.main.transform;
            ResetWorld(true);
        }

        void OnDestroy()
        {
            input.Dispose();
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (input.Pause.WasPressedThisFrame() && !PageOpen && State != RoundState.Title && State != RoundState.Won && State != RoundState.Lost)
            {
                SetPaused(!Paused);
            }
            // The key that chose "Carry on" must not also end the round or smash.
            if (Paused || Time.frameCount <= resumedFrame + 1)
            {
                return;
            }
            float deltaTime = Time.deltaTime;
            switch (State)
            {
                case RoundState.WaitingForMusic:
                    WaitForMusic(deltaTime);
                    break;
                case RoundState.Countdown:
                    CountDown();
                    break;
                case RoundState.Playing:
                    Play(deltaTime);
                    break;
                case RoundState.Won:
                case RoundState.Lost:
                    if (input.Restart.WasPressedThisFrame())
                    {
                        StartRound(Song);
                    }
                    break;
            }
            kaiju.Pose(music.Beat, music.SongTime, State == RoundState.Playing, music.Frame, deltaTime);
            Vector3 chest = kaiju.Position + Vector3.up * (ChestHeight * kaiju.Size);
            city.Tick(kaiju.Position, eye.position, chest, deltaTime);
            debris.KeepClear(eye.position, chest);
        }

        /// <param name="song">A built-in song, or null to listen to the computer.</param>
        public void StartRound(SongList.Song song)
        {
            songs.Stop();
            Song = song;
            if (song != null)
            {
                music.ListenTo(songs, song.Clip.frequency);
                songs.Load(song.Clip);
            }
            else
            {
                music.ListenToComputer();
            }
            ResetWorld(false);
            State = RoundState.WaitingForMusic;
        }

        public void SetPaused(bool paused)
        {
            if (Paused && !paused)
            {
                resumedFrame = Time.frameCount;
            }
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            songs.Pause(paused);
        }

        public void ShowTitle()
        {
            SetPaused(false);
            songs.Stop();
            music.ListenToComputer();
            ResetWorld(true);
            State = RoundState.Title;
        }

        void ResetWorld(bool forTitle)
        {
            Health = FullHealth;
            Destruction = Score = Seconds = waited = RageLeft = BreakLeft = BreakRecharge = WaitedForMusic = usualMid = 0f;
            Combo = BestCombo = 0;
            OnBreak = NewBest = landmarkPlaced = false;
            sinceSmash = sinceHurt = 1f;
            missed = false;
            sinceLaser = 0f;
            music.HoldTempo = false;
            kaiju.Place(Vector3.zero);
            laser.Stop();
            debris.Clear();
            army.Clear();
            city.Clear(forTitle);
            city.Extend(0f, music.Frame.Section);
        }

        void WaitForMusic(float deltaTime)
        {
            if (Song != null && !songs.Playing && songs.Ready)
            {
                songs.Play();
            }
            if (!music.Hearing)
            {
                WaitedForMusic += deltaTime;
                return;
            }
            WaitedForMusic = 0f;
            waited += deltaTime;
            if (music.Frame.Tempo > 0f || waited >= WaitForBeatSeconds)
            {
                countdownStart = music.Beat.Index;
                State = RoundState.Countdown;
            }
        }

        void CountDown()
        {
            if (music.SilentSeconds >= MusicFeed.SongOverSeconds)
            {
                waited = 0f;
                State = RoundState.WaitingForMusic;
            }
            else if (CountdownNumber < 0)
            {
                State = RoundState.Playing;
                kaiju.Roar(0.7f);
                Started?.Invoke();
            }
        }

        void Play(float deltaTime)
        {
            Seconds += deltaTime;
            sinceSmash += deltaTime;
            sinceHurt += deltaTime;
            TickBreak(deltaTime);
            TickRage(deltaTime);

            // Pushing through a building is slow and worth little.
            Wreckage trampled = city.Damage(kaiju.Position, kaiju.Radius, TrampleDamagePerSecond * kaiju.Size * deltaTime, false);
            Earn(trampled, WalkingShare);
            Earn(army.Damage(kaiju.Position, kaiju.Radius + 1f), 1f);

            MeetLandmark();
            kaiju.Walk(input.Steer.ReadValue<float>(), city.Touches(kaiju.Position, kaiju.Radius), music.Beat, deltaTime);
            city.Extend(kaiju.Position.z, music.Frame.Section);

            if (music.Beat.BeatNow)
            {
                Step();
            }
            if (input.Smash.WasPressedThisFrame() && sinceSmash >= PressGapSeconds)
            {
                Smash();
            }
            TickLaser(deltaTime);
            army.HoldFire = OnBreak;
            TakeDamage(army.Tick(kaiju, Seconds, music.Frame.Section, deltaTime));
            FinishIfOver();
        }

        void FinishIfOver()
        {
            // Between two adverts it can be quiet for a while. A built-in song has none, and just ends.
            bool songOver = Song != null
                ? !songs.Playing && music.SilentSeconds >= SongTailSeconds
                : music.SilentSeconds >= MusicFeed.SongOverSeconds && !OnBreak;
            if (Health <= 0f)
            {
                Finish(RoundState.Lost);
            }
            else if (songOver)
            {
                Seconds = Mathf.Max(0f, Seconds - music.SilentSeconds);
                Finish(RoundState.Won);
            }
            else if (Seconds >= LongestRoundSeconds || input.EndRound.WasPressedThisFrame() && !GameInput.AltHeld)
            {
                Finish(RoundState.Won);
            }
        }

        void Finish(RoundState result)
        {
            State = result;
            // The goal is to survive, so only a round you survive can be your best.
            NewBest = result == RoundState.Won && GameSettings.Record(Song != null ? Song.Title : ListenMode, Mathf.RoundToInt(Score));
            songs.Stop();
            RageLeft = 0f;
            kaiju.Raging = false;
            laser.Stop();
            EndBreak();
            Ended?.Invoke();
        }

        void TickBreak(float deltaTime)
        {
            BreakRecharge = Mathf.Max(0f, BreakRecharge - deltaTime);
            breakTook += deltaTime;
            if (input.Break.WasPressedThisFrame())
            {
                if (OnBreak)
                {
                    EndBreak();
                    return;
                }
                if (BreakRecharge > 0f)
                {
                    BreakRefused?.Invoke();
                    return;
                }
                OnBreak = true;
                breakTook = 0f;
                BreakLeft = LongestBreakSeconds;
                music.HoldTempo = true;
                city.StartBreak(kaiju.Position.z);
                kaiju.Roar(1f);
                Shake(0.6f);
                BreakStarted?.Invoke();
            }
            else if (OnBreak)
            {
                BreakLeft -= deltaTime;
                if (BreakLeft <= 0f)
                {
                    EndBreak();
                }
            }
        }

        void EndBreak()
        {
            if (!OnBreak)
            {
                return;
            }
            OnBreak = false;
            BreakLeft = 0f;
            BreakRecharge = rechargeTime = Mathf.Max(ShortestRechargeSeconds, breakTook);
            music.HoldTempo = false;
            city.EndBreak();
            BreakEnded?.Invoke();
        }

        /// <summary>
        /// A built-in song's biggest drop is known. The tallest tower goes up where the kaiju will be by then,
        /// and the kaiju hurries or slows down a little to get there on time.
        /// </summary>
        void MeetLandmark()
        {
            double left = Song != null ? songs.BiggestDrop - songs.Position : double.NaN;
            city.LandmarkHolds = left > BeatWindow;
            if (!(left > 0))
            {
                kaiju.Pace = 1f;
                return;
            }
            if (!landmarkPlaced)
            {
                float ahead = kaiju.UsualSpeed * (float)left + LandmarkReach;
                if (kaiju.UsualSpeed > 0f && ahead < LandmarkAhead)
                {
                    landmarkPlaced = true;
                    landmark = city.PlaceLandmark(kaiju.Position + Vector3.forward * ahead);
                }
                return;
            }
            float needed = (landmark.z - LandmarkReach - kaiju.Position.z) / Mathf.Max((float)left, 0.1f);
            kaiju.Pace = Mathf.Clamp(needed / kaiju.UsualSpeed, 0.75f, 1.5f);
        }

        void TickRage(float deltaTime)
        {
            // An advert that suddenly gets loud is not a drop.
            if (music.Frame.Drop && !OnBreak)
            {
                RageLeft = RageSeconds;
                kaiju.Roar(1.1f);
                shockwaves.Send(kaiju.Position, 34f, 3f, RageColor, 1.1f);
                Shake(1f);
                if (city.Landmark != null && Vector3.Distance(city.Landmark.Home, kaiju.Position) < laserRange)
                {
                    sinceLaser = 0f;
                    laser.Fire(city.Landmark);
                    LaserFired?.Invoke();
                }
                Raged?.Invoke();
            }
            RageLeft = Mathf.Max(0f, RageLeft - deltaTime);
            kaiju.Raging = RageLeft > 0f;
        }

        void TickLaser(float deltaTime)
        {
            float mid = music.Frame.Mid;
            sinceLaser += deltaTime;
            float gap = RageLeft > 0f ? laserRageGapSeconds : laserGapSeconds;
            bool peak = mid > laserLevel && mid > usualMid + laserJump;
            if (peak && !laser.Firing && sinceLaser >= gap)
            {
                Building target = city.NearestTall(kaiju.Position, laserRange, laserSide);
                if (target != null)
                {
                    sinceLaser = 0f;
                    laser.Fire(target);
                    LaserFired?.Invoke();
                }
            }
            usualMid = Mathf.Lerp(usualMid, mid, 1f - Mathf.Exp(-0.8f * deltaTime));
            Earn(laser.Tick(deltaTime), 1f);
        }

        void Step()
        {
            float bass = music.Frame.Bass;
            float radius = (3.5f + 4.5f * bass) * kaiju.Size;
            Earn(city.Damage(kaiju.Position, radius, 8f + 14f * bass, false), WalkingShare);
            shockwaves.Send(kaiju.Position, radius + 1f, 0.7f + bass, RageLeft > 0f ? RageColor : StepColor, 0.2f + 0.5f * bass);
            Shake(0.12f + 0.2f * bass);
            Vector3 foot = kaiju.Position + new Vector3(music.Beat.Index % 2 == 0 ? 1.7f : -1.7f, 0.4f, 0.5f);
            debris.Puff(foot, 2.6f + 1.5f * bass, Vector3.up);
            Stepped?.Invoke();
        }

        void Smash()
        {
            bool recovering = missed && sinceSmash < RecoveryBeats * music.Beat.Interval;
            sinceSmash = 0f;
            bool onBeat = music.Beat.TryHit(music.SongTime, BeatWindow, out float error) && !recovering;
            missed = !onBeat;
            Combo = onBeat ? Combo + 1 : 0;
            BestCombo = Mathf.Max(BestCombo, Combo);

            Vector3 center = kaiju.Position + Vector3.forward * reachAhead;
            float radius = (onBeat ? fullRadius : weakRadius) * kaiju.Size;
            Wreckage wreckage = city.Damage(center, radius, onBeat ? fullDamage : weakDamage, true);
            wreckage.Add(army.Damage(center, radius));
            Earn(wreckage, 1f);
            if (onBeat && wreckage.Count > 0)
            {
                float heal = Mathf.Lerp(healPerFullHit, healAtFullCombo, Combo / (float)HealingCombo);
                Health = Mathf.Min(FullHealth, Health + heal);
            }

            kaiju.Slam(onBeat);
            shockwaves.Send(center, radius, onBeat ? 2.8f : 0.8f, !onBeat ? WeakColor : RageLeft > 0f ? RageColor : FullColor, onBeat ? 0.9f : 0.2f);
            Shake(onBeat ? 0.55f + Mathf.Min(0.6f, wreckage.Value * 0.02f) : 0.15f);
            if (onBeat)
            {
                debris.Burst(center, 3f, 6);
                debris.Spark(center + Vector3.up, 8, 10f);
            }
            Smashed?.Invoke(onBeat, error);
        }

        // A shaking picture makes bright windows flicker too, so "Reduce flashing" calms it.
        void Shake(float force)
        {
            shake.GenerateImpulse(force * (GameSettings.ReduceFlashing ? ShakeWhenReduced : 1f));
        }

        void Earn(Wreckage wreckage, float share)
        {
            if (wreckage.Count == 0)
            {
                return;
            }
            Destruction += wreckage.Value * share;
            Score += wreckage.Points * share * Multiplier * 100f;
            Wrecked?.Invoke(wreckage.Value);
        }

        void TakeDamage(float damage)
        {
            if (damage <= 0f || sinceHurt < HurtGapSeconds)
            {
                return;
            }
            sinceHurt = 0f;
            Health = Mathf.Max(0f, Health - damage);
            kaiju.ShowHurt();
            Shake(0.7f);
            Hurt?.Invoke();
        }
    }
}
