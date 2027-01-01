using KaijuBeatCity.Listening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace KaijuBeatCity.Game
{
    /// <summary>The title, the song list, settings, pause and results.</summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(90)]
    public sealed class Menus : MonoBehaviour
    {
        const string HiddenClass = "page--hidden";

        // The game itself never goes online. This opens the player's browser, and the link carries only the version.
        const string FeedbackPage = "https://kaiju-beat-city.tal-goodman.workers.dev/feedback?v=";

        [SerializeField] RoundController round;
        [SerializeField] GameSounds sounds;

        VisualElement title, songsPage, panelPage, settingsPage, songButtons;
        VisualElement[] pages;
        Label best, rank, heading, message, details;
        Button panelMain, panelFeedback, songsButton;
        Slider volume;
        Toggle reduceFlashing, fullscreen;
        VisualElement shown;
        bool inSettings, inSongs;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            title = root.Q("title");
            songsPage = root.Q("songsPage");
            panelPage = root.Q("panelPage");
            settingsPage = root.Q("settingsPage");
            pages = new[] { title, songsPage, panelPage, settingsPage };
            songButtons = root.Q("songButtons");
            best = root.Q<Label>("best");
            rank = root.Q<Label>("rank");
            heading = root.Q<Label>("heading");
            message = root.Q<Label>("message");
            details = root.Q<Label>("details");

            OnClick(root, "listenButton", () => round.StartRound(null));
            songsButton = OnClick(root, "songsButton", () => inSongs = true);
            OnClick(root, "songsBack", () => inSongs = false);
            OnClick(root, "settingsButton", OpenSettings);
            OnClick(root, "settingsBack", () => inSettings = false);
            OnClick(root, "feedbackButton", OpenFeedback);
            OnClick(root, "quitButton", Application.Quit);
            panelMain = OnClick(root, "panelMain", Continue);
            OnClick(root, "panelSettings", OpenSettings);
            panelFeedback = OnClick(root, "panelFeedback", OpenFeedback);
            OnClick(root, "panelTitle", round.ShowTitle);

            volume = root.Q<Slider>("volume");
            reduceFlashing = root.Q<Toggle>("reduceFlashing");
            fullscreen = root.Q<Toggle>("fullscreen");
            volume.RegisterValueChangedCallback(change => GameSettings.Volume = change.newValue);
            volume.RegisterCallback<PointerCaptureOutEvent>(_ => sounds.Click());
            reduceFlashing.RegisterValueChangedCallback(change => GameSettings.ReduceFlashing = change.newValue);
            fullscreen.RegisterValueChangedCallback(change => GameSettings.Fullscreen = change.newValue);
            root.RegisterCallback<NavigationSubmitEvent>(IgnoreAltEnter, TrickleDown.TrickleDown);
            FillSongs();
            foreach (VisualElement page in pages)
            {
                page.style.display = DisplayStyle.None;
            }
        }

        static void IgnoreAltEnter(NavigationSubmitEvent submit)
        {
            if (GameInput.AltHeld)
            {
                submit.StopImmediatePropagation();
            }
        }

        Button OnClick(VisualElement root, string name, System.Action action)
        {
            var button = root.Q<Button>(name);
            button.clicked += () =>
            {
                sounds.Click();
                action();
            };
            return button;
        }

        void FillSongs()
        {
            SongList.Song[] songs = round.Songs.Songs;
            songsButton.SetEnabled(songs.Length > 0);
            foreach (SongList.Song song in songs)
            {
                var button = new Button { text = $"{song.Title}  ({Hud.Clock(song.Clip.length)})" };
                button.AddToClassList("button");
                button.clicked += () =>
                {
                    sounds.Click();
                    inSongs = false;
                    round.StartRound(song);
                };
                songButtons.Add(button);
            }
        }

        static void OpenFeedback()
        {
            Application.OpenURL(FeedbackPage + Application.version);
        }

        void OpenSettings()
        {
            volume.SetValueWithoutNotify(GameSettings.Volume);
            reduceFlashing.SetValueWithoutNotify(GameSettings.ReduceFlashing);
            fullscreen.SetValueWithoutNotify(GameSettings.Fullscreen);
            inSettings = true;
        }

        void Continue()
        {
            if (round.Paused)
            {
                round.SetPaused(false);
            }
            else
            {
                round.StartRound(round.Song);
            }
        }

        void Update()
        {
            if (!round.Paused && !Over && round.State != RoundState.Title)
            {
                // Escape or R can start the round again while a page is open.
                inSettings = inSongs = false;
            }
            // It still counts as open in the frame that closes it, so one press never does two things.
            round.PageOpen = inSettings || inSongs;
            if (round.PageOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                inSettings = inSongs = false;
                sounds.Click();
            }
            VisualElement wanted = Wanted();
            if (wanted == shown)
            {
                return;
            }
            shown = wanted;
            foreach (VisualElement page in pages)
            {
                bool visible = page == wanted;
                page.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                page.AddToClassList(HiddenClass);
                if (visible)
                {
                    // Taking the class away one step later makes the page fade in.
                    page.schedule.Execute(() => page.RemoveFromClassList(HiddenClass));
                }
            }
            if (wanted == title)
            {
                int score = GameSettings.Best("listen");
                best.text = score > 0 ? $"Best score with your music: {score:N0}" : "";
            }
            else if (wanted == panelPage)
            {
                FillPanel();
            }
            if (Over && wanted == panelPage)
            {
                // Someone still hitting Space or Enter must not skip the results.
                (panelMain.panel.focusController.focusedElement as VisualElement)?.Blur();
            }
            else
            {
                wanted?.Q<Button>(className: "button--main")?.Focus();
            }
        }

        bool Over => round.State == RoundState.Won || round.State == RoundState.Lost;

        VisualElement Wanted()
        {
            if (inSettings)
            {
                return settingsPage;
            }
            if (round.State == RoundState.Title)
            {
                return inSongs ? songsPage : title;
            }
            return Over || round.Paused ? panelPage : null;
        }

        void FillPanel()
        {
            bool paused = round.Paused;
            rank.style.display = paused ? DisplayStyle.None : DisplayStyle.Flex;
            // Nothing leads out of the game in the middle of a round.
            panelFeedback.style.display = paused ? DisplayStyle.None : DisplayStyle.Flex;
            if (paused)
            {
                heading.text = "Paused";
                message.text = "";
                details.text = "A / D or arrow keys: steer\nSpace: smash, best on the beat\nB: Commercial Break\nEnter: end the round";
                panelMain.text = "Carry on";
                return;
            }
            bool won = round.State == RoundState.Won;
            rank.text = won ? round.Rank : "";
            rank.style.display = won ? DisplayStyle.Flex : DisplayStyle.None;
            heading.text = won ? "You survived!" : "The army got you";
            message.text = $"Score {round.Score:N0}" + (round.NewBest ? "   New best!" : $"   (best {round.Best:N0})")
                + (won ? "" : "\nSurvive the song to get a rank and a best score.");
            details.text = $"Best combo {round.BestCombo}\n${round.Destruction:N0}M destroyed in {Hud.Clock(round.Seconds)}, ${round.DestructionPerMinute:N0}M a minute";
            panelMain.text = "Play again (R)";
        }
    }
}
