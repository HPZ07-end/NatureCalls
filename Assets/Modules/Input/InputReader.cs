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
        internal Button Forward, Back, LeftFoot, RightFoot, Left, Right;
        internal bool Crouch, HoldUrine, HoldBowel, Jump, Toilet, Urinate, Interact, HoldInteraction;
        internal bool Use, HoldUse, Throw, Release, Exit, Pointer;
        internal bool Ascend, Descend, ReleaseThrust, HoldThrow, ReleaseThrow;
        internal float Scroll;
    }

    internal sealed class InputReader : System.IDisposable
    {
        private readonly InputAction move, look, jump, toggle, urinate, interact, action, throwRoll, release;
        private readonly InputAction[] bindings;
        internal InputReader()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            toggle = new InputAction("Posture", InputActionType.Button, "<Keyboard>/c");
            urinate = new InputAction("Urinate", InputActionType.Button, "<Keyboard>/v");
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            action = new InputAction("Action", InputActionType.Button, "<Keyboard>/f");
            throwRoll = new InputAction("Throw Paper Roll", InputActionType.Button, "<Keyboard>/r");
            release = new InputAction("Release", InputActionType.Button, "<Keyboard>/escape");
            bindings = new[] { move, look, jump, toggle, urinate, interact, action, throwRoll, release };
        }
        internal void Enable() { foreach (var binding in bindings) binding.Enable(); }
        internal void Disable() { foreach (var binding in bindings) binding.Disable(); }
        public void Dispose() { foreach (var binding in bindings) binding.Dispose(); }

        internal static bool ExitHeld => Keyboard.current?[UI.MatchExit.ExitKey].isPressed == true;
        internal Intent Read()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            return new Intent
            {
                Move = move.ReadValue<Vector2>(), Look = look.ReadValue<Vector2>(),
                Forward = new(keys?.wKey), Back = new(keys?.sKey), LeftFoot = new(keys?.aKey), RightFoot = new(keys?.dKey),
                Left = new(mouse?.leftButton), Right = new(mouse?.rightButton), Pointer = mouse != null,
                Scroll = mouse?.scroll.ReadValue().y ?? 0, Crouch = keys?.leftCtrlKey.isPressed == true,
                HoldUrine = jump.IsPressed(), HoldBowel = keys?.leftShiftKey.isPressed == true,
                Jump = jump.WasPressedThisFrame(), Toilet = toggle.WasPressedThisFrame(), Urinate = urinate.WasPressedThisFrame(),
                Interact = interact.WasPressedThisFrame(), HoldInteraction = interact.IsPressed(),
                Use = action.WasPressedThisFrame(), HoldUse = action.IsPressed(), Throw = throwRoll.WasPressedThisFrame(),
                Ascend = jump.IsPressed(), ReleaseThrust = jump.WasReleasedThisFrame(),
                Descend = keys?.leftShiftKey.isPressed == true || keys?.rightShiftKey.isPressed == true,
                HoldThrow = throwRoll.IsPressed(), ReleaseThrow = throwRoll.WasReleasedThisFrame(),
                Release = release.WasPressedThisFrame(), Exit = ExitHeld
            };
        }
    }
}
