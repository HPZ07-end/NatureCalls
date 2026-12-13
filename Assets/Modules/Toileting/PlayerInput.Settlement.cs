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
        public bool BeginGranted(Toilet targetToilet, Urinal targetUrinal)
        {
            if (Map.MapRules.Current.Full && targetUrinal == null) return BeginToileting(targetToilet, urineMode, Random.value < ToiletingFx.ButtSplashChance);
            if (posture.IsCrawling) return false;
            toilet = targetToilet; urinal = targetUrinal; requested = -1; UrineFlowing = false; wetCount = 0;
            if (toilet != null && !toilet.Seat(movement)) return false;
            if (urinal != null && !urinal.Occupy(movement)) return false;
            Phase = (urineMode || targetUrinal != null) ? Stage.Urinating : Stage.Squatting;
            movement.Aiming = Phase == Stage.Urinating;
            movement.Immobile = false;
            if (Phase == Stage.Squatting) posture.Set(PostureState.Squatting);
            if (!Online && needs != null) needs.Toileting = true;
            accuracy = new Accuracy(Phase == Stage.Urinating ? NeedsRules.UrinatingSeconds : 9999f);
            initialLanding = urinal != null ? urinal.TargetCenter : ButtLanding();
            shuffleOrigin = movement.transform.position;
            CurrentLanding = initialLanding; correction = Vector2.zero;
            noiseSeed = new Vector2(Random.Range(0f, 100f), Random.Range(0f, 100f));
            if (needs != null) needs.Aiming = Phase == Stage.Urinating || Phase == Stage.Aiming;
            if (flowOnGrant && Phase == Stage.Urinating) UrineFlowing = true;
            flowOnGrant = false;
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
            if (Phase == Stage.Urinating)
            {
                var ray = movement.ViewRay;
                var spread = new Vector3(drift.x, 0, drift.y) * .5f;
                bool hasTarget = toilet != null || urinal != null;
                float reach = Mathf.Max(NeedsRules.TargetRadius, .25f) * 1.2f;
                if (seatedUrine && toilet != null)
                {
                    // Sitting on the toilet: it goes into the bowl.
                    CurrentLanding = TargetCenter + spread * .3f; urineInside = true;
                }
                else
                {
                    // In the target when the crosshair points at the opening: the view ray passes close to it. Colliders
                    // are ignored here — a toilet's box usually covers the lid and tank above the water.
                    float along = Vector3.Dot(TargetCenter - ray.origin, ray.direction);
                    var closest = ray.origin + ray.direction * Mathf.Max(0f, along);
                    bool onTarget = hasTarget && along > 0f && along < 3f && Vector3.Distance(closest, TargetCenter) <= reach;
                    if (onTarget)
                    {
                        // Aimed means in: the jitter only wobbles the stream inside the opening.
                        var at = toilet != null ? new Vector3(closest.x, TargetCenter.y, closest.z) : closest;
                        CurrentLanding = TargetCenter + Vector3.ClampMagnitude(at + spread - TargetCenter, NeedsRules.TargetRadius * .6f);
                        urineInside = true;
                    }
                    else
                    {
                        // Elsewhere: the first solid surface on the view ray (not your own body), but a stream only
                        // carries about StreamReach metres: aiming farther lands it on the floor at that distance.
                        var mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer) & ~(1 << NatureCalls.Camera.CameraController.LocalBodyLayer);
                        bool struck = Physics.Raycast(ray, out var hit, 3f, mask, QueryTriggerInteraction.Ignore);
                        var body = movement.transform.position;
                        var point = struck ? hit.point : ray.GetPoint(3f);
                        var flat = Vector3.ProjectOnPlane(point - body, Vector3.up);
                        if (!struck || flat.magnitude > StreamReach)
                            point = FloorUnder(body + (flat.sqrMagnitude > .0001f ? flat.normalized : movement.transform.forward) * Mathf.Min(StreamReach, Mathf.Max(.3f, flat.magnitude)));
                        CurrentLanding = point + spread;
                        urineInside = false;
                    }
                }
            }
            else CurrentLanding = ButtLanding() + new Vector3(offset.x, 0, offset.y); // follows the shuffled body
            if (Phase == Stage.Urinating && !UrineFlowing) return; // still aiming: nothing comes out yet
            accuracy.Sample(seconds, Phase == Stage.Urinating ? urineInside : Vector3.Distance(CurrentLanding, TargetCenter) <= TargetRadius);
            if (Phase == Stage.Urinating && UrineFlowing && !urineInside) MaybeWet(FloorUnder(CurrentLanding));
            if (accuracy.Complete && !Releasing && (!Map.MapRules.Current.Full || urinal != null)) FinishToileting(); // Full toileting has its own settlement timer.
        }
        private bool urineInside, flowOnGrant;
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
        private Vector3 lastWet;
        private int wetCount;
        /// <summary>Second C: decide where it lands now, show it leaving the buttocks, settle once it has fallen.</summary>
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
        private void BeginRelease()
        {
            accuracy = Accuracy.Fixed(ReleaseAccuracy());
            AnnounceDrop();
            ReleaseDuration = StoolRules.ReleaseSeconds(LastDropKind) * ReleaseScale;
            if (ReleaseDuration <= 0) FinishToileting(); else releaseRemaining = ReleaseDuration;
        }
        private void AnnounceDrop()
        {
            LastDropPoint = CurrentLanding; LastDropInBowl = toilet != null && accuracy.Value >= NeedsRules.PerfectAccuracy;
            LastDropKind = needs != null ? needs.NextStoolKind : StoolKind.Soft; DropSerial++; dropAnnounced = true;
        }
        /// <summary>Urine that misses the target wets the floor where it lands, while it lands (not after).</summary>
        private void MaybeWet(Vector3 point)
        {
            if (wetCount >= 12 || (wetCount > 0 && Vector3.Distance(Vector3.ProjectOnPlane(point, Vector3.up), Vector3.ProjectOnPlane(lastWet, Vector3.up)) < .3f)) return; // close enough to join into one trail (UrineTrails)
            lastWet = point; wetCount++;
            if (Online) facilities.GetComponent<ToiletingSync>().RequestUrineSplash(point);
            else MessSinkRegistry.Current?.AddMess(MessKind.Puddle, point, -1, movement);
        }
        public const float ToiletShuffleRadius = .7f;
        /// <summary>How far a stream carries from the body (metres, provisional).</summary>
        public const float StreamReach = 1.6f;
        public const float ShuffleSpeed = .6f, SquatShuffleRadius = .25f, UrineShuffleRadius = .35f;
        private Vector3 shuffleOrigin;
        /// <summary>WASD while toileting: a small posture shift around where the player started.</summary>
        public void Shuffle(Vector2 keys, float seconds)
        {
            if (keys.sqrMagnitude < .0001f) return; // also while pooping: the stool follows the buttocks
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
            float radius = Phase == Stage.Urinating && !seatedUrine ? UrineShuffleRadius : toilet != null ? ToiletShuffleRadius : SquatShuffleRadius;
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
            if (!urineMode && !dropAnnounced) { if (accuracy != null && accuracy.Duration > 1000f) accuracy = Accuracy.Fixed(ReleaseAccuracy()); AnnounceDrop(); }
            dropAnnounced = false; releaseRemaining = -1;
            if (seatedUrine)
            {
                if (Online) facilities.GetComponent<ToiletingSync>().ReportSeatedUrination(accuracy.Value, position);
                else ApplyUrination(movement, toilet, null, accuracy.Value, position);
                seatedUrine = false; urineMode = false; UrineFlowing = false;
                accuracy = new Accuracy(9999f); Phase = Stage.Squatting; if (needs != null) needs.Aiming = false;
                return; // still squatting: C poops, Esc stands up
            }
            if (Online) facilities.GetComponent<ToiletingSync>().ReportResult(accuracy.Value, position);
            else if (urineMode) ApplyUrination(movement, toilet, urinal, accuracy.Value, position);
            else ApplyResult(movement, toilet, urinal, accuracy.Value, position, ToiletIndex(toilet));
            if (!Online) { toilet?.Release(movement); urinal?.Release(movement); if (needs != null) needs.Toileting = false; }
            // The completion RPC precedes posture replication, so the server can still validate its reservation.
            posture.Set(PostureState.Standing);
            movement.Immobile = false; movement.Aiming = false; if (needs != null) needs.Aiming = false; Phase = Stage.None; urineMode = false;
            toilet = null; urinal = null;
        }
        /// <summary>Esc: leave a squat, a look-down or a urine aim that has not started yet.</summary>
        public bool CancelAim()
        {
            if (Releasing) return false;
            if (Phase == Stage.Squatting || Phase == Stage.Aiming || (Phase == Stage.Urinating && !UrineFlowing)) { CancelToileting(); return true; }
            return false;
        }
        private void CancelToileting()
        {
            releaseRemaining = -1; dropAnnounced = false;
            toilet?.Release(movement); urinal?.Release(movement);
            if (needs != null) { needs.Toileting = false; needs.Aiming = false; }
            posture.Set(PostureState.Standing); movement.Immobile = false; movement.Aiming = false; Phase = Stage.None; toilet = null; urinal = null; urineMode = false;
        }
        public static void ApplyUrination(Movement player, Toilet targetToilet, Urinal targetUrinal, float value, Vector3 position)
        {
            var playerNeeds = player.GetComponent<PlayerNeeds>(); if (playerNeeds == null || !playerNeeds.Ticking) return;
            playerNeeds.CompleteUrination();
            if (targetToilet != null && value >= NeedsRules.UrinalAccuracy) targetToilet.AddBowlUrine();
            // Floor wetting happens live while the stream misses (PlayerInput.MaybeWet / DoorSync.RequestUrineSplash).
        }
        public static int ToiletIndex(Toilet target)
        {
            if (target == null) return -1;
            if (MessSinkRegistry.Current != null) return MessSinkRegistry.Current.ToiletIndex(target);
            var toilets = FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID);
            return System.Array.IndexOf(toilets, target);
        }
        public static void ApplyResult(Movement player, Toilet targetToilet, Urinal targetUrinal, float value, Vector3 position, int toiletIndex)
        {
            var authority = player.GetComponent<DoorSync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var playerNeeds = player.GetComponent<PlayerNeeds>();
            var world = FindFirstObjectByType<Playground>();
            if (playerNeeds == null || !playerNeeds.Ticking) return;
            if (targetUrinal != null)
            {
                playerNeeds.CompleteUrination(); // floor wetting already happened live while the stream missed
                return;
            }
            bool inStall = targetToilet != null;
            var stool = StoolOutput.Roll(player); // StoolKind, drawn before urgency clears
            playerNeeds.CompleteToileting(inStall);
            if (!inStall) { StoolOutput.Floor(player, position, stool); return; }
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
            if (kind != MessKind.Dropping) { StoolOutput.Bowl(targetToilet, stool); targetToilet.AddBowlStool(); }
        }
    }
}
