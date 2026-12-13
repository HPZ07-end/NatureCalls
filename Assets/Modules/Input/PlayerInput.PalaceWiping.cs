using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private PaperRoll autoWipePaper;
        private float autoWipeElapsed, nextWipeReport;
        private bool autoWipeLatched, wipeRequesting;
        public float PalaceWipeProgress => Mathf.Clamp01(autoWipeElapsed / PalaceToiletRules.WipeSeconds);
        public static bool CanAutoWipe(Movement player)
        {
            if(!Map.MapRules.Current.Full || Map.PalaceRound.Current?.Ended == true || player==null || player.IsTraversing || player.Immobile || player.GaitFalling ||
                player.GetComponent<PlayerNeeds>() is not {Unwiped:true,Toileting:false,Vomiting:false} ||
                player.GetComponent<PlayerAppearance>().PalacePantsAmount<.95f || Item.FindCarriedBy(player) is not PaperRoll {RemainingUses:>0})return false;
            var pose=player.GetComponent<FurniturePose>();return pose==null || !pose.Active || pose.Settled;
        }
        private void StopWipeRequest()
        {
            if(wipeRequesting && Online)facilities.RequestPalaceWipe(false);
            wipeRequesting=false;
        }
        private void CancelPalaceWipe()
        {
            StopWipeRequest();autoWipeElapsed=0;autoWipeLatched=false;autoWipePaper=null;
        }
        private bool HandlePalacePaper(PalaceControls.Hand hand,ButtonControl button,PaperRoll paper)
        {
            if(!Unwiped && !autoWipeLatched)return false;
            if(!button.isPressed){CancelPalaceWipe();return true;}
            if(!Unwiped || !CanAutoWipe(movement))
            {StopWipeRequest();autoWipeElapsed=0;return true;}
            if(autoWipePaper!=paper){CancelPalaceWipe();autoWipePaper=paper;CancelPalaceWater();}
            autoWipeLatched=true;
            autoWipeElapsed+=Time.deltaTime;
            if(Online)
            {
                if(!wipeRequesting || Time.time>=nextWipeReport)
                {facilities.RequestPalaceWipe(true);wipeRequesting=true;nextWipeReport=Time.time+.1f;}
                if(autoWipeElapsed>=PalaceToiletRules.WipeSeconds)autoWipeElapsed%=PalaceToiletRules.WipeSeconds;
            }
            else if(autoWipeElapsed+.0001f>=PalaceToiletRules.WipeSeconds)
            {
                autoWipeElapsed-=PalaceToiletRules.WipeSeconds;
                TryWipe(paper);
                if(!Unwiped)autoWipeElapsed=0;
            }
            // The hand follows a small procedural wiping arc, rather than requiring the mouse to find the buttocks.
            var appearance=GetComponent<PlayerAppearance>();
            if(appearance.TryGetPalaceArm(hand.Side<0,out var shoulder,out float length))
            {
                var hips=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Hips);
                var centre=hips!=null?hips.position:movement.transform.position+Vector3.up*.7f;
                var goal=centre+movement.transform.rotation*new Vector3(hand.Side*.12f,.04f,.16f);
                goal+=movement.transform.right*(Mathf.Sin(PalaceWipeProgress*Mathf.PI*2)*.035f);
                goal=shoulder+Vector3.ClampMagnitude(goal-shoulder,length*.94f);
                hand.Point=Vector3.Lerp(hand.Point,goal,1-Mathf.Exp(-14*Time.deltaTime));
                hand.Offset=Quaternion.Inverse(movement.transform.rotation)*(hand.Point-shoulder);
            }
            hand.Dragged=true;hand.Target=null;hand.Contact=null;hand.Rail=null;hand.Grip=null;
            return true;
        }
    }
}
