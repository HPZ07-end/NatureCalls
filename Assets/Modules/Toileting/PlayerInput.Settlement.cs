using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private Vector3 ButtLanding()
        {
            var point = movement.transform.position - movement.transform.forward * NeedsRules.ButtOffset;
            point.y = toilet != null ? toilet.TargetCenter.y : movement.transform.position.y;
            return point;
        }
        public bool BeginGranted(Toilet targetToilet)
        {
            if (Map.MapRules.Current.Full) return BeginToileting(targetToilet, Random.value < ToiletingFx.ButtSplashChance);
            if (posture.IsCrawling || needs == null || !needs.CanRelease) return false;
            toilet = targetToilet; requested = -1;
            if (toilet != null && !toilet.Seat(movement)) return false;
            Phase = Stage.Squatting;
            movement.Aiming = false;
            movement.Immobile = false;
            posture.Set(PostureState.Squatting);
            needs.Toileting = true;
            accuracy = new Accuracy(9999f);
            initialLanding = ButtLanding();
            shuffleOrigin = movement.transform.position;
            CurrentLanding = initialLanding; correction = Vector2.zero;
            noiseSeed = new Vector2(Random.Range(0f, 100f), Random.Range(0f, 100f));
            needs.Aiming = false;
            return true;
        }
        public void TickAim(float seconds, Vector2 adjustment)
        {
            if (!IsToileting) return;
            correction += adjustment;
            float t = accuracy.Elapsed * 2;
            var appearance = GetComponent<PlayerAppearance>();
            var profile = CharacterProfile.For(appearance != null ? appearance.BodyType : LocalProfile.BodyType);
            var drift = new Vector2(Mathf.PerlinNoise(noiseSeed.x, t) * 2 - 1, Mathf.PerlinNoise(noiseSeed.y, t) * 2 - 1) * NeedsRules.DriftAmplitude(needs != null ? needs.Urgency : 0) * (1f + (needs != null ? needs.AimJitterIntensity : 0)) * (GetComponent<ToiletGaze>()?.DriftScale ?? 1f) / Mathf.Max(.01f, profile.AimSteadiness);
            var offset = correction + drift;
            CurrentLanding = ButtLanding() + new Vector3(offset.x, 0, offset.y);
            accuracy.Sample(seconds, Vector3.Distance(CurrentLanding, TargetCenter) <= TargetRadius);
            if (accuracy.Complete && !Releasing && !Map.MapRules.Current.Full) FinishToileting();
        }
        /// <summary>The latest squat release: where the stool left and whether it went into the bowl (for the falling-stool view).</summary>
        public Vector3 LastDropPoint { get; private set; }
        public bool LastDropInBowl { get; private set; }
        public int DropSerial { get; private set; }
        /// <summary>Scale on <see cref="StoolRules.ReleaseSeconds"/> (harder is slower); tests set 0 to settle at once.</summary>
        public static float ReleaseScale = 1f;
        /// <summary>Duration of the current / latest squat release.</summary>
        public float ReleaseDuration { get; private set; }
        public StoolKind LastDropKind { get; private set; }
        public bool Releasing => releaseRemaining >= 0;
        private float releaseRemaining = -1f;
        private bool dropAnnounced;

        /// <summary>Advances the release timer (driven by ToiletGaze every frame while squatting).</summary>
        public void TickRelease(float seconds)
        {
            if (Map.MapRules.Current.Full) return;
            if (!Releasing) return;
            releaseRemaining -= seconds;
            if (releaseRemaining <= 0)
            {
                // Settled where the buttocks ended up (WASD may have moved them during the release).
                releaseRemaining = -1; accuracy = Accuracy.Fixed(ReleaseAccuracy());
                LastDropPoint = CurrentLanding; LastDropInBowl = toilet != null && accuracy.Value >= NeedsRules.PerfectAccuracy;
                FinishToileting();
            }
        }
        private bool BeginRelease()
        {
            if (Online) facilities.GetComponent<ToiletingSync>().StartReleaseRpc();
            else if (!needs.Reserve()) return false;
            accuracy = Accuracy.Fixed(ReleaseAccuracy());
            AnnounceDrop();
            ReleaseDuration = StoolRules.ReleaseSeconds(LastDropKind) * ReleaseScale;
            if (ReleaseDuration <= 0) FinishToileting(); else releaseRemaining = ReleaseDuration;
            return true;
        }
        private void AnnounceDrop()
        {
            LastDropPoint = CurrentLanding; LastDropInBowl = toilet != null && accuracy.Value >= NeedsRules.PerfectAccuracy;
            LastDropKind = needs != null ? needs.NextStoolKind : StoolKind.Soft; DropSerial++; dropAnnounced = true;
        }
        public const float ToiletShuffleRadius = .7f;
        public const float ShuffleSpeed = .6f, SquatShuffleRadius = .25f;
        private Vector3 shuffleOrigin;
        /// <summary>WASD while toileting: a small posture shift around where the player started.</summary>
        public void Shuffle(Vector2 keys, float seconds)
        {
            if (keys.sqrMagnitude < .0001f) return; // also while pooping: the stool follows the buttocks
            if (toilet == null && needs != null)
            {
                MovementEffectRegistry.ForcedInput(movement, ref keys);
                var delta = movement.transform.TransformDirection(new Vector3(keys.x, 0, keys.y));
                GetComponent<CharacterController>().Move(delta * seconds * (needs.NextStoolKind == StoolKind.Loose ? 1f : .35f));
                return;
            }
            if (Map.MapRules.Current.Full)
            {
                var shift = movement.transform.TransformDirection(new Vector3(keys.x, 0, keys.y)) * .35f;
                var desired = movement.transform.position + shift;
                var flat = Vector3.ProjectOnPlane(desired - shuffleOrigin, Vector3.up);
                desired = shuffleOrigin + Vector3.ClampMagnitude(flat, .25f) + Vector3.up * (desired.y - shuffleOrigin.y);
                GetComponent<CharacterController>().Move(desired - movement.transform.position);
                return;
            }
            // On a toilet the squat may shuffle back over it (straddling, towards the tank); on the floor only a little.
            float radius = toilet != null ? ToiletShuffleRadius : SquatShuffleRadius;
            var next = movement.transform.position + movement.transform.TransformDirection(new Vector3(keys.x, 0, keys.y)).normalized * ShuffleSpeed * seconds;
            var offset = Vector3.ProjectOnPlane(next - shuffleOrigin, Vector3.up);
            if (offset.magnitude > radius) next = shuffleOrigin + offset.normalized * radius + Vector3.up * (next.y - shuffleOrigin.y);
            var controller = GetComponent<CharacterController>();
            bool was = controller != null && controller.enabled; if (was) controller.enabled = false;
            movement.transform.position = next;
            if (was) controller.enabled = true;
            Physics.SyncTransforms();
        }
        /// <summary>The floor under an aim point (where a puddle or a dropped stool ends up).</summary>
        private Vector3 FloorUnder(Vector3 point)
        {
            var mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer) & ~(1 << NatureCalls.Camera.CameraController.LocalBodyLayer);
            if (Map.MapRules.Current.Full && toilet != null)
            {
                foreach (var value in Physics.RaycastAll(point + Vector3.up * .5f, Vector3.down, 3f, mask, QueryTriggerInteraction.Ignore).OrderBy(value => value.distance))
                    if (!value.transform.IsChildOf(toilet.transform)) return value.point;
                return new Vector3(point.x, movement.transform.position.y, point.z);
            }
            return Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point : new Vector3(point.x, movement.transform.position.y, point.z);
        }
        /// <summary>Squat result at the moment of release: in the opening, on the rim, or past the bowl.</summary>
        private float ReleaseAccuracy()
        {
            if (toilet == null) return 0f;
            // Judged where the buttocks are (aim jitter only wobbles the view): aimed means in.
            var aimed = ButtLanding() + new Vector3(correction.x, 0, correction.y); // deliberate shifts count, the jitter does not
            float distance = Vector3.Distance(Vector3.ProjectOnPlane(aimed, Vector3.up), Vector3.ProjectOnPlane(TargetCenter, Vector3.up));
            return distance <= TargetRadius ? 1f : distance <= TargetRadius * 1.6f ? (NeedsRules.PerfectAccuracy + NeedsRules.FloorAccuracy) / 2f : 0f;
        }
        private void FinishToileting()
        {
            // Messes land where the aim went (the floor under it), not at the player's feet.
            var position = FloorUnder(CurrentLanding);
            if (!dropAnnounced) { if (accuracy != null && accuracy.Duration > 1000f) accuracy = Accuracy.Fixed(ReleaseAccuracy()); AnnounceDrop(); }
            dropAnnounced = false; releaseRemaining = -1;
            if (Online) facilities.GetComponent<ToiletingSync>().ReportResult(accuracy.Value, position);
            else ApplyResult(movement, toilet, accuracy.Value, position, ToiletIndex(toilet));
            if (!Online) toilet?.Release(movement);
            needs.Toileting = false;
            // The completion RPC precedes posture replication, so the server can still validate its reservation.
            posture.Set(PostureState.Standing);
            movement.Immobile = false; movement.Aiming = false; if (needs != null) needs.Aiming = false; Phase = Stage.None;
            toilet = null;
        }
        /// <summary>Esc: leave a squat or a look-down.</summary>
        public bool CancelAim()
        {
            if (Releasing) return false;
            if (Phase == Stage.Squatting || Phase == Stage.Aiming) { CancelToileting(); return true; }
            return false;
        }
        private void CancelToileting()
        {
            if (Online) facilities.GetComponent<ToiletingSync>().RequestCancelToileting();
            else needs?.CancelRelease();
            ResetSquat();
        }

        private void ResetSquat()
        {
            releaseRemaining = -1; dropAnnounced = false;
            toilet?.Release(movement);
            if (needs != null) { needs.Toileting = false; needs.Aiming = false; }
            posture.Set(PostureState.Standing); movement.Immobile = false; movement.Aiming = false; Phase = Stage.None; toilet = null;
        }
        public static int ToiletIndex(Toilet target)
        {
            if (target == null) return -1;
            if (MessSinkRegistry.Current != null) return MessSinkRegistry.Current.ToiletIndex(target);
            var toilets = FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID);
            return System.Array.IndexOf(toilets, target);
        }
        public static void ApplyResult(Movement player, Toilet targetToilet, float value, Vector3 position, int toiletIndex)
        {
            var authority = player.GetComponent<DoorSync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var playerNeeds = player.GetComponent<PlayerNeeds>();
            var world = FindFirstObjectByType<Playground>();
            if (playerNeeds == null || !playerNeeds.Ticking) return;
            bool inStall = targetToilet != null;
            var stool = StoolOutput.Roll(player);
            bool missed = !inStall || targetToilet.IsBackflow || (world != null && world.IsBackflow(toiletIndex)) ||
                NeedsRules.Defecation(value) == MessKind.Dropping;
            if (!playerNeeds.Settle(missed)) return;
            playerNeeds.MarkUnwiped(null);
            playerNeeds.SetPaperRequired(4);
            playerNeeds.CompleteToileting(inStall);
            if (!inStall) { StoolOutput.Trail(player, position, stool); return; }
            if (targetToilet.IsBackflow || (world != null && world.IsBackflow(toiletIndex)))
            {
                StoolOutput.Floor(player, position, stool);
                playerNeeds.AddDisgust(NeedsRules.OutsideStallDisgust);
                return; // Backflow makes this equivalent to outside defecation: no paper or pipe contribution.
            }
            if (world != null && world.IsDirty(toiletIndex)) { playerNeeds.AddDisgust(NeedsRules.DirtyToiletDisgust); playerNeeds.AddComfort(-.02f); }
            var kind = NeedsRules.Defecation(value);
            if (kind == MessKind.Dropping) playerNeeds.AddDisgust(NeedsRules.OutsideStallDisgust);
            if (kind == MessKind.Dropping) StoolOutput.Floor(player, position, stool);
            else world?.AddMess(kind, kind == MessKind.DirtyToilet ? targetToilet.TargetCenter : position, toiletIndex);
            playerNeeds.MarkUnwiped(targetToilet.GetComponentInParent<StallDoor>());
            playerNeeds.SetPaperRequired(NeedsRules.PaperRequiredForSaboteur(kind, RoleRegistry.IsSaboteur(player)));
            playerNeeds.SetUnwipedPipe(targetToilet.ConnectedPipe);
            if (kind != MessKind.Dropping) targetToilet.AddBowlStool(StoolOutput.Released(player, stool));
        }
    }
}
