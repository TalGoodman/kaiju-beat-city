using KaijuBeatCity.Listening;
using UnityEngine;
using UnityEngine.UIElements;

namespace KaijuBeatCity.Game
{
    /// <summary>Shows the round. It only reads from RoundController and never changes the game.</summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(100)]
    public sealed class Hud : MonoBehaviour
    {
        const float NoMusicSeconds = 4f;
        const float JudgeSeconds = 0.45f;
        const float HurtSeconds = 0.35f;

        static readonly Color OnBeatColor = new Color32(255, 246, 214, 255);
        static readonly Color OffBeatColor = new Color32(178, 168, 224, 255);

        [SerializeField] RoundController round;

        VisualElement play, panel, healthFill, leftMarker, rightMarker, beatTarget, hurtEdge;
        Label score, time, judge, combo, music, heading, message, details;
        Button startButton;
        float judgeLeft, hurtLeft, shownScore, shownHealth;
        RoundState shownState;
        bool first = true;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            play = root.Q("play");
            panel = root.Q("panel");
            healthFill = root.Q("healthFill");
            leftMarker = root.Q("leftMarker");
            rightMarker = root.Q("rightMarker");
            beatTarget = root.Q("beatTarget");
            hurtEdge = root.Q("hurtEdge");
            score = root.Q<Label>("score");
            time = root.Q<Label>("time");
            judge = root.Q<Label>("judge");
            combo = root.Q<Label>("combo");
            music = root.Q<Label>("music");
            heading = root.Q<Label>("heading");
            message = root.Q<Label>("message");
            details = root.Q<Label>("details");
            startButton = root.Q<Button>("startButton");
            startButton.clicked += round.StartRound;
            round.Smashed += ShowJudgement;
            round.Hurt += ShowHurt;
        }

        void OnDisable()
        {
            startButton.clicked -= round.StartRound;
            round.Smashed -= ShowJudgement;
            round.Hurt -= ShowHurt;
        }

        void ShowJudgement(bool onBeat, float error)
        {
            judgeLeft = JudgeSeconds;
            judge.text = onBeat ? "ON THE BEAT!" : error < 0f ? "Too early" : "Too late";
            judge.style.color = onBeat ? OnBeatColor : OffBeatColor;
        }

        void ShowHurt()
        {
            hurtLeft = HurtSeconds;
        }

        void Update()
        {
            if (first || shownState != round.State)
            {
                first = false;
                shownState = round.State;
                EnterState();
            }
            UpdatePanel();
            UpdatePlay(Time.deltaTime);
        }

        void EnterState()
        {
            bool results = shownState == RoundState.Won || shownState == RoundState.Lost;
            Show(panel, shownState != RoundState.Playing);
            Show(play, shownState != RoundState.Title);
            Show(startButton, shownState == RoundState.Title);
            Show(details, shownState == RoundState.Title || results);
            panel.EnableInClassList("panel--clear", shownState == RoundState.Countdown);
            if (shownState == RoundState.WaitingForMusic)
            {
                shownScore = 0f;
                shownHealth = 1f;
                judgeLeft = hurtLeft = 0f;
            }
        }

        void UpdatePanel()
        {
            MusicFeed feed = round.Music;
            switch (shownState)
            {
                case RoundState.Title:
                    heading.text = "Kaiju Beat City";
                    message.text = "Survive the song. Smash everything.";
                    details.text = "A / D or arrow keys: steer\nSpace: smash, best on the beat\nEnter: end the round";
                    break;
                case RoundState.WaitingForMusic:
                    heading.text = "Play some music";
                    message.text = feed.Source.Problem
                        ?? (feed.Hearing ? "Listening for the beat..."
                        : feed.SilentSeconds > NoMusicSeconds ? "I can't hear any music. Play a song on this computer."
                        : "Waiting for sound...");
                    break;
                case RoundState.Countdown:
                    int number = round.CountdownNumber;
                    heading.text = number > 0 ? number.ToString() : "SMASH!";
                    message.text = "Hit Space on the beat";
                    break;
                case RoundState.Won:
                case RoundState.Lost:
                    bool won = shownState == RoundState.Won;
                    heading.text = won ? $"You survived!  Rank {round.Rank}" : $"The army got you.  Rank {round.Rank}";
                    message.text = $"Score {round.Score:N0}";
                    details.text = $"Best combo {round.BestCombo}\n" +
                                   $"Destruction ${round.Destruction:N0}M in {Clock(round.Seconds)}\n" +
                                   $"${round.DestructionPerMinute:N0}M per minute\n\nPress R to play again";
                    break;
            }
        }

        void UpdatePlay(float deltaTime)
        {
            shownScore = Mathf.Lerp(shownScore, round.Score, 1f - Mathf.Exp(-12f * deltaTime));
            shownHealth = Mathf.MoveTowards(shownHealth, round.Health / RoundController.FullHealth, 0.6f * deltaTime);
            score.text = Mathf.RoundToInt(shownScore).ToString("N0");
            time.text = Clock(round.Seconds);
            healthFill.style.width = Length.Percent(shownHealth * 100f);
            combo.text = round.Combo > 1 ? $"{round.Combo} combo  x{round.Multiplier:0.0}" : "";

            judgeLeft = Mathf.Max(0f, judgeLeft - deltaTime);
            judge.style.opacity = Mathf.Clamp01(judgeLeft / JudgeSeconds * 2f);
            hurtLeft = Mathf.Max(0f, hurtLeft - deltaTime);
            hurtEdge.style.opacity = hurtLeft / HurtSeconds * 0.8f;

            BeatClock beat = round.Music.Beat;
            float phase = beat.Phase(round.Music.SongTime);
            leftMarker.style.left = Length.Percent(phase * 50f);
            rightMarker.style.right = Length.Percent(phase * 50f);
            beatTarget.style.scale = new Scale(Vector3.one * (1f + 0.35f * Mathf.Exp(-phase * 6f)));

            float tempo = round.Music.Frame.Tempo;
            music.text = tempo > 0f
                ? $"{tempo:0} beats a minute, {round.Music.Frame.Section.ToString().ToLowerInvariant()} part"
                : "No steady beat found yet";
        }

        static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static string Clock(float seconds)
        {
            int whole = Mathf.FloorToInt(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
