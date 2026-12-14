using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        public const float BowelSeconds = 5f, UrineSeconds = 3f;
        public bool ButtSplash { get; private set; }
        private readonly System.Collections.Generic.List<Collider> toiletCollisions = new();
        private void UpdateToiletCollision()
        {
            var capsule = GetComponent<CharacterController>();
            for (int i = toiletCollisions.Count - 1; i >= 0; i--)
            {
                var shape = toiletCollisions[i];
                if (shape != null && shape.bounds.Intersects(capsule.bounds)) continue;
                if (shape != null) Physics.IgnoreCollision(capsule, shape, false);
                toiletCollisions.RemoveAt(i);
            }
            var target = Toilet.AtPlayer(movement);
            if (target == null || !posture.IsSquatting || !GetComponent<PlayerAppearance>().PantsLowered) return;
            // The imported model's solid box covers the bowl opening. Preserve walls/floors, not that coarse box.
            foreach (var shape in target.GetComponentsInChildren<Collider>())
                if (!shape.isTrigger && !toiletCollisions.Contains(shape))
                {
                    Physics.IgnoreCollision(capsule, shape, true);
                    toiletCollisions.Add(shape);
                }
        }
        private void RestoreToiletCollision()
        {
            var capsule = GetComponent<CharacterController>();
            foreach (var shape in toiletCollisions) if (shape != null) Physics.IgnoreCollision(capsule, shape, false);
            toiletCollisions.Clear();
        }
        public string ToiletPrompt
        {
            get
            {
                if (!Map.MapRules.Current.Full) return "";
                if (IsToileting) return $"{(urineMode ? "小便" : "大便")}中  {Elapsed:F1}/{Duration:F0} 秒";
                if (Unwiped) return $"尚需擦拭 {needs.PaperRequired} 次 · 厕纸 {PaperRemainingUses} 份";
                var pose=GetComponent<FurniturePose>();
                var target=pose?.Toilet ?? Toilet.AtPlayer(movement);
                if(target==null)return "";
                if(target.Occupant!=movement && !NatureCalls.UI.ToiletDetails.IsSelected(target,movement))return "";
                if(target.Occupant==movement && target.Seated)
                {
                    if(!target.SeatReady)return "入座/起身中";
                    if(Map.MapRules.Current.Clothing && GetComponent<PlayerAppearance>().PantsAmount<.95f)return "已坐好 · 双键下拉脱裤，再按 C 排便";
                    return "C 大便 · V 小便 · 擦净后空手短点空白起身";
                }
                if(target.IsBroken)return "马桶损坏 · 先维修";
                if(target.IsBackflow)return "马桶倒灌 · 先清理";
                if(target.IsOccupied)return "马桶正在被使用";
                return target.CanSit(movement) ? "C 坐上马桶" : "靠近并看向马桶 · C 入座";
            }
        }

        // Shared by the local input and server: no hand target and no teleport onto the seat.
        public static float BowelAccuracy(Movement player, Toilet target)
        {
            if(target.Seated && target.Occupant==player)return 1;
            float distance = Vector3.ProjectOnPlane(player.transform.position - player.transform.forward * NeedsRules.ButtOffset - target.TargetCenter, Vector3.up).magnitude;
            return distance <= target.TargetRadius ? 1 : distance <= target.TargetRadius * 1.6f ? (NeedsRules.PerfectAccuracy + NeedsRules.FloorAccuracy) / 2f : 0;
        }

        public static bool CanBeginToileting(Movement player, Toilet target, bool urine, float? lookPitch = null)
        {
            if (!Map.MapRules.Current.Full || NatureCalls.Map.Match.Frozen || player == null || target == null ||
                MapRules.Current.Prison && Prison.Current.Driving(player) ||
                player.IsTraversing || player.Immobile || player.Airborne || target.IsBroken || target.IsBackflow ||
                !target.Contains(player) || !target.CanSeat(player) || player.GetComponent<PlayerNeeds>()?.Vomiting == true ||
                Map.MapRules.Current.Clothing && player.GetComponent<PlayerAppearance>() is not { PantsLowered: true } ||
                (player.GetComponent<Posture>().IsResting && !(target.Seated && target.Occupant==player))) return false;
            if(target.Seated && target.Occupant==player)return target.SeatReady && player.GetComponent<FurniturePose>()?.Settled==true;
            if (urine)
            {
                if (lookPitch.HasValue && (!float.IsFinite(lookPitch.Value) || Mathf.Abs(lookPitch.Value) > player.PitchLimit)) return false;
                // Remote cameras are local-only. The request supplies pitch; body yaw/position still come from the player.
                var ray = lookPitch.HasValue ? new Ray(player.ViewOrigin,
                    Quaternion.Euler(lookPitch.Value, player.transform.eulerAngles.y, 0) * Vector3.forward) : player.ViewRay;
                float along = Vector3.Dot(target.TargetCenter - ray.origin, ray.direction);
                return along > 0 && along < 3 && Vector3.Distance(ray.GetPoint(along), target.TargetCenter) <= target.TargetRadius * 1.2f;
            }
            return false; // Full bowel relief requires an actual reserved seat.
        }

        private bool TryStartToileting(bool urine)
        {
            if (IsToileting || Phase == Stage.Cleaning || requested >= 0) return false;
            var pose=GetComponent<FurniturePose>();
            var target=pose?.Toilet ?? Toilet.AtPlayer(movement);
            if (!urine && target == null)
                target = System.Array.Find(FindObjectsByType<Toilet>(FindObjectsSortMode.None), candidate => candidate.CanSit(movement));
            if(!urine && pose?.Toilet==null)
            {
                if(target==null || !target.CanSit(movement))return false;
                controls.CancelStep();
                return Online ? facilities.GetComponent<ToiletingSync>().RequestSit(target,false) : target.Sit(movement);
            }
            if (Map.MapRules.Current.Clothing && GetComponent<PlayerAppearance>().PantsAmount<.95f || !CanBeginToileting(movement,target,urine))return false;
            urineMode = urine;
            if (Online)
            {
                requested = Time.time;
                bool sent = urine ? facilities.GetComponent<ToiletingSync>().RequestUrination(target) : facilities.GetComponent<ToiletingSync>().RequestSeat(target);
                if (!sent) requested = -1;
                return sent;
            }
            return BeginToileting(target, urine, Random.value < ToiletingFx.ButtSplashChance);
        }

        public bool BeginToileting(Toilet target, bool urine, bool splash)
        {
            requested = -1;
            if (!CanBeginToileting(movement, target, urine)) return false;
            toilet = target; urinal = null; urineMode = urine; seatedUrine = target.Seated && target.Occupant==movement;
            ButtSplash = splash;
            target.ApplySharedOccupant(movement);
            // compat: Stage.Squatting is the legacy bowel-process label; the seated body posture remains Seated.
            Phase = urine ? Stage.Urinating : Stage.Squatting;
            UrineFlowing = urine; wetCount = 0; dropAnnounced = false;
            accuracy = new Accuracy(urine ? UrineSeconds : BowelSeconds);
            shuffleOrigin = movement.transform.position;
            correction = Vector2.zero;
            CurrentLanding = urine ? target.TargetCenter : ButtLanding();
            needs.Toileting = true;
            HoldingUrine &= !urine; HoldingBowel &= urine;
            SetHolding((byte)((HoldingUrine ? 1 : 0) | (HoldingBowel ? 2 : 0)));
            if (!urine)
            {
                ReleaseDuration = BowelSeconds;
                releaseRemaining = BowelSeconds;
                AnnounceDrop();
            }
            return true;
        }

        private void TickFullToileting(float seconds)
        {
            if (!IsToileting) return;
            TickAim(seconds, Vector2.zero);
            if (!urineMode) releaseRemaining = Mathf.Max(0, BowelSeconds - accuracy.Elapsed);
            if (!accuracy.Complete) return;
            float result = urineMode ? accuracy.Value : ReleaseAccuracy();
            if (Online) facilities.GetComponent<ToiletingSync>().ReportResult(result, FloorUnder(CurrentLanding));
            else
            {
                ApplyResult(movement, toilet, urineMode, result, FloorUnder(CurrentLanding), ButtSplash);
                if(!toilet.Seated)toilet.Release(movement);
            }
            needs.Toileting = false;
            Phase = Stage.None; releaseRemaining = -1; UrineFlowing = false;
            movement.Aiming = false; dropAnnounced = false; toilet = null; urineMode = false;
        }

        private void CancelFullToileting()
        {
            if (Online) facilities.GetComponent<ToiletingSync>().RequestCancelToileting(); else if(toilet!=null && !toilet.Seated)toilet.Release(movement);
            needs.Toileting = false; Phase = Stage.None; releaseRemaining = -1;
            UrineFlowing = false; movement.Aiming = false; toilet = null; urineMode = false;
        }

        public static void ApplyResult(Movement player, Toilet target, bool urine, float result, Vector3 point, bool splash)
        {
            var authority = player.GetComponent<DoorSync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var state = player.GetComponent<PlayerNeeds>();
            if (state == null || !state.Ticking || target == null) return;
            if (urine)
            {
                state.CompleteRelief(true);
                if (result >= NeedsRules.UrinalAccuracy) target.AddBowlUrine();
                return; // Missed urine creates its trail while the stream is flowing.
            }
            var stool = state.NextStoolKind;
            state.CompleteRelief(false);
            var kind = NeedsRules.Defecation(result);
            int index = ToiletIndex(target);
            if (kind == MessKind.Dropping) StoolOutput.Floor(player, point, state.NextStoolKind);
            else
            {
                if (kind == MessKind.DirtyToilet) MessSinkRegistry.Current?.AddMess(kind, target.TargetCenter, index, player);
                target.AddBowlStool();
                if (MapRules.Current.Prison)
                {
                    var settings = MapRules.Current.PrisonSettings;
                    Prison.Current.Load(target, settings.StoolLoad * settings.Body(player.GetComponent<PlayerAppearance>().BodyType).Load);
                }
                if (!MapRules.Current.Network) StoolOutput.Bowl(target, stool);
            }
            state.MarkUnwiped(null); // Full toileting keeps this state when the player walks away.
            state.SetPaperRequired(kind == MessKind.None ? (splash ? 3 : 2) : 4);
            state.SetUnwipedPipe(MapRules.Current.Network ? null : target.ConnectedPipe);
            state.SetWipeToilet(target);
        }
    }
}
