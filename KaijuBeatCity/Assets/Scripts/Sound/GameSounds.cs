using System.Collections.Generic;
using KaijuBeatCity.Listening;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>
    /// Plays the game's sounds, always quieter than the music. It measures how loud the music is, adds up
    /// how loud its own sounds are at this moment, and turns them down whenever they would come too close.
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        const int Voices = 14;
        // Loudness of the effects compared with the music, when several play at once.
        const float ShareOfMusic = 0.55f;
        const float UsualEffectLoudness = 0.16f;
        const float LoudestLevel = 0.7f, MenuLevel = 0.3f;
        // All sounds together never get louder than this share of the music, even with the slider at 100%.
        const float MostOfMusic = 0.65f;
        // On older versions of Windows the game hears its own sounds, so they have to stay far below.
        const float MostWhenHeard = 0.12f;
        const float StepSeconds = 0.04f;
        const float CrashGapSeconds = 0.07f;

        [SerializeField] RoundController round;
        [SerializeField] MusicFeed music;

        readonly Dictionary<AudioClip, float[]> loudness = new Dictionary<AudioClip, float[]>();
        AudioSource[] voices;
        float[] volumes;
        AudioClip stomp, fullSmash, weakSmash, roar, bigRoar, laser, shot, hurt, tick, go, click, jingle, jingleEnd, won, lost, rage;
        AudioClip[] crashes;
        int next, shownCount = -1;
        float level = MenuLevel, turnedDown = 1f, sinceCrash;

        void Awake()
        {
            voices = new AudioSource[Voices];
            volumes = new float[Voices];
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
                ? Mathf.Min(music.Loudness * ShareOfMusic / UsualEffectLoudness, LoudestLevel)
                : MenuLevel;
            level = Mathf.Lerp(level, wanted, 1f - Mathf.Exp(-1.5f * deltaTime));

            int count = round.State == RoundState.Countdown ? round.CountdownNumber : -1;
            if (count != shownCount && count > 0)
            {
                Play(tick, 0.7f, 1f);
            }
            shownCount = count;
        }

        void LateUpdate()
        {
            float power = 0f;
            for (int i = 0; i < Voices; i++)
            {
                float now = voices[i].isPlaying ? volumes[i] * LoudnessNow(voices[i]) : 0f;
                power += now * now;
            }
            float loud = Mathf.Sqrt(power) * level * GameSettings.Volume;
            float most = music.Hearing ? music.Loudness * (music.HearsItself ? MostWhenHeard : MostOfMusic) : loud;
            float wanted = loud > most ? most / loud : 1f;
            // Down at once, and up again slowly.
            turnedDown = Mathf.Min(wanted, turnedDown + Time.unscaledDeltaTime * 3f);
            for (int i = 0; i < Voices; i++)
            {
                voices[i].volume = volumes[i] * level * turnedDown * GameSettings.Volume;
            }
        }

        /// <summary>How loud this clip is about now, looking a little ahead.</summary>
        float LoudnessNow(AudioSource voice)
        {
            float[] steps = loudness[voice.clip];
            int at = Mathf.Clamp((int)(voice.time / StepSeconds), 0, steps.Length - 1);
            return Mathf.Max(steps[at], steps[Mathf.Min(at + 1, steps.Length - 1)]);
        }

        static float[] Measure(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            int step = Mathf.Max(1, (int)(StepSeconds * clip.frequency) * clip.channels);
            var steps = new float[samples.Length / step + 1];
            for (int i = 0; i < steps.Length; i++)
            {
                float sum = 0f;
                for (int s = i * step; s < Mathf.Min(samples.Length, (i + 1) * step); s++)
                {
                    sum += samples[s] * samples[s];
                }
                steps[i] = Mathf.Sqrt(sum / step);
            }
            return steps;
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
            if (!loudness.ContainsKey(clip))
            {
                loudness[clip] = Measure(clip);
            }
            AudioSource voice = voices[next];
            volumes[next] = volume;
            next = (next + 1) % Voices;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            // LateUpdate sets the volume, once it knows everything that plays in this frame.
            voice.volume = 0f;
            voice.Play();
        }
    }
}
