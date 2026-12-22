using System;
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
        [SerializeField] Shockwaves shockwaves;
        [SerializeField] CinemachineImpulseSource shake;

        [Header("Smash")]
        [SerializeField] float fullRadius = 11f;
        [SerializeField] float fullDamage = 100f;
        [SerializeField] float weakRadius = 6f;
        [SerializeField] float weakDamage = 30f;
        [SerializeField] float reachAhead = 6f;
        [SerializeField] float healPerFullHit = 1f;

        [Header("Rank: destruction per minute")]
        [SerializeField] float rankS = 680f;
        [SerializeField] float rankA = 430f, rankB = 250f, rankC = 120f;

        static readonly Color StepColor = new Color32(150, 110, 255, 255);
        static readonly Color FullColor = new Color32(255, 184, 48, 255);
        static readonly Color WeakColor = new Color32(120, 120, 150, 255);

        GameInput input;
        float sinceSmash, sinceHurt, waited;
        int countdownStart;

        public RoundState State { get; private set; } = RoundState.Title;
        public float Health { get; private set; } = FullHealth;
        public float Destruction { get; private set; }
        public float Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public float Seconds { get; private set; }
        public MusicFeed Music => music;

        public float Multiplier => 1f + Mathf.Min(Combo, 30) * 0.1f;
        public float DestructionPerMinute => Destruction * 60f / Mathf.Max(Seconds, ShortestRankedSeconds);
        public int CountdownNumber => CountdownBeats - 1 - (music.Beat.Index - countdownStart);

        /// <summary>On the beat or not, and by how many seconds. Negative is early.</summary>
        public event Action<bool, float> Smashed;
        public event Action Hurt;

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
                case RoundState.Title:
                    if (input.Smash.WasPressedThisFrame() || input.EndRound.WasPressedThisFrame())
                    {
                        StartRound();
                    }
                    break;
                case RoundState.WaitingForMusic:
                    WaitForMusic(deltaTime);
                    break;
                case RoundState.Countdown:
                    CountDown();
                    break;
                case RoundState.Playing:
                    Play(deltaTime);
                    break;
                default:
                    if (input.Restart.WasPressedThisFrame())
                    {
                        StartRound();
                    }
                    break;
            }
            kaiju.Pose(music.Beat, music.SongTime, State == RoundState.Playing, deltaTime);
            city.Tick(kaiju.Position.z, deltaTime);
        }

        public void StartRound()
        {
            ResetWorld();
            State = RoundState.WaitingForMusic;
        }

        void ResetWorld()
        {
            Health = FullHealth;
            Destruction = Score = Seconds = waited = 0f;
            Combo = BestCombo = 0;
            sinceSmash = sinceHurt = 1f;
            kaiju.Place(Vector3.zero);
            army.Clear();
            city.Clear(0f);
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
            }
        }

        void Play(float deltaTime)
        {
            Seconds += deltaTime;
            sinceSmash += deltaTime;
            sinceHurt += deltaTime;

            // Pushing through a building is slow and worth half.
            Wreckage trampled = city.Damage(kaiju.Position, Kaiju.Radius, TrampleDamagePerSecond * deltaTime, false);
            Earn(trampled, 0.5f);
            Earn(army.Damage(kaiju.Position, Kaiju.Radius + 1f), 1f);

            kaiju.Walk(input.Steer.ReadValue<float>(), city.Touches(kaiju.Position, Kaiju.Radius), music.Beat, deltaTime);
            city.Extend(kaiju.Position.z, music.Frame.Section);

            if (music.Beat.BeatNow)
            {
                Step();
            }
            if (input.Smash.WasPressedThisFrame() && sinceSmash >= PressGapSeconds)
            {
                Smash();
            }
            TakeDamage(army.Tick(kaiju, Seconds, music.Frame.Section, deltaTime));

            if (Health <= 0f)
            {
                State = RoundState.Lost;
            }
            else if (music.SilentSeconds >= MusicFeed.SongOverSeconds)
            {
                Seconds = Mathf.Max(0f, Seconds - music.SilentSeconds);
                State = RoundState.Won;
            }
            else if (Seconds >= LongestRoundSeconds || input.EndRound.WasPressedThisFrame())
            {
                State = RoundState.Won;
            }
        }

        void Step()
        {
            float bass = music.Frame.Bass;
            float radius = 3.5f + 4.5f * bass;
            Earn(city.Damage(kaiju.Position, radius, 8f + 14f * bass, false), 0.5f);
            shockwaves.Send(kaiju.Position, radius + 1f, 0.5f + bass, StepColor);
            shake.GenerateImpulse(0.12f + 0.2f * bass);
        }

        void Smash()
        {
            sinceSmash = 0f;
            bool onBeat = music.Beat.TryHit(music.SongTime, BeatWindow, out float error);
            Combo = onBeat ? Combo + 1 : 0;
            BestCombo = Mathf.Max(BestCombo, Combo);

            Vector3 center = kaiju.Position + Vector3.forward * reachAhead;
            float radius = onBeat ? fullRadius : weakRadius;
            Wreckage wreckage = city.Damage(center, radius, onBeat ? fullDamage : weakDamage, true);
            wreckage.Add(army.Damage(center, radius));
            Earn(wreckage, 1f);
            if (onBeat && wreckage.Count > 0)
            {
                Health = Mathf.Min(FullHealth, Health + healPerFullHit);
            }

            kaiju.Slam(onBeat);
            shockwaves.Send(center, radius, onBeat ? 2.4f : 0.8f, onBeat ? FullColor : WeakColor);
            shake.GenerateImpulse(onBeat ? 0.55f + Mathf.Min(0.6f, wreckage.Value * 0.02f) : 0.15f);
            Smashed?.Invoke(onBeat, error);
        }

        void Earn(Wreckage wreckage, float share)
        {
            Destruction += wreckage.Value * share;
            Score += wreckage.Value * share * Multiplier * 100f;
        }

        void TakeDamage(float damage)
        {
            if (damage <= 0f || sinceHurt < HurtGapSeconds)
            {
                return;
            }
            sinceHurt = 0f;
            Health = Mathf.Max(0f, Health - damage);
            shake.GenerateImpulse(0.7f);
            Hurt?.Invoke();
        }
    }
}
