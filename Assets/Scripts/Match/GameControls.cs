using System;
using System.Collections.Generic;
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
        /// <summary>Keeps running until another order to go forward or back.</summary>
        public InputAction AutoRun { get; }
        public InputAction NextTarget { get; }
        public InputAction PreviousTarget { get; }
        public InputAction Cancel { get; }
        public InputAction BreakFree { get; }
        public InputAction Ready { get; }
        public InputAction Talents { get; }

        /// <summary>Slots 1 to 10 are the main bar and 11 to 16, the secondary one.</summary>
        public IReadOnlyList<InputAction> Slots { get; }

        public GameControls()
        {
            Forward = Key("Forward", "w");
            Back = Key("Back", "s");
            TurnLeft = Key("TurnLeft", "a");
            TurnRight = Key("TurnRight", "d");
            StrafeLeft = Key("StrafeLeft", "q");
            StrafeRight = Key("StrafeRight", "e");
            Jump = Key("Jump", "space");
            AutoRun = Key("AutoRun", "numLock");
            AutoRun.AddBinding("<Mouse>/middleButton");
            NextTarget = Key("NextTarget", "tab");
            PreviousTarget = ShiftKey("PreviousTarget", "tab");
            Cancel = Key("Cancel", "escape");
            BreakFree = Key("BreakFree", "g");
            Ready = Key("Ready", "enter");
            Talents = Key("Talents", "n");

            var slots = new List<InputAction>();
            foreach (string key in new[] { "1", "2", "3", "4", "5", "6", "r", "f", "c", "v" }) slots.Add(Key("Slot" + (slots.Count + 1), key));
            foreach (string key in new[] { "1", "2", "3", "4", "5", "6" }) slots.Add(ShiftKey("Slot" + (slots.Count + 1), key));
            Slots = slots;
            map.Enable();
        }

        /// <summary>
        /// The slot pressed this frame, or -1. Shift+1 also counts as 1, so the secondary bar goes first.
        /// </summary>
        public int PressedSlot()
        {
            for (int i = Slots.Count - 1; i >= 0; i--)
                if (Slots[i].WasPressedThisFrame()) return i;
            return -1;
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
