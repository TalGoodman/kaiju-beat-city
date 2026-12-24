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
        const float LastSeconds = 10f;
        const float KeysSeconds = 20f;
        const float RefusedSeconds = 1.6f;
        const float ReadySeconds = 4f;

        static readonly Color OnBeatColor = new Color32(255, 226, 150, 255);
        static readonly Color OffBeatColor = new Color32(170, 194, 232, 255);

        [SerializeField] RoundController round;

        VisualElement play, count, keys, healthFill, leftMarker, rightMarker, beatTarget, hurtEdge, rageEdge, banner, bannerFill, recharge, rechargeFill;
        Label score, time, judge, combo, music, countNumber, countText, bannerTitle, bannerText, rechargeText;
        Texture2D edge;
        float judgeLeft, hurtLeft, comboPop, shownScore, shownHealth, readyLeft;
        bool recharging;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            play = root.Q("play");
            count = root.Q("count");
            keys = root.Q("keys");
            healthFill = root.Q("healthFill");
            leftMarker = root.Q("leftMarker");
            rightMarker = root.Q("rightMarker");
            beatTarget = root.Q("beatTarget");
            hurtEdge = root.Q("hurtEdge");
            rageEdge = root.Q("rageEdge");
            banner = root.Q("banner");
            edge = MakeEdge();
            hurtEdge.style.backgroundImage = rageEdge.style.backgroundImage = edge;
            bannerFill = root.Q("bannerFill");
            recharge = root.Q("recharge");
            rechargeFill = root.Q("rechargeFill");
            score = root.Q<Label>("score");
            time = root.Q<Label>("time");
            judge = root.Q<Label>("judge");
            combo = root.Q<Label>("combo");
            music = root.Q<Label>("music");
            countNumber = root.Q<Label>("countNumber");
            countText = root.Q<Label>("countText");
            bannerTitle = root.Q<Label>("bannerTitle");
            bannerText = root.Q<Label>("bannerText");
            rechargeText = root.Q<Label>("rechargeText");
            round.Smashed += ShowJudgement;
            round.Hurt += ShowHurt;
            round.BreakRefused += ShowRefused;
        }

        void OnDisable()
        {
            round.Smashed -= ShowJudgement;
            round.Hurt -= ShowHurt;
            round.BreakRefused -= ShowRefused;
            Destroy(edge);
        }

        void ShowJudgement(bool onBeat, float error)
        {
            judgeLeft = JudgeSeconds;
            comboPop = onBeat ? 1f : 0f;
            judge.text = onBeat ? "ON THE BEAT!" : Mathf.Abs(error) <= RoundController.BeatWindow ? "Not so fast!" : error < 0f ? "Too early" : "Too late";
            judge.style.color = onBeat ? OnBeatColor : OffBeatColor;
        }

        void ShowHurt()
        {
            if (FlashLimit.Allow())
            {
                hurtLeft = HurtSeconds;
            }
        }

        void ShowRefused()
        {
            judgeLeft = RefusedSeconds;
            comboPop = 0f;
            judge.text = "Break not ready yet";
            judge.style.color = OffBeatColor;
        }

        void Update()
        {
            RoundState state = round.State;
            Show(play, state == RoundState.Playing || state == RoundState.Countdown);
            Show(count, (state == RoundState.WaitingForMusic || state == RoundState.Countdown) && !round.Paused);
            UpdateCount(state);
            UpdateNumbers(Time.deltaTime);
            UpdateBanner();
            UpdateRecharge(Time.deltaTime);
            UpdateBeat();
        }

        void UpdateCount(RoundState state)
        {
            MusicFeed feed = round.Music;
            if (state == RoundState.WaitingForMusic)
            {
                countNumber.text = "";
                string problem = feed.Source.Problem;
                countText.text = round.Song != null ? $"{round.Song.Title}\n{round.Song.Artist}"
                    : problem == null ? Waiting(feed)
                    // On older Windows the game still plays, only with quieter effects.
                    : feed.HearsItself ? $"{Waiting(feed)}\n\n{problem}"
                    : problem;
                shownScore = 0f;
                shownHealth = 1f;
                judgeLeft = hurtLeft = readyLeft = 0f;
                recharging = false;
            }
            else if (state == RoundState.Countdown)
            {
                int number = round.CountdownNumber;
                countNumber.text = number > 0 ? number.ToString() : "SMASH!";
                countText.text = "Hit SPACE on the beat";
            }
        }

        string Waiting(MusicFeed feed)
        {
            return feed.Hearing ? "Listening for the beat..."
                : round.WaitedForMusic > NoMusicSeconds ? "I can't hear any music yet.\nPlay a song on this computer, for example in Spotify or YouTube.\nEsc opens the menu."
                : "Play some music";
        }

        void UpdateNumbers(float deltaTime)
        {
            shownScore = Mathf.Lerp(shownScore, round.Score, 1f - Mathf.Exp(-12f * deltaTime));
            shownHealth = Mathf.MoveTowards(shownHealth, round.Health / RoundController.FullHealth, 0.6f * deltaTime);
            Show(keys, round.State == RoundState.Countdown || round.Seconds < KeysSeconds);
            score.text = Mathf.RoundToInt(shownScore).ToString("N0");
            time.text = $"{Clock(Mathf.Ceil(round.SecondsLeft))} left";
            time.EnableInClassList("caption--soon", round.SecondsLeft <= LastSeconds);
            healthFill.style.width = Length.Percent(shownHealth * 100f);
            combo.text = round.Combo > 1 ? $"{round.Combo} combo  x{round.Multiplier:0.0}" : round.Multiplier > 1f ? $"x{round.Multiplier:0.0}" : "";

            judgeLeft = Mathf.Max(0f, judgeLeft - deltaTime);
            hurtLeft = Mathf.Max(0f, hurtLeft - deltaTime);
            comboPop = Mathf.MoveTowards(comboPop, 0f, deltaTime * 6f);
            judge.style.opacity = Mathf.Clamp01(judgeLeft / JudgeSeconds * 2f);
            judge.style.scale = new Scale(Vector3.one * (1f + comboPop * 0.25f));
            hurtEdge.style.opacity = hurtLeft / HurtSeconds * 0.8f * FlashLimit.Strength;
        }

        /// <summary>After a Commercial Break this counts down to the next one, and then says for a moment that it is ready.</summary>
        void UpdateRecharge(float deltaTime)
        {
            bool wasRecharging = recharging;
            recharging = !round.OnBreak && round.BreakRecharge > 0f;
            readyLeft = round.OnBreak ? 0f
                : wasRecharging && !recharging ? ReadySeconds
                : Mathf.Max(0f, readyLeft - deltaTime);
            bool ready = readyLeft > 0f;
            Show(recharge, recharging || ready);
            if (!recharging && !ready)
            {
                return;
            }
            rechargeText.text = ready ? "Break ready: press B" : $"Next break in {Mathf.CeilToInt(round.BreakRecharge)} s";
            rechargeText.EnableInClassList("recharge__text--ready", ready);
            rechargeFill.style.width = Length.Percent(round.BreakCharge * 100f);
        }

        void UpdateBanner()
        {
            bool rage = round.RageLeft > 0f;
            Show(banner, rage || round.OnBreak);
            rageEdge.style.opacity = rage ? 0.32f * Mathf.Clamp01(round.RageLeft) : 0f;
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
                : round.Music.Lost ? "Lost the sound for a moment..."
                : tempo > 0f ? $"{tempo:0} BPM, {round.Music.Frame.Section.ToString().ToLowerInvariant()} part"
                : "No steady beat yet";
        }

        /// <summary>Clear in the middle and white towards the sides, so a colour can glow around the screen.</summary>
        static Texture2D MakeEdge()
        {
            const int width = 128, height = 72;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float across = Mathf.Abs(x / (width - 1f) * 2f - 1f), up = Mathf.Abs(y / (height - 1f) * 2f - 1f);
                    float far = Mathf.Pow(Mathf.Pow(across, 4f) + Mathf.Pow(up, 4f), 0.25f);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1.2f, far));
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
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
