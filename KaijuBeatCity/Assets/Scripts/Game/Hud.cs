using KaijuBeatCity.Listening;
using UnityEngine;
using UnityEngine.UIElements;

namespace KaijuBeatCity.Game
{
    /// <summary>Shows a round while it runs. It only reads from RoundController and never changes the game.</summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(100)]
    public sealed class Hud : MonoBehaviour
    {
        const float NoMusicSeconds = 4f;
        const float JudgeSeconds = 0.45f;
        const float HurtSeconds = 0.35f;

        static readonly Color OnBeatColor = new Color32(255, 226, 150, 255);
        static readonly Color OffBeatColor = new Color32(170, 194, 232, 255);

        [SerializeField] RoundController round;

        VisualElement play, count, healthFill, leftMarker, rightMarker, beatTarget, hurtEdge, rageEdge, banner, bannerFill;
        Label score, time, judge, combo, music, countNumber, countText, bannerTitle, bannerText;
        float judgeLeft, hurtLeft, comboPop, shownScore, shownHealth;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            play = root.Q("play");
            count = root.Q("count");
            healthFill = root.Q("healthFill");
            leftMarker = root.Q("leftMarker");
            rightMarker = root.Q("rightMarker");
            beatTarget = root.Q("beatTarget");
            hurtEdge = root.Q("hurtEdge");
            rageEdge = root.Q("rageEdge");
            banner = root.Q("banner");
            bannerFill = root.Q("bannerFill");
            score = root.Q<Label>("score");
            time = root.Q<Label>("time");
            judge = root.Q<Label>("judge");
            combo = root.Q<Label>("combo");
            music = root.Q<Label>("music");
            countNumber = root.Q<Label>("countNumber");
            countText = root.Q<Label>("countText");
            bannerTitle = root.Q<Label>("bannerTitle");
            bannerText = root.Q<Label>("bannerText");
            round.Smashed += ShowJudgement;
            round.Hurt += ShowHurt;
        }

        void OnDisable()
        {
            round.Smashed -= ShowJudgement;
            round.Hurt -= ShowHurt;
        }

        void ShowJudgement(bool onBeat, float error)
        {
            judgeLeft = JudgeSeconds;
            comboPop = onBeat ? 1f : 0f;
            judge.text = onBeat ? "ON THE BEAT!" : error < 0f ? "Too early" : "Too late";
            judge.style.color = onBeat ? OnBeatColor : OffBeatColor;
        }

        void ShowHurt()
        {
            hurtLeft = HurtSeconds;
        }

        void Update()
        {
            RoundState state = round.State;
            Show(play, state == RoundState.Playing || state == RoundState.Countdown);
            Show(count, (state == RoundState.WaitingForMusic || state == RoundState.Countdown) && !round.Paused);
            UpdateCount(state);
            UpdateNumbers(Time.deltaTime);
            UpdateBanner();
            UpdateBeat();
        }

        void UpdateCount(RoundState state)
        {
            MusicFeed feed = round.Music;
            if (state == RoundState.WaitingForMusic)
            {
                countNumber.text = "";
                countText.text = round.Song != null ? $"{round.Song.Title}\n{round.Song.Artist}"
                    : feed.Source.Problem
                    ?? (feed.Hearing ? "Listening for the beat..."
                    : feed.SilentSeconds > NoMusicSeconds ? "I can't hear any music.\nPlay a song on this computer, for example in Spotify or YouTube."
                    : "Play some music");
                shownScore = 0f;
                shownHealth = 1f;
                judgeLeft = hurtLeft = 0f;
            }
            else if (state == RoundState.Countdown)
            {
                int number = round.CountdownNumber;
                countNumber.text = number > 0 ? number.ToString() : "SMASH!";
                countText.text = "Hit SPACE on the beat";
            }
        }

        void UpdateNumbers(float deltaTime)
        {
            shownScore = Mathf.Lerp(shownScore, round.Score, 1f - Mathf.Exp(-12f * deltaTime));
            shownHealth = Mathf.MoveTowards(shownHealth, round.Health / RoundController.FullHealth, 0.6f * deltaTime);
            score.text = Mathf.RoundToInt(shownScore).ToString("N0");
            time.text = Clock(round.Seconds);
            healthFill.style.width = Length.Percent(shownHealth * 100f);
            combo.text = round.Combo > 1 ? $"{round.Combo} combo  x{round.Multiplier:0.0}" : round.Multiplier > 1f ? $"x{round.Multiplier:0.0}" : "";

            judgeLeft = Mathf.Max(0f, judgeLeft - deltaTime);
            hurtLeft = Mathf.Max(0f, hurtLeft - deltaTime);
            comboPop = Mathf.MoveTowards(comboPop, 0f, deltaTime * 6f);
            judge.style.opacity = Mathf.Clamp01(judgeLeft / JudgeSeconds * 2f);
            judge.style.scale = new Scale(Vector3.one * (1f + comboPop * 0.25f));
            hurtEdge.style.opacity = hurtLeft / HurtSeconds * 0.8f;
        }

        void UpdateBanner()
        {
            bool rage = round.RageLeft > 0f;
            Show(banner, rage || round.OnBreak);
            rageEdge.style.opacity = rage ? 0.55f * Mathf.Clamp01(round.RageLeft) : 0f;
            if (!rage && !round.OnBreak)
            {
                return;
            }
            bool advert = round.OnBreak;
            bannerTitle.text = advert ? "COMMERCIAL BREAK" : "RAGE MODE";
            bannerText.text = advert ? "Billboards score double. Press B to end it." : "Bigger, faster, double score";
            bannerTitle.EnableInClassList("banner__title--advert", advert);
            bannerFill.EnableInClassList("bar__fill--advert", advert);
            float left = advert ? round.BreakLeft / RoundController.LongestBreakSeconds : round.RageLeft / RoundController.RageSeconds;
            bannerFill.style.width = Length.Percent(left * 100f);
        }

        void UpdateBeat()
        {
            BeatClock beat = round.Music.Beat;
            float phase = beat.Phase(round.Music.SongTime);
            leftMarker.style.left = Length.Percent(phase * 50f);
            rightMarker.style.right = Length.Percent(phase * 50f);
            beatTarget.style.scale = new Scale(Vector3.one * (1f + 0.35f * Mathf.Exp(-phase * 6f)));
            float tempo = round.Music.Frame.Tempo;
            music.text = round.OnBreak ? "The beat goes on"
                : tempo > 0f ? $"{tempo:0} BPM, {round.Music.Frame.Section.ToString().ToLowerInvariant()} part"
                : "No steady beat found yet";
        }

        static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static string Clock(float seconds)
        {
            int whole = Mathf.FloorToInt(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
