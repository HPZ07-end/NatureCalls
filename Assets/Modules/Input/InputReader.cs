using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("NatureCalls.PlayMode")]

namespace NatureCalls.Input
{
    internal readonly struct Button
    {
        internal readonly bool Held, Pressed, Released;
        internal Button(bool held, bool pressed, bool released)
        { Held = held; Pressed = pressed; Released = released; }

        internal Button(ButtonControl button)
        {
            Held = button?.isPressed == true;
            Pressed = button?.wasPressedThisFrame == true;
            Released = button?.wasReleasedThisFrame == true;
        }
    }

    internal struct Intent
    {
        internal Vector2 Move, Look;
        internal Button Left, Right;
        internal bool Crouch, HoldBowel, Jump, Toilet, Interact, HoldInteraction, InteractionReleased, SwitchHand;
        internal bool Use, HoldUse, Throw, Release, Exit, Pointer;
        internal bool SpaceUrinate, Ascend, Descend, ReleaseThrust;
        internal float Scroll;
    }

    internal sealed class InputReader : System.IDisposable
    {
        private readonly InputAction move, look, jump, toggle, interact, action, throwRoll, release, switchHand;
        private readonly InputAction[] bindings;
        private bool eHeldLast, fHeldLast, escapeHeldLast;
        internal InputReader()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            toggle = new InputAction("Posture", InputActionType.Button, "<Keyboard>/c");
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            action = new InputAction("Action", InputActionType.Button, "<Keyboard>/f");
            throwRoll = new InputAction("Throw Paper Roll", InputActionType.Button, "<Keyboard>/r");
            release = new InputAction("Release", InputActionType.Button, "<Keyboard>/escape");
            switchHand = new InputAction("Switch Hand", InputActionType.Button, "<Keyboard>/tab");
            bindings = new[] { move, look, jump, toggle, interact, action, throwRoll, release, switchHand };
        }
        internal void Enable() { foreach (var binding in bindings) binding.Enable(); }
        internal void Disable() { foreach (var binding in bindings) binding.Disable(); }
        public void Dispose() { foreach (var binding in bindings) binding.Dispose(); }

        internal static bool ExitHeld => Keyboard.current?[UI.MatchExit.ExitKey].isPressed == true;
        internal Intent Read()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            bool eHeldNow = keys?.eKey.isPressed == true;
            bool ePressedEdge = eHeldNow && !eHeldLast;
            bool eReleasedEdge = !eHeldNow && eHeldLast;
            eHeldLast = eHeldNow;
            bool fHeldNow = keys?.fKey.isPressed == true;
            bool fPressedEdge = fHeldNow && !fHeldLast;
            fHeldLast = fHeldNow;
            bool escapeHeldNow = keys?.escapeKey.isPressed == true;
            bool escapePressedEdge = escapeHeldNow && !escapeHeldLast;
            escapeHeldLast = escapeHeldNow;
            return new Intent
            {
                Move = Audio.GameAudio.PanelOpen ? Vector2.zero : move.ReadValue<Vector2>(),
                Look = look.ReadValue<Vector2>(),
                Left = new(mouse?.leftButton), Right = new(mouse?.rightButton), Pointer = mouse != null,
                Scroll = mouse?.scroll.ReadValue().y ?? 0, Crouch = keys?.leftCtrlKey.isPressed == true,
                HoldBowel = keys?.leftShiftKey.isPressed == true || keys?.rightShiftKey.isPressed == true,
                Jump = jump.WasPressedThisFrame(), Toilet = toggle.WasPressedThisFrame(),
                Interact = interact.WasPressedThisFrame() || ePressedEdge,
                HoldInteraction = interact.IsPressed() || eHeldNow,
                InteractionReleased = interact.WasReleasedThisFrame() || eReleasedEdge,
                SwitchHand = switchHand.WasPressedThisFrame(),
                Use = action.WasPressedThisFrame() || fPressedEdge, HoldUse = action.IsPressed() || fHeldNow, Throw = throwRoll.WasPressedThisFrame(),
                SpaceUrinate = keys?.vKey.wasPressedThisFrame == true,
                Ascend = jump.IsPressed(), ReleaseThrust = jump.WasReleasedThisFrame(),
                Descend = keys?.leftCtrlKey.isPressed == true || keys?.rightCtrlKey.isPressed == true,
                Release = release.WasPressedThisFrame() || escapePressedEdge, Exit = ExitHeld
            };
        }
    }
}
