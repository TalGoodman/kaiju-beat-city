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

        const float BeatWindow = 0.12f;
        const float PressGapSeconds = 0.15f;
        const float LongestRoundSeconds = 600f;
        const float WaitForBeatSeconds = 10f;
        const int CountdownBeats = 4;
        const float TrampleDamagePerSecond = 80f;
        const float HurtGapSeconds = 0.4f;
        // A round ended after a few seconds is ranked as if it had lasted this long.
        const float ShortestRankedSeconds = 30f;

        [SerializeField] MusicFeed music;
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
        [SerializeField] float healPerFullHit = 1f;

        [Header("Laser breath")]
        [SerializeField] float laserRange = 72f;
        [SerializeField] float laserSide = 26f;
        [SerializeField] float laserGapSeconds = 6f, laserRageGapSeconds = 2.5f;
        [SerializeField, Range(0f, 1f)] float laserLevel = 0.6f, laserJump = 0.18f;

        [Header("Rank: destruction per minute")]
        [SerializeField] float rankS = 680f;
        [SerializeField] float rankA = 430f, rankB = 250f, rankC = 120f;

        static readonly Color StepColor = new Color32(70, 200, 255, 255);
        static readonly Color FullColor = new Color32(255, 184, 48, 255);
        static readonly Color RageColor = new Color32(255, 80, 50, 255);
        static readonly Color WeakColor = new Color32(90, 90, 130, 255);

        GameInput input;
        float sinceSmash, sinceHurt, sinceLaser, waited, usualMid;
        int countdownStart;

        public RoundState State { get; private set; } = RoundState.Title;
        public float Health { get; private set; } = FullHealth;
        public float Destruction { get; private set; }
        public float Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public float Seconds { get; private set; }

        /// <summary>Seconds of rage mode left.</summary>
        public float RageLeft { get; private set; }

        /// <summary>Seconds of Commercial Break left.</summary>
        public float BreakLeft { get; private set; }
        public bool OnBreak { get; private set; }
        public MusicFeed Music => music;

        public float Multiplier => (1f + Mathf.Min(Combo, 30) * 0.1f) * (RageLeft > 0f ? 2f : 1f);
        public float DestructionPerMinute => Destruction * 60f / Mathf.Max(Seconds, ShortestRankedSeconds);
        public int CountdownNumber => CountdownBeats - 1 - (music.Beat.Index - countdownStart);

        /// <summary>On the beat or not, and by how many seconds. Negative is early.</summary>
        public event Action<bool, float> Smashed;
        public event Action Hurt, Stepped, Raged, LaserFired, BreakStarted, BreakEnded, Started, Ended;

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
        }

        void Start()
        {
            ResetWorld();
        }

        void OnDestroy()
        {
            input.Dispose();
        }

        void Update()
        {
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
                        StartRound();
                    }
                    break;
            }
            kaiju.Pose(music.Beat, music.SongTime, State == RoundState.Playing, music.Frame, deltaTime);
            city.Tick(kaiju.Position, deltaTime);
        }

        public void StartRound()
        {
            ResetWorld();
            State = RoundState.WaitingForMusic;
        }

        public void ShowTitle()
        {
            ResetWorld();
            State = RoundState.Title;
        }

        void ResetWorld()
        {
            Health = FullHealth;
            Destruction = Score = Seconds = waited = RageLeft = BreakLeft = usualMid = 0f;
            Combo = BestCombo = 0;
            OnBreak = false;
            sinceSmash = sinceHurt = 1f;
            sinceLaser = 0f;
            music.HoldTempo = false;
            kaiju.Place(Vector3.zero);
            laser.Stop();
            debris.Clear();
            army.Clear();
            city.Clear();
            city.Extend(0f, music.Frame.Section);
        }

        void WaitForMusic(float deltaTime)
        {
            if (!music.Hearing)
            {
                return;
            }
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

            // Pushing through a building is slow and worth half.
            Wreckage trampled = city.Damage(kaiju.Position, kaiju.Radius, TrampleDamagePerSecond * kaiju.Size * deltaTime, false);
            Earn(trampled, 0.5f);
            Earn(army.Damage(kaiju.Position, kaiju.Radius + 1f), 1f);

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
            bool songOver = music.SilentSeconds >= MusicFeed.SongOverSeconds && !OnBreak;
            if (Health <= 0f)
            {
                Finish(RoundState.Lost);
            }
            else if (songOver)
            {
                Seconds = Mathf.Max(0f, Seconds - music.SilentSeconds);
                Finish(RoundState.Won);
            }
            else if (Seconds >= LongestRoundSeconds || input.EndRound.WasPressedThisFrame())
            {
                Finish(RoundState.Won);
            }
        }

        void Finish(RoundState result)
        {
            State = result;
            RageLeft = 0f;
            kaiju.Raging = false;
            laser.Stop();
            EndBreak();
            Ended?.Invoke();
        }

        void TickBreak(float deltaTime)
        {
            if (input.Break.WasPressedThisFrame())
            {
                if (OnBreak)
                {
                    EndBreak();
                    return;
                }
                OnBreak = true;
                BreakLeft = LongestBreakSeconds;
                music.HoldTempo = true;
                city.StartBreak(kaiju.Position.z);
                kaiju.Roar(1f);
                shake.GenerateImpulse(0.6f);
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
            music.HoldTempo = false;
            city.EndBreak();
            BreakEnded?.Invoke();
        }

        void TickRage(float deltaTime)
        {
            // An advert that suddenly gets loud is not a drop.
            if (music.Frame.Drop && !OnBreak)
            {
                RageLeft = RageSeconds;
                kaiju.Roar(1.1f);
                shockwaves.Send(kaiju.Position, 34f, 3f, RageColor, 1.1f);
                shake.GenerateImpulse(1f);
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
            Earn(city.Damage(kaiju.Position, radius, 8f + 14f * bass, false), 0.5f);
            shockwaves.Send(kaiju.Position, radius + 1f, 0.7f + bass, RageLeft > 0f ? RageColor : StepColor, 0.2f + 0.5f * bass);
            shake.GenerateImpulse(0.12f + 0.2f * bass);
            Vector3 foot = kaiju.Position + new Vector3(music.Beat.Index % 2 == 0 ? 1.7f : -1.7f, 0.4f, 0.5f);
            debris.Puff(foot, 2.6f + 1.5f * bass, Vector3.up);
            Stepped?.Invoke();
        }

        void Smash()
        {
            sinceSmash = 0f;
            bool onBeat = music.Beat.TryHit(music.SongTime, BeatWindow, out float error);
            Combo = onBeat ? Combo + 1 : 0;
            BestCombo = Mathf.Max(BestCombo, Combo);

            Vector3 center = kaiju.Position + Vector3.forward * reachAhead;
            float radius = (onBeat ? fullRadius : weakRadius) * kaiju.Size;
            Wreckage wreckage = city.Damage(center, radius, onBeat ? fullDamage : weakDamage, true);
            wreckage.Add(army.Damage(center, radius));
            Earn(wreckage, 1f);
            if (onBeat && wreckage.Count > 0)
            {
                Health = Mathf.Min(FullHealth, Health + healPerFullHit);
            }

            kaiju.Slam(onBeat);
            shockwaves.Send(center, radius, onBeat ? 2.8f : 0.8f, !onBeat ? WeakColor : RageLeft > 0f ? RageColor : FullColor, onBeat ? 0.9f : 0.2f);
            shake.GenerateImpulse(onBeat ? 0.55f + Mathf.Min(0.6f, wreckage.Value * 0.02f) : 0.15f);
            if (onBeat)
            {
                debris.Burst(center, 3f, 6);
                debris.Spark(center + Vector3.up, 8, 10f);
            }
            Smashed?.Invoke(onBeat, error);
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
            shake.GenerateImpulse(0.7f);
            Hurt?.Invoke();
        }
    }
}
