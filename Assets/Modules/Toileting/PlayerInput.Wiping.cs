using System.Linq;
using NatureCalls.Network;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private PaperRoll autoWipePaper;
        private float autoWipeElapsed, nextWipeReport;
        private bool autoWipeLatched, wipeRequesting;
        public float WipeProgress => Mathf.Clamp01(autoWipeElapsed / ToiletRules.WipeSeconds);
        private int wipesNeeded;
        /// <summary>Progress of the whole wipe, 0 to 1, over all the sheets it takes.</summary>
        internal float WipeTotal
        {
            get
            {
                if (!Unwiped) { wipesNeeded = 0; return 0; }
                wipesNeeded = Mathf.Max(wipesNeeded, needs.PaperRequired);
                return wipesNeeded == 0 ? 0 : Mathf.Clamp01((wipesNeeded - needs.PaperRequired + WipeProgress) / wipesNeeded);
            }
        }
        /// <summary>The roll that F would wipe with: in a hand, or within reach.</summary>
        internal PaperRoll WipePaper(Toilet seat = null)
        {
            if (HeldItem is PaperRoll held) return held;
            var other = ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            if (Item.FindInSlot(movement, other) is PaperRoll spare) return spare;
            if (HeldItem != null && Item.FindInSlot(movement, other) != null) return null;
            seat ??= GetComponent<FurniturePose>()?.Toilet;
            var context = Context();
            var near = seat != null ? seat.GetComponentInChildren<PaperRoll>() : null;
            if (near != null && near.CanInteract(context)) return near;
            return InteractionRegistry.All.OfType<PaperRoll>().Where(r => r.CanInteract(context))
                .OrderBy(r => (r.transform.position - movement.transform.position).sqrMagnitude).FirstOrDefault();
        }
        public static bool CanAutoWipe(Movement player)
        {
            if(!Map.MapRules.Current.Full || NatureCalls.Map.Match.Frozen || player==null || player.IsTraversing || player.Immobile || player.GaitFalling ||
                player.GetComponent<PlayerNeeds>() is not {Unwiped:true,Toileting:false,Vomiting:false} ||
                Item.FindCarriedBy(player) is not PaperRoll {RemainingUses:>0})return false;
            var pose=player.GetComponent<FurniturePose>();return pose==null || !pose.Active || pose.Settled;
        }
        private void StopWipeRequest()
        {
            if(wipeRequesting && Online)facilities.GetComponent<ToiletingSync>().RequestAutoWipe(false);
            wipeRequesting=false;
        }
        private void CancelWipe()
        {
            StopWipeRequest();autoWipeElapsed=0;autoWipeLatched=false;autoWipePaper=null;
        }
        private bool HandlePaper(GaitControls.Hand hand,bool held,PaperRoll paper)
        {
            if(!Unwiped && !autoWipeLatched)return false;
            // A hand still holding paper can reach for, open and use other things; wiping resumes when it
            // points at no other target.
            if(hand.Target!=null && hand.Target is not PaperRoll){CancelWipe();return false;}
            if(!held){CancelWipe();return true;}
            if(!Unwiped || !CanAutoWipe(movement))
            {StopWipeRequest();autoWipeElapsed=0;return true;}
            if(autoWipePaper!=paper){CancelWipe();autoWipePaper=paper;waterController.Cancel();}
            autoWipeLatched=true;
            autoWipeElapsed+=Time.deltaTime;
            if(Online)
            {
                if(!wipeRequesting || Time.time>=nextWipeReport)
                {facilities.GetComponent<ToiletingSync>().RequestAutoWipe(true);wipeRequesting=true;nextWipeReport=Time.time+.1f;}
                if(autoWipeElapsed>=ToiletRules.WipeSeconds)autoWipeElapsed%=ToiletRules.WipeSeconds;
            }
            else if(autoWipeElapsed+.0001f>=ToiletRules.WipeSeconds)
            {
                autoWipeElapsed-=ToiletRules.WipeSeconds;
                TryWipe(paper);
                if(!Unwiped)autoWipeElapsed=0;
            }
            // The hand follows a small procedural wiping arc, rather than requiring the mouse to find the buttocks.
            var appearance=GetComponent<PlayerAppearance>();
            if(appearance.TryGetArm(hand.Side<0,out var shoulder,out float length))
            {
                var hips=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Hips);
                var centre=hips!=null?hips.position:movement.transform.position+Vector3.up*.7f;
                var goal=centre+movement.transform.rotation*new Vector3(hand.Side*.12f,.04f,.16f);
                goal+=movement.transform.right*(Mathf.Sin(WipeProgress*Mathf.PI*2)*.035f);
                goal=shoulder+Vector3.ClampMagnitude(goal-shoulder,length*.94f);
                hand.Point=Vector3.Lerp(hand.Point,goal,1-Mathf.Exp(-14*Time.deltaTime));
                hand.Offset=Quaternion.Inverse(movement.transform.rotation)*(hand.Point-shoulder);
            }
            hand.Dragged=true;hand.Target=null;hand.Contact=null;hand.Rail=null;hand.Grip=null;
            return true;
        }
    }
}
