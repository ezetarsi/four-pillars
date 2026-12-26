using System;
using UnityEngine.InputSystem;

namespace FourPillars.Match
{
    /// <summary>
    /// Actions of the player with their default keys. Built in code so the list is readable;
    /// the options screen changes keys with the binding overrides of the Input System.
    /// </summary>
    public sealed class GameControls : IDisposable
    {
        private readonly InputActionMap map = new InputActionMap("Combat");

        public InputAction Forward { get; }
        public InputAction Back { get; }
        public InputAction TurnLeft { get; }
        public InputAction TurnRight { get; }
        public InputAction StrafeLeft { get; }
        public InputAction StrafeRight { get; }
        public InputAction Jump { get; }
        public InputAction NextTarget { get; }
        public InputAction PreviousTarget { get; }
        public InputAction Cancel { get; }

        public GameControls()
        {
            Forward = Key("Forward", "w");
            Back = Key("Back", "s");
            TurnLeft = Key("TurnLeft", "a");
            TurnRight = Key("TurnRight", "d");
            StrafeLeft = Key("StrafeLeft", "q");
            StrafeRight = Key("StrafeRight", "e");
            Jump = Key("Jump", "space");
            NextTarget = Key("NextTarget", "tab");
            PreviousTarget = ShiftKey("PreviousTarget", "tab");
            Cancel = Key("Cancel", "escape");
            map.Enable();
        }

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }

        private InputAction Key(string name, string key) => map.AddAction(name, InputActionType.Button, "<Keyboard>/" + key);

        private InputAction ShiftKey(string name, string key)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            action.AddCompositeBinding("OneModifier").With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/" + key);
            return action;
        }
    }
}
