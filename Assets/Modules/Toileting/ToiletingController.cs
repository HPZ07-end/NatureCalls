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
        private sealed class ToiletingController
        {
            private readonly PlayerInput owner;
            internal ToiletingController(PlayerInput owner) => this.owner = owner;

            internal bool TryToilet()
            {
                if (Map.Match.Frozen || owner.movement.GaitFalling) return false;
                if (Map.MapRules.Current.Full) return owner.TryStartToileting();
                if (owner.needs == null || !owner.needs.CanRelease || owner.needs.Vomiting) return false;
                // Second C: the stool comes out now (looking down first is optional, it only shows the bowl).
                if (owner.Phase == Stage.Squatting || owner.Phase == Stage.Aiming) { if (owner.Releasing) return false; return owner.BeginRelease(); }
                owner.movement.RefreshVentPosture();
                if (owner.IsToileting || owner.movement.IsTraversing || owner.posture.State != PostureState.Standing || owner.requested >= 0 || owner.Phase == Stage.Cleaning) return false;
                var fixture = Toilet.AtPlayer(owner.movement);
                if (fixture != null)
                {
                    owner.toilet = fixture; owner.requested = Time.time;
                    bool started = owner.Online ? owner.facilities.GetComponent<ToiletingSync>().RequestSeat(owner.toilet) : owner.BeginGranted(owner.toilet);
                    if (!started) owner.requested = -1;
                    return started;
                }
                owner.toilet = null;
                owner.requested = Time.time;
                bool startedOutside = owner.Online ? owner.facilities.GetComponent<ToiletingSync>().RequestOutside() : owner.BeginGranted(null);
                if (!startedOutside) owner.requested = -1;
                return startedOutside;
            }
        }
    }
}
