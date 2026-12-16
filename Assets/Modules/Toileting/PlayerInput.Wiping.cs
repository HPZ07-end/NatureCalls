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
        public static bool CanAutoWipe(Movement player)
        {
            if(!Map.MapRules.Current.Full || NatureCalls.Map.Match.Frozen || player==null || player.IsTraversing || player.Immobile || player.GaitFalling ||
                player.GetComponent<PlayerNeeds>() is not {Unwiped:true,Toileting:false,Vomiting:false} ||
                Map.MapRules.Current.Clothing && player.GetComponent<PlayerAppearance>().PantsAmount<.95f || Item.FindCarriedBy(player) is not PaperRoll {RemainingUses:>0})return false;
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
        private bool HandlePaper(GaitControls.Hand hand,Button button,PaperRoll paper)
        {
            if(!Unwiped && !autoWipeLatched)return false;
            // A hand still holding paper can reach for, open and use other things; wiping resumes when it
            // points at no other target.
            if(hand.Target!=null && hand.Target is not PaperRoll){CancelWipe();return false;}
            if(!button.Held){CancelWipe();return true;}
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
