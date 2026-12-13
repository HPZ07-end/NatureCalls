using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.UI
{
    public sealed class PalaceToiletDetails : MonoBehaviour
    {
        public Toilet Selected {get;private set;}
        public static bool IsSelected(Toilet toilet,Movement player)=>player!=null && player.GetComponent<PalaceToiletDetails>()?.Selected==toilet;
        public static void Show(Toilet toilet,Movement player)
        {
            var view=player.GetComponent<PalaceToiletDetails>()??player.gameObject.AddComponent<PalaceToiletDetails>();view.Selected=toilet;
        }
        private void LateUpdate()
        {
            var p=GetComponent<Movement>();
            if(Selected==null)return;
            var input=GetComponent<NatureCalls.Input.PlayerInput>();
            if(!p.Controlled || p.IsTraversing || Item.FindCarriedBy(p) is PaperRoll || Map.PalaceRound.Current?.Ended==true ||
                Vector3.Distance(p.transform.position,Selected.transform.position)>2 ||
                input!=null && (input.PalaceHandTarget(true) is Item || input.PalaceHandTarget(false) is Item))Selected=null;
        }
        public void Close()=>Selected=null;
        private void OnGUI()
        {
            if(Selected==null)return;HandwritingFont.ApplyGui();
            var style=new GUIStyle(GUI.skin.label){font=HandwritingFont.Shared,fontSize=19,wordWrap=true};
            float x=20,y=Screen.height*.32f;
            GUI.Box(new Rect(x,y,340,138),"");
            GUI.Label(new Rect(x+12,y+8,316,124),$"马桶状态\n水箱 {Selected.Water.Tank:0.0}/6 L   残留 {Selected.Water.Pollution:0}%\n"+
                (Selected.Plumbing!=null?Selected.Plumbing.Diagnosis+"\n"+Selected.Plumbing.DrainDiagnosis:Selected.WaterPrompt)+"\nC 入座 · 取纸或 Esc 收起",style);
        }
    }
}
