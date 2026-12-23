using System;
using System.Collections.Generic;
using NatureCalls.Audio;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.UI;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Player
{
    public enum SprayPhase : byte { None, Warning, Spraying, Recovery }

    /// <summary>When the bell caught this player and for how long. Every peer derives the phase from the shared clock.</summary>
    public struct SprayState : INetworkSerializeByMemcpy, IEquatable<SprayState>
    {
        public double Start;
        public float Seconds;
        public bool Equals(SprayState other) => Start == other.Start && Seconds == other.Seconds;
    }

    /// <summary>
    /// The Palace penalty (GLOSSARY 喷射): a warning, then loose stool everywhere the player passes while the recoil drives
    /// them on. The owner steers its own body; the authority leaves the trail, opens doors and bumps people.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Spray : MonoBehaviour
    {
        public const float WarningSeconds = 3, BaseSeconds = 8, ExtraSeconds = 4, RecoverySeconds = 1;
        public const float Speed = 3.5f, TurnRate = 250;
        /// <summary>One patch per step; a patch of this amount is a disc about half a metre wide.</summary>
        internal const float Step = .5f, Overlap = .3f;
        internal const int PatchAmount = Portion.TrailAmount;
        private const float LateSeconds = 1, StaggerSeconds = .5f, TouchDistance = .75f;

        public static float Duration(int owed) => owed <= 0 ? 0 : BaseSeconds + ExtraSeconds * (owed - 1);

        private SprayState state;
        private Movement movement;
        private Network.Avatar avatar;
        private Posture posture;
        private readonly List<Vector3> trail = new();
        private Door[] doors = Array.Empty<Door>();
        private StallDoor[] stalls = Array.Empty<StallDoor>();
        private float heading, nextPuff, nextSound, nextBump;
        private bool launched;
        private SprayPhase shown;

        private float Age => (float)(Mess.Now - state.Start);
        private bool IsAuthority => avatar.IsSpawned ? avatar.IsServer : movement.Controlled;
        public SprayPhase Phase
        {
            get
            {
                if (state.Seconds <= 0 || Match.Frozen) return SprayPhase.None;
                float age = Age;
                return age < WarningSeconds ? SprayPhase.Warning : age < WarningSeconds + state.Seconds ? SprayPhase.Spraying :
                    age < WarningSeconds + state.Seconds + RecoverySeconds ? SprayPhase.Recovery : SprayPhase.None;
            }
        }
        /// <summary>The body is out of its owner's hands: no walking, no tools, only steering.</summary>
        public bool OutOfHands => Phase is SprayPhase.Spraying or SprayPhase.Recovery;
        /// <summary>0 to 1 through the warning.</summary>
        public float Build => Phase == SprayPhase.Warning ? Mathf.Clamp01(Age / WarningSeconds) : 0;
        public float Remaining => Phase == SprayPhase.Spraying ? WarningSeconds + state.Seconds - Age : 0;
        public float Seconds => state.Seconds;

        private void Awake()
        {
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
            avatar = GetComponent<Network.Avatar>();
        }

        /// <summary>Authority only.</summary>
        public void Begin(int owed) => Begin(new SprayState { Start = Mess.Now, Seconds = Duration(owed) });
        internal void Begin(SprayState next)
        {
            if (!IsAuthority || next.Seconds <= 0) return;
            Apply(next);
            if (avatar.IsSpawned) avatar.SharedSpray.Value = next;
        }

        /// <summary>Authority: a task finished on the stroke of the bell is still on its way here when the bell is judged.</summary>
        internal void Settle(int owed)
        {
            if (!IsAuthority || Phase != SprayPhase.Warning || Age > LateSeconds) return;
            var next = owed > 0 ? new SprayState { Start = state.Start, Seconds = Duration(owed) } : default;
            Apply(next);
            if (avatar.IsSpawned) avatar.SharedSpray.Value = next;
        }

        internal void Apply(SprayState next)
        {
            state = next;
            launched = false;
            trail.Clear();
        }

        private void Update()
        {
            var phase = Phase;
            if (phase != shown)
            {
                if (phase == SprayPhase.Warning) GameAudio.Play(Sound.Rumble, transform.position);
                if (phase == SprayPhase.Spraying && IsAuthority) Eject();
                if (phase == SprayPhase.None) PassDoors(false);
                shown = phase;
            }
            if (phase != SprayPhase.Spraying) return;
            if (IsAuthority)
            {
                LeaveTrail();
                OpenDoors();
                Bump();
            }
            if (!RuntimeMode.Dedicated) Show();
        }

        // Off the toilet, the chair or the bed, whether or not there is room to stand up politely.
        private void Eject()
        {
            doors = FindObjectsByType<Door>(FindObjectsSortMode.None);
            stalls = FindObjectsByType<StallDoor>(FindObjectsSortMode.None);
            GetComponent<Network.ToiletingSync>()?.Interrupt();
            if (GetComponent<FurniturePose>() is not { Active: true } pose) return;
            if (pose.Toilet != null) pose.Toilet.Eject(movement);
            else pose.Seat.Eject(movement);
        }

        private void LeaveTrail()
        {
            var at = transform.position;
            if (posture.IsResting || trail.Count > 0 && Flat(trail[^1] - at) < Step) return;
            foreach (var patch in trail)
                if (Flat(patch - at) < Overlap && Mathf.Abs(patch.y - at.y) < .5f) return;
            var floor = MessLook.FloorBelow(at);
            if (at.y - floor.y > .6f) return;
            trail.Add(at);
            MessSinkRegistry.Current?.AddPortion(MessKind.LooseStool, floor, -1, movement,
                new Portion(StoolOutput.AuthorOf(movement), StoolKind.Loose, PatchAmount));
        }

        // Closed doors burst open. Locked ones are walls, except the latch of a stall the player sits behind.
        private void OpenDoors()
        {
            foreach (var door in doors)
                if (door && !door.IsOpen && !door.Locked && Pushes(door.Panel)) door.SetOpen(true);
            foreach (var stall in stalls)
                if (stall && (stall.State == StallDoorState.Closed || stall.State == StallDoorState.Locked && stall.Contains(movement)) &&
                    stall.DoorColliderPivot && Pushes(stall.DoorColliderPivot.GetComponent<Collider>())) stall.ApplySharedState(StallDoorState.Open);
        }

        // A leaf that swings towards the runner would throw them back into the room. Locked doors stay walls.
        private readonly List<Collider> passed = new();
        private void PassDoors(bool pass)
        {
            var body = GetComponent<CharacterController>();
            foreach (var panel in passed) if (panel) Physics.IgnoreCollision(body, panel, false);
            passed.Clear();
            if (!pass) return;
            foreach (var door in FindObjectsByType<Door>(FindObjectsSortMode.None))
                if (door.Panel && !door.Locked)
                {
                    Physics.IgnoreCollision(body, door.Panel, true);
                    passed.Add(door.Panel);
                }
        }

        private bool Pushes(Collider panel)
        {
            if (!panel) return false;
            var chest = transform.position + Vector3.up;
            var way = panel.ClosestPoint(chest) - chest;
            way.y = 0;
            return way.sqrMagnitude < .95f * .95f && (way.sqrMagnitude < .45f * .45f || Vector3.Dot(way.normalized, transform.forward) > .3f);
        }

        private void Bump()
        {
            if (Time.time < nextBump || movement.Stunned) return;
            if (Touching() is not { } other) return;
            nextBump = Time.time + 1.2f;
            other.GetComponent<Network.Avatar>()?.Stagger(StaggerSeconds);
            avatar.Stagger(StaggerSeconds);
        }

        private Movement Touching()
        {
            foreach (var other in FindObjectsByType<Network.Avatar>(FindObjectsSortMode.None))
            {
                var way = other.transform.position - transform.position;
                if (other != avatar && Mathf.Abs(way.y) < 1 && Flat(way) < TouchDistance) return other.GetComponent<Movement>();
            }
            return null;
        }

        /// <summary>Owner only, every frame while <see cref="OutOfHands"/>. Input can bend the course and nothing else.</summary>
        internal void Drive(Vector2 look, float strafe, float seconds)
        {
            if (seconds <= 0 || posture.IsResting || movement.IsTraversing || movement.Immobile) return;
            if (!launched)
            {
                launched = true;
                if (movement.IsCrouching) movement.SetCrouching(false);
                else if (posture.IsSquatting) posture.Set(PostureState.Standing);
                heading = transform.eulerAngles.y;
                PassDoors(true);
                if (Phase == SprayPhase.Spraying) movement.Hop(3);
            }
            float most = TurnRate * seconds;
            float turn = Mathf.Clamp(look.x * movement.Sensitivity + strafe * most, -most, most);
            heading += turn;
            // A bounce turns the course at once and the body, with the camera, right after it.
            transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(transform.eulerAngles.y + turn, heading, 900 * seconds), 0);
            movement.SetPitch(movement.Pitch - look.y * movement.Sensitivity);
            float slowing = Phase == SprayPhase.Recovery ? Mathf.Clamp01(1 - (Age - WarningSeconds - state.Seconds) / RecoverySeconds) : 1;
            var way = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            var wall = movement.Drive(way * (Speed * slowing), seconds, out _);
            if (Phase == SprayPhase.Spraying && Touching() is { } other) wall = transform.position - other.transform.position;
            wall.y = 0;
            wall.Normalize();
            if (wall == Vector3.zero || Vector3.Dot(way, wall) > -.1f) return;
            // Never straight back along the old trail: doing nothing must not be the tidy way out.
            float askew = UnityEngine.Random.Range(20f, 50f) * (UnityEngine.Random.value < .5f ? -1 : 1);
            var back = Quaternion.Euler(0, askew, 0) * Vector3.Reflect(way, wall);
            way = Vector3.Dot(back, wall) > .1f ? back : Quaternion.Euler(0, -2 * askew, 0) * back;
            heading = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        private void Show()
        {
            if (Time.time >= nextSound)
            {
                nextSound = Time.time + .42f;
                GameAudio.Play(Sound.Spray, transform.position);
            }
            if (Time.time < nextPuff) return;
            nextPuff = Time.time + .09f;
            var tint = Color.Lerp(new Color(.42f, .2f, .08f), LobbyPalette.ForAuthor(StoolOutput.AuthorOf(movement)), .7f);
            MessFx.Splash(transform.position + Vector3.up * .72f - transform.forward * .2f, tint, 9)?.Aim(-transform.forward - Vector3.up * .25f, 3.2f);
        }

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;
    }
}
