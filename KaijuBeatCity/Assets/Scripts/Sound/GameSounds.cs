using KaijuBeatCity.Listening;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>
    /// Plays the game's sounds, always quieter than the music. It measures how loud the music is and
    /// sets its own level below that.
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        const int Voices = 14;
        // Loudness of the effects compared with the music, when several play at once.
        const float ShareOfMusic = 0.55f;
        const float UsualEffectLoudness = 0.16f;
        const float QuietestLevel = 0.06f, LoudestLevel = 0.7f, MenuLevel = 0.3f;
        const float CrashGapSeconds = 0.07f;

        [SerializeField] RoundController round;
        [SerializeField] MusicFeed music;

        AudioSource[] voices;
        AudioClip stomp, fullSmash, weakSmash, roar, bigRoar, laser, shot, hurt, tick, go, click, jingle, jingleEnd, won, lost, rage;
        AudioClip[] crashes;
        int next, shownCount = -1;
        float level = MenuLevel, sinceCrash;

        void Awake()
        {
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
            stomp = Synth.Stomp();
            fullSmash = Synth.Smash(true);
            weakSmash = Synth.Smash(false);
            crashes = new[] { Synth.Crash(0), Synth.Crash(1), Synth.Crash(2) };
            roar = Synth.Roar(1.1f, 62f);
            bigRoar = Synth.Roar(1.9f, 48f);
            laser = Synth.Laser();
            shot = Synth.Shot();
            hurt = Synth.Hurt();
            click = Synth.Notes("Click", 0.05f, 0.12f, 660f, 880f);
            tick = Synth.Notes("Tick", 0.1f, 0.18f, 440f);
            go = Synth.Notes("Go", 0.04f, 0.5f, 440f, 554.4f, 659.3f, 880f);
            jingle = Synth.Notes("Advert", 0.11f, 0.7f, 523.3f, 659.3f, 784f, 659.3f, 1046.5f);
            jingleEnd = Synth.Notes("Advert over", 0.12f, 0.5f, 784f, 659.3f, 523.3f);
            won = Synth.Notes("Won", 0.13f, 1.1f, 392f, 523.3f, 659.3f, 784f, 1046.5f);
            lost = Synth.Notes("Lost", 0.2f, 1.2f, 392f, 311.1f, 261.6f, 196f);
            rage = Synth.Notes("Rage", 0.05f, 0.9f, 110f, 164.8f, 220f, 329.6f, 440f);
        }

        void OnEnable()
        {
            round.Stepped += OnStep;
            round.Smashed += OnSmash;
            round.Wrecked += OnWreck;
            round.Hurt += OnHurt;
            round.Raged += OnRage;
            round.LaserFired += OnLaser;
            round.ShotFired += OnShot;
            round.BreakStarted += OnBreak;
            round.BreakEnded += OnBreakOver;
            round.Started += OnStart;
            round.Ended += OnEnd;
        }

        void OnDisable()
        {
            round.Stepped -= OnStep;
            round.Smashed -= OnSmash;
            round.Wrecked -= OnWreck;
            round.Hurt -= OnHurt;
            round.Raged -= OnRage;
            round.LaserFired -= OnLaser;
            round.ShotFired -= OnShot;
            round.BreakStarted -= OnBreak;
            round.BreakEnded -= OnBreakOver;
            round.Started -= OnStart;
            round.Ended -= OnEnd;
        }

        public void Click()
        {
            Play(click, 0.5f, 1f);
        }

        void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            sinceCrash += deltaTime;
            float wanted = music.Hearing
                ? Mathf.Clamp(music.Loudness * ShareOfMusic / UsualEffectLoudness, QuietestLevel, LoudestLevel)
                : MenuLevel;
            level = Mathf.Lerp(level, wanted, 1f - Mathf.Exp(-1.5f * deltaTime));

            int count = round.State == RoundState.Countdown ? round.CountdownNumber : -1;
            if (count != shownCount && count > 0)
            {
                Play(tick, 0.7f, 1f);
            }
            shownCount = count;
        }

        void OnStep()
        {
            Play(stomp, 0.55f + 0.35f * music.Frame.Bass, Random.Range(0.94f, 1.06f));
        }

        void OnSmash(bool onBeat, float error)
        {
            Play(onBeat ? fullSmash : weakSmash, onBeat ? 1f : 0.6f, Random.Range(0.95f, 1.05f));
        }

        void OnWreck(float value)
        {
            if (sinceCrash < CrashGapSeconds)
            {
                return;
            }
            sinceCrash = 0f;
            Play(crashes[Random.Range(0, crashes.Length)], Mathf.Clamp(0.4f + value * 0.03f, 0.4f, 0.9f), Random.Range(0.85f, 1.15f));
        }

        void OnHurt()
        {
            Play(hurt, 0.9f, Random.Range(0.95f, 1.05f));
        }

        void OnRage()
        {
            Play(bigRoar, 1f, 1f);
            Play(rage, 0.8f, 1f);
        }

        void OnLaser()
        {
            Play(laser, 0.75f, Random.Range(0.96f, 1.04f));
        }

        void OnShot()
        {
            Play(shot, 0.35f, Random.Range(0.9f, 1.1f));
        }

        void OnBreak()
        {
            Play(jingle, 0.8f, 1f);
            Play(roar, 0.8f, 1.1f);
        }

        void OnBreakOver()
        {
            Play(jingleEnd, 0.7f, 1f);
        }

        void OnStart()
        {
            Play(go, 0.8f, 1f);
            Play(roar, 0.9f, 1f);
        }

        void OnEnd()
        {
            Play(round.State == RoundState.Won ? won : lost, 0.9f, 1f);
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            AudioSource voice = voices[next];
            next = (next + 1) % Voices;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = volume * level * GameSettings.Volume;
            voice.Play();
        }
    }
}
