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
        public const float BowelSeconds = 5f;
        public bool ButtSplash { get; private set; }
        public string ToiletPrompt
        {
            get
            {
                if (!Map.MapRules.Current.Full) return "";
                if (IsToileting) return $"排便中  {Elapsed:F1}/{Duration:F0} 秒";
                if (Unwiped) return WipePaper() != null ? "还没擦干净" : "附近没有厕纸，F 只能用手擦";
                var pose=GetComponent<FurniturePose>();
                var target=pose?.Toilet ?? Toilet.AtPlayer(movement);
                if(target==null)return "";
                if(target.Occupant!=movement && !NatureCalls.UI.ToiletDetails.IsSelected(target,movement))return "";
                if(target.Occupant==movement && target.Seated)
                {
                    if(!target.SeatReady)return "入座/起身中";
                    return needs.CanRelease ? "C 排便 · E 起身" : "E 起身";
                }
                if(target.IsBroken)return "马桶损坏 · 先维修";
                if(target.IsBackflow)return "马桶倒灌 · 先清理";
                if(target.IsOccupied)return "马桶正在被使用";
                return target.CanSit(movement) ? "C 坐上马桶" : "靠近并看向马桶 · C 入座";
            }
        }

        public static bool CanBeginToileting(Movement player, Toilet target)
        {
            if (!Map.MapRules.Current.Full || NatureCalls.Map.Match.Frozen || player == null || target == null ||
                MapRules.Current.Prison && Prison.Current.Driving(player) ||
                player.IsTraversing || player.Immobile || player.Airborne || target.IsBroken || target.IsBackflow ||
                !target.Contains(player) || !target.CanSeat(player) || player.GetComponent<PlayerNeeds>()?.Vomiting == true ||
                (player.GetComponent<Posture>().IsResting && !(target.Seated && target.Occupant==player))) return false;
            if(target.Seated && target.Occupant==player)return player.GetComponent<PlayerNeeds>().CanRelease && target.SeatReady && player.GetComponent<FurniturePose>()?.Settled==true;
            return false; // Full bowel relief requires an actual reserved seat.
        }

        private bool TryStartToileting()
        {
            if (IsToileting || Phase == Stage.Cleaning || requested >= 0) return false;
            var pose=GetComponent<FurniturePose>();
            var target=pose?.Toilet ?? Toilet.AtPlayer(movement);
            if (target == null)
                target = System.Array.Find(FindObjectsByType<Toilet>(FindObjectsSortMode.None), candidate => candidate.CanSit(movement));
            if(pose?.Toilet==null)
            {
                if (target == null)
                {
                    if (!CanReleaseOutside(movement)) return false;
                    if (!Online) return BeginOutside();
                    requested = Time.time;
                    if (facilities.GetComponent<ToiletingSync>().RequestOutside()) return true;
                    requested = -1;
                    return false;
                }
                if (!target.CanSit(movement)) return false;
                controls.CancelStep();
                return Online ? facilities.GetComponent<ToiletingSync>().RequestSit(target,false) : target.Sit(movement);
            }
            if (!CanBeginToileting(movement,target))return false;
            if (Online)
            {
                requested = Time.time;
                bool sent = facilities.GetComponent<ToiletingSync>().RequestSeat(target);
                if (!sent) requested = -1;
                return sent;
            }
            return BeginToileting(target, Random.value < ToiletingFx.ButtSplashChance);
        }

        internal static bool CanReleaseOutside(Movement player) =>
            player && !Map.Match.Frozen && !player.IsTraversing && !player.Immobile && !player.Airborne &&
            !player.GetComponent<Posture>().IsResting && player.GetComponent<PlayerNeeds>() is { CanRelease: true, Vomiting: false };

        internal bool BeginOutside(float grantedDuration = 0)
        {
            requested = -1;
            if (!CanReleaseOutside(movement) || (!Online && !needs.Reserve())) return false;
            toilet = null;
            Phase = Stage.Squatting;
            ReleaseDuration = grantedDuration > 0 ? grantedDuration : BowelSeconds / movement.PalaceEffects.Release(Time.time);
            accuracy = new Accuracy(ReleaseDuration);
            shuffleOrigin = movement.transform.position;
            CurrentLanding = ButtLanding();
            needs.Toileting = true;
            releaseRemaining = ReleaseDuration;
            AnnounceDrop();
            return true;
        }

        public bool BeginToileting(Toilet target, bool splash, float grantedDuration = 0)
        {
            requested = -1;
            if (!CanBeginToileting(movement, target) || (!Online && !needs.Reserve())) return false;
            toilet = target;
            ButtSplash = splash;
            target.ApplySharedOccupant(movement);
            // compat: Stage.Squatting is the legacy bowel-process label; the seated body posture remains Seated.
            Phase = Stage.Squatting;
            dropAnnounced = false;
            ReleaseDuration = grantedDuration > 0 ? grantedDuration : BowelSeconds / movement.PalaceEffects.Release(Time.time);
            accuracy = new Accuracy(ReleaseDuration);
            shuffleOrigin = movement.transform.position;
            CurrentLanding = target.TargetCenter;
            needs.Toileting = true;
            HoldingBowel = false;
            releaseRemaining = ReleaseDuration;
            AnnounceDrop();
            return true;
        }

        private void TickFullToileting(float seconds)
        {
            if (!IsToileting) return;
            TickLanding(seconds);
            releaseRemaining = Mathf.Max(0, ReleaseDuration - accuracy.Elapsed);
            if (!accuracy.Complete) return;
            float result = ReleaseAccuracy();
            if (Online) facilities.GetComponent<ToiletingSync>().ReportResult(result, FloorUnder(CurrentLanding));
            else
            {
                if (toilet == null) ApplyResult(movement, null, 0, FloorUnder(CurrentLanding), -1);
                else
                {
                    ApplyResult(movement, toilet, result, FloorUnder(CurrentLanding), ButtSplash);
                    if (!toilet.Seated) toilet.Release(movement);
                }
            }
            needs.Toileting = false;
            Phase = Stage.None; releaseRemaining = -1;
            movement.Aiming = false; dropAnnounced = false; toilet = null;
        }

        private void CancelFullToileting()
        {
            if (!Online) needs.CancelRelease();
            if (Online) facilities.GetComponent<ToiletingSync>().RequestCancelToileting(); else if(toilet!=null && !toilet.Seated)toilet.Release(movement);
            needs.Toileting = false; Phase = Stage.None; releaseRemaining = -1;
            movement.Aiming = false; toilet = null;
        }

        public static void ApplyResult(Movement player, Toilet target, float result, Vector3 point, bool splash)
        {
            var authority = player.GetComponent<DoorSync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var state = player.GetComponent<PlayerNeeds>();
            if (state == null || !state.Ticking || target == null) return;
            var stool = StoolOutput.Roll(player);
            var kind = NeedsRules.Defecation(result);
            if (!state.Settle(kind == MessKind.Dropping)) return;
            state.CompleteRelief();
            int index = ToiletIndex(target);
            if (kind == MessKind.Dropping) StoolOutput.Floor(player, point, stool);
            else
            {
                if (kind == MessKind.DirtyToilet) MessSinkRegistry.Current?.AddMess(kind, target.TargetCenter, index, player);
                target.AddBowlStool(StoolOutput.Released(player, stool));
            }
            state.MarkUnwiped(null); // Full toileting keeps this state when the player walks away.
            state.SetPaperRequired(kind == MessKind.None ? (splash ? 3 : 2) : 4);
            state.SetUnwipedPipe(MapRules.Current.Network ? null : target.ConnectedPipe);
            state.SetWipeToilet(target);
        }
    }
}
