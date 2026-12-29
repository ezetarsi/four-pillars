using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace FourPillars.Match
{
    /// <summary>
    /// Actions of the player. Built in code so the list is readable; the keys come from KeyBindings,
    /// where the options screen changes them.
    /// </summary>
    public sealed class GameControls : IDisposable
    {
        public const int SlotCount = 16;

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
        /// <summary>The list of abilities, to put them on the bars.</summary>
        public InputAction Book { get; }

        /// <summary>Slots 1 to 10 are the main bar and 11 to 16, the secondary one.</summary>
        public IReadOnlyList<InputAction> Slots { get; }

        public GameControls()
        {
            Forward = Chosen("Forward");
            Back = Chosen("Back");
            TurnLeft = Chosen("TurnLeft");
            TurnRight = Chosen("TurnRight");
            StrafeLeft = Chosen("StrafeLeft");
            StrafeRight = Chosen("StrafeRight");
            Jump = Chosen("Jump");
            AutoRun = Chosen("AutoRun");
            AutoRun.AddBinding("<Mouse>/middleButton");
            NextTarget = Chosen("NextTarget");
            PreviousTarget = Chosen("PreviousTarget");
            BreakFree = Chosen("BreakFree");
            Cancel = Key("Cancel", "escape");
            Ready = Key("Ready", "enter");
            Talents = Key("Talents", "n");
            Book = Key("Book", "p");

            var slots = new InputAction[SlotCount];
            for (int i = 0; i < SlotCount; i++) slots[i] = Chosen("Slot" + (i + 1));
            Slots = slots;
            map.Enable();
        }

        public InputAction Find(string name) => map.FindAction(name);

        /// <summary>The slot pressed this frame, or -1. Shift+1 also counts as 1, so those with Shift go first.</summary>
        public int PressedSlot()
        {
            int pressed = -1;
            for (int i = 0; i < Slots.Count; i++)
            {
                if (!Slots[i].WasPressedThisFrame()) continue;
                if (Slots[i].bindings[0].isComposite) return i;
                if (pressed < 0) pressed = i;
            }
            return pressed;
        }

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }

        private InputAction Chosen(string name) => Key(name, KeyBindings.Of(name));

        private InputAction Key(string name, string key)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            if (key.StartsWith(KeyBindings.Shift, StringComparison.Ordinal))
                action.AddCompositeBinding("OneModifier").With("Modifier", "<Keyboard>/shift").With("Binding", PathOf(key.Substring(KeyBindings.Shift.Length)));
            else action.AddBinding(PathOf(key));
            return action;
        }

        private static string PathOf(string key) => key.StartsWith("mouse/", StringComparison.Ordinal) ? "<Mouse>/" + key.Substring(6) : "<Keyboard>/" + key;
    }
}
