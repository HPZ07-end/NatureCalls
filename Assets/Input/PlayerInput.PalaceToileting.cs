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
        public const float PalaceBowelSeconds = 5f, PalaceUrineSeconds = 3f;
        public bool PalaceButtSplash { get; private set; }
        private readonly System.Collections.Generic.List<Collider> palaceToiletCollisions = new();
        private void UpdatePalaceToiletCollision()
        {
            var capsule = GetComponent<CharacterController>();
            for (int i = palaceToiletCollisions.Count - 1; i >= 0; i--)
            {
                var shape = palaceToiletCollisions[i];
                if (shape != null && shape.bounds.Intersects(capsule.bounds)) continue;
                if (shape != null) Physics.IgnoreCollision(capsule, shape, false);
                palaceToiletCollisions.RemoveAt(i);
            }
            var target = Toilet.AtPlayer(movement);
            if (target == null || !posture.IsSquatting || !GetComponent<PlayerAppearance>().PalacePantsLowered) return;
            // The imported model's solid box covers the bowl opening. Preserve walls/floors, not that coarse box.
            foreach (var shape in target.GetComponentsInChildren<Collider>())
                if (!shape.isTrigger && !palaceToiletCollisions.Contains(shape))
                {
                    Physics.IgnoreCollision(capsule, shape, true);
                    palaceToiletCollisions.Add(shape);
                }
        }
        private void RestorePalaceToiletCollision()
        {
            var capsule = GetComponent<CharacterController>();
            foreach (var shape in palaceToiletCollisions) if (shape != null) Physics.IgnoreCollision(capsule, shape, false);
            palaceToiletCollisions.Clear();
        }
        public string PalaceToiletPrompt
        {
            get
            {
                if (!PalaceTrial) return "";
                if (IsToileting) return $"{(urineMode ? "小便" : "大便")}中  {Elapsed:F1}/{Duration:F0} 秒";
                if (Unwiped) return $"尚需擦拭 {needs.PaperRequired} 次 · 厕纸 {PaperRemainingUses} 份";
                var target = Toilet.AtPlayer(movement);
                if (target == null) return "";
                if (target.IsBroken) return "马桶损坏 · 先维修";
                if (target.IsBackflow) return "马桶倒灌 · 先清理";
                if (!target.CanSeat(movement)) return "马桶正在被使用";
                if (GetComponent<PlayerAppearance>().PalacePantsAmount < .95f) return "双键下拉脱裤 · 等待外裤完全脱下";
                if (movement.Airborne) return "等待双脚落地后再按 C";
                if (CanBeginPalaceToileting(movement, target, false)) return "已对准 · C 开始大便";
                if (CanBeginPalaceToileting(movement, target, true)) return "已对准 · V 开始小便";
                return posture.IsSquatting ? "臀部未对准开口 · 松开 Ctrl 调整位置后再蹲下" : "左 Ctrl 下蹲后按 C · 左 Shift 才是憋便";
            }
        }

        // Shared by the local input and server: no hand target and no teleport onto the seat.
        public static float PalaceBowelAccuracy(Movement player, Toilet target)
        {
            float distance = Vector3.ProjectOnPlane(player.transform.position - player.transform.forward * NeedsRules.ButtOffset - target.TargetCenter, Vector3.up).magnitude;
            return distance <= target.TargetRadius ? 1 : distance <= target.TargetRadius * 1.6f ? (NeedsRules.PerfectAccuracy + NeedsRules.FloorAccuracy) / 2f : 0;
        }

        public static bool CanBeginPalaceToileting(Movement player, Toilet target, bool urine, float? lookPitch = null)
        {
            if (PalaceRound.Current == null || PalaceRound.Current.Ended || player == null || target == null ||
                player.IsTraversing || player.Immobile || player.Airborne || target.IsBroken || target.IsBackflow ||
                !target.Contains(player) || !target.CanSeat(player) || player.GetComponent<PlayerNeeds>()?.Vomiting == true ||
                player.GetComponent<PlayerAppearance>() is not { PalacePantsLowered: true } ||
                player.GetComponent<Posture>().IsResting) return false;
            if (urine)
            {
                if (lookPitch.HasValue && (!float.IsFinite(lookPitch.Value) || Mathf.Abs(lookPitch.Value) > player.PitchLimit)) return false;
                // Remote cameras are local-only. The request supplies pitch; body yaw/position still come from the player.
                var ray = lookPitch.HasValue ? new Ray(player.ViewOrigin,
                    Quaternion.Euler(lookPitch.Value, player.transform.eulerAngles.y, 0) * Vector3.forward) : player.ViewRay;
                float along = Vector3.Dot(target.TargetCenter - ray.origin, ray.direction);
                return along > 0 && along < 3 && Vector3.Distance(ray.GetPoint(along), target.TargetCenter) <= target.TargetRadius * 1.2f;
            }
            return player.GetComponent<Posture>().IsSquatting &&
                Vector3.ProjectOnPlane(player.transform.position - player.transform.forward * NeedsRules.ButtOffset - target.TargetCenter, Vector3.up).magnitude <= target.TargetRadius * 1.6f;
        }

        private bool TryStartPalaceToileting(bool urine)
        {
            if (IsToileting || Phase == Stage.Cleaning || requested >= 0 ||
                GetComponent<PlayerAppearance>().PalacePantsAmount < .95f) return false;
            var target = Toilet.AtPlayer(movement);
            // A crouch request normally waits for the swing foot. Explicit Ctrl+C
            // must apply that pose before the local/server start eligibility check.
            if (!urine && target != null && UnityEngine.InputSystem.Keyboard.current?.leftCtrlKey.isPressed == true)
            {
                palace.CancelStep();
                movement.SetPalaceCrouching(true);
                UpdatePalaceToiletCollision();
            }
            if (!CanBeginPalaceToileting(movement, target, urine)) return false;
            urineMode = urine;
            if (Online)
            {
                requested = Time.time;
                bool sent = urine ? facilities.RequestUrination(target) : facilities.RequestSeat(target);
                if (!sent) requested = -1;
                return sent;
            }
            return BeginPalaceToileting(target, urine, Random.value < ToiletingFx.ButtSplashChance);
        }

        public bool BeginPalaceToileting(Toilet target, bool urine, bool splash)
        {
            requested = -1;
            if (!CanBeginPalaceToileting(movement, target, urine)) return false;
            toilet = target; urinal = null; urineMode = urine; seatedUrine = false;
            PalaceButtSplash = splash;
            target.ApplySharedOccupant(movement);
            Phase = urine ? Stage.Urinating : Stage.Squatting;
            UrineFlowing = urine; wetCount = 0; dropAnnounced = false;
            accuracy = new Accuracy(urine ? PalaceUrineSeconds : PalaceBowelSeconds);
            shuffleOrigin = movement.transform.position;
            correction = Vector2.zero;
            CurrentLanding = urine ? target.TargetCenter : ButtLanding();
            needs.Toileting = true;
            HoldingUrine &= !urine; HoldingBowel &= urine;
            SetPalaceHolding((byte)((HoldingUrine ? 1 : 0) | (HoldingBowel ? 2 : 0)));
            if (!urine)
            {
                ReleaseDuration = PalaceBowelSeconds;
                releaseRemaining = PalaceBowelSeconds;
                AnnounceDrop();
            }
            return true;
        }

        private void TickPalaceToileting(float seconds)
        {
            if (!IsToileting) return;
            TickAim(seconds, Vector2.zero);
            if (!urineMode) releaseRemaining = Mathf.Max(0, PalaceBowelSeconds - accuracy.Elapsed);
            if (!accuracy.Complete) return;
            float result = urineMode ? accuracy.Value : ReleaseAccuracy();
            if (Online) facilities.ReportResult(result, FloorUnder(CurrentLanding));
            else
            {
                ApplyPalaceResult(movement, toilet, urineMode, result, FloorUnder(CurrentLanding), PalaceButtSplash);
                toilet.Release(movement);
            }
            needs.Toileting = false;
            Phase = Stage.None; releaseRemaining = -1; UrineFlowing = false;
            movement.Aiming = false; dropAnnounced = false; toilet = null; urineMode = false;
        }

        private void CancelPalaceToileting()
        {
            if (Online) facilities.RequestCancelPalaceToileting(); else toilet?.Release(movement);
            needs.Toileting = false; Phase = Stage.None; releaseRemaining = -1;
            UrineFlowing = false; movement.Aiming = false; toilet = null; urineMode = false;
        }

        public static void ApplyPalaceResult(Movement player, Toilet target, bool urine, float result, Vector3 point, bool splash)
        {
            var authority = player.GetComponent<FacilitySync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var state = player.GetComponent<PlayerNeeds>();
            if (state == null || !state.Ticking || target == null) return;
            if (urine)
            {
                state.CompletePalaceRelief(true);
                if (result >= NeedsRules.UrinalAccuracy) target.AddBowlUrine();
                return; // Missed urine creates its trail while the stream is flowing.
            }
            state.CompletePalaceRelief(false);
            var kind = NeedsRules.Defecation(result);
            int index = ToiletIndex(target);
            if (kind == MessKind.Dropping) StoolOutput.Floor(player, point, state.NextStoolKind);
            else
            {
                if (kind == MessKind.DirtyToilet) MessSinkRegistry.Current?.AddMess(kind, target.TargetCenter, index, player);
                target.AddBowlStool();
                // Palace clogging is governed by actual flushes, not the legacy stool-load path.
            }
            state.MarkUnwiped(null); // Palace keeps this state when the player walks away.
            state.SetPaperRequired(kind == MessKind.None ? (splash ? 3 : 2) : 4);
            state.SetUnwipedPipe(null); // Paper stays in the bowl; future clogging must not count it twice.
            state.SetPalaceWipeToilet(target);
        }
    }
}
