using System;
using UnityEngine.InputSystem;

namespace KaijuBeatCity.Game
{
    /// <summary>Every key the game uses.</summary>
    public sealed class GameInput : IDisposable
    {
        readonly InputActionMap map = new InputActionMap("Round");

        public InputAction Steer { get; }
        public InputAction Smash { get; }
        public InputAction EndRound { get; }
        public InputAction Restart { get; }
        public InputAction Break { get; }
        public InputAction Pause { get; }

        /// <summary>Alt+Enter switches to full screen, so that Enter must not count for the game.</summary>
        public static bool AltHeld => Keyboard.current != null && Keyboard.current.altKey.isPressed;

        public GameInput()
        {
            Steer = map.AddAction("Steer", InputActionType.Value);
            Steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            Steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            Smash = map.AddAction("Smash", InputActionType.Button, "<Keyboard>/space");
            EndRound = map.AddAction("End round", InputActionType.Button, "<Keyboard>/enter");
            EndRound.AddBinding("<Keyboard>/numpadEnter");
            Restart = map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");
            Break = map.AddAction("Commercial Break", InputActionType.Button, "<Keyboard>/b");
            Pause = map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            map.Enable();
        }

        public void Dispose()
        {
            map.Dispose();
        }
    }
}
