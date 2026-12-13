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
                if (owner.movement.GaitFalling) return false;
                if (Map.MapRules.Current.Full) return owner.TryStartToileting(false);
                if (owner.needs != null && owner.needs.Vomiting) return false;
                // Second C: the stool comes out now (looking down first is optional, it only shows the bowl).
                if (owner.Phase == Stage.Squatting || owner.Phase == Stage.Aiming) { if (owner.Releasing) return false; owner.BeginRelease(); return true; }
                if (owner.Phase == Stage.Urinating) return false; // no pooping while peeing
                owner.movement.RefreshVentPosture();
                if (owner.IsToileting || owner.movement.IsTraversing || owner.posture.State != PostureState.Standing || owner.requested >= 0 || owner.Phase == Stage.Cleaning) return false;
                var fixture = Toilet.AtPlayer(owner.movement);
                if (fixture != null)
                {
                    owner.toilet = fixture; owner.urinal = null; owner.requested = Time.time;
                    bool started = owner.Online ? owner.facilities.GetComponent<ToiletingSync>().RequestSeat(owner.toilet) : owner.BeginGranted(owner.toilet, null);
                    if (!started) owner.requested = -1;
                    return started;
                }
                owner.toilet = null; owner.urinal = null;
                foreach (var candidate in Object.FindObjectsByType<Urinal>(FindObjectsSortMode.None))
                    if (candidate.Contains(owner.movement) && (owner.urinal == null || Vector3.Distance(candidate.FrontPosition, owner.transform.position) < Vector3.Distance(owner.urinal.FrontPosition, owner.transform.position))) owner.urinal = candidate;
                if (owner.urinal != null) return false; // urinals only accept V
                owner.urineMode = false; owner.requested = Time.time;
                bool startedOutside = owner.Online ? owner.facilities.GetComponent<ToiletingSync>().RequestOutside(false) : owner.BeginGranted(null, null);
                if (!startedOutside) owner.requested = -1;
                return startedOutside;
            }
            internal bool TryUrinate()
            {
                if (owner.movement.GaitFalling) return false;
                if (Map.MapRules.Current.Full && Map.MapRules.Current.Clothing && owner.GetComponent<PlayerAppearance>().PantsAmount < .95f) return false;
                if (Map.MapRules.Current.Full && owner.urinal == null && !Object.FindObjectsByType<Urinal>(FindObjectsSortMode.None).Any(u => u.Contains(owner.movement)))
                    return owner.TryStartToileting(true);
                if(owner.posture.IsResting)return false;
                if (owner.needs != null && owner.needs.Vomiting) return false;
                // Second V: the stream starts and must run to the end.
                if (owner.Phase == Stage.Urinating) { if (owner.UrineFlowing) return false; owner.UrineFlowing = true; owner.wetCount = 0; return true; }
                // Second V while the server is still granting the first: start the stream as soon as it is granted.
                if (owner.requested >= 0 && owner.urineMode && owner.Phase == Stage.None) { owner.flowOnGrant = true; return true; }
                if (owner.Releasing) return false;
                // Peeing while squatting (on a toilet or on the floor) starts at once; afterwards the squat continues.
                if (owner.Phase == Stage.Squatting || owner.Phase == Stage.Aiming)
                {
                    owner.urineMode = true; owner.seatedUrine = true; owner.Phase = Stage.Urinating; owner.UrineFlowing = true; owner.wetCount = 0;
                    owner.accuracy = new Accuracy(NeedsRules.UrinatingSeconds); owner.correction = Vector2.zero;
                    if (owner.needs != null) owner.needs.Aiming = true;
                    return true;
                }
                if (owner.IsToileting || owner.movement.IsTraversing || owner.posture.State != PostureState.Standing || owner.requested >= 0 || owner.Phase == Stage.Cleaning) return false;
                owner.toilet = Toilet.AtPlayer(owner.movement); owner.urinal = null;
                if (owner.toilet == null)
                    foreach (var candidate in Object.FindObjectsByType<Urinal>(FindObjectsSortMode.None)) if (candidate.Contains(owner.movement)) { owner.urinal = candidate; break; }
                owner.requested = Time.time; owner.urineMode = true;
                bool started = owner.Online ? (owner.toilet != null ? owner.facilities.GetComponent<ToiletingSync>().RequestUrination(owner.toilet) : owner.urinal != null ? owner.facilities.GetComponent<ToiletingSync>().RequestUrinal(owner.urinal) : owner.facilities.GetComponent<ToiletingSync>().RequestOutside(true)) : owner.BeginGranted(owner.toilet, owner.urinal);
                if (!started) owner.requested = -1;
                return started;
            }
        }
    }
}
