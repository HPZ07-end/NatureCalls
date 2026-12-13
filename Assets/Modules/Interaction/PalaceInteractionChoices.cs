using System.Linq;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.UI
{
    public sealed class PalaceInteractionChoices : MonoBehaviour
    {
        private PalacePipe pipe;
        private PalacePipeControl[] choices=System.Array.Empty<PalacePipeControl>();
        private int selected,scrollFrame=-1;
        private float shown;
        private InteractionContext context;
        private Font font;
        public string SelectedLabel=>choices.Length==0?"":choices[Mathf.Clamp(selected,0,choices.Length-1)].MenuLabel;
        public IInteractable Resolve(IInteractable target,InteractionContext c,float scroll)
        {
            if(target is not PalacePipeControl control)return target;
            bool changed=pipe!=control.Pipe;
            pipe=control.Pipe;context=c;shown=Time.unscaledTime;
            var previous=choices.Length>selected?choices[selected]:null;
            choices=pipe.GetComponentsInChildren<PalacePipeControl>().Where(p=>p.CanInteract(c)).OrderBy(p=>(int)p.Action).ThenBy(p=>p.Internal).ToArray();
            if(choices.Length==0)return target;
            int index=System.Array.IndexOf(choices,previous);
            selected=changed||index<0?Mathf.Max(0,System.Array.FindIndex(choices,p=>p.CanWork(c.Player))):index;
            if(Mathf.Abs(scroll)>.01f && scrollFrame!=Time.frameCount){selected=(selected+(scroll>0?-1:1)+choices.Length)%choices.Length;scrollFrame=Time.frameCount;}
            return choices[selected];
        }
        private void OnGUI()
        {
            NatureCalls.UI.HandwritingFont.ApplyGui();
            if(Time.unscaledTime-shown>.15f || choices.Length<2 || pipe==null || pipe.Toilet!=null && !PalaceToiletDetails.IsSelected(pipe.Toilet,context.Player))return;
            if(font==null)font=NatureCalls.UI.HandwritingFont.Shared;
            var style=new GUIStyle(GUI.skin.label){font=font,fontSize=18,wordWrap=true};
            float x=Screen.width/2f+45,y=Screen.height*.5f;
            GUI.Box(new Rect(x-12,y-8,360,58+choices.Length*28),"");
            GUI.Label(new Rect(x,y,340,48),"滚轮选择操作 · 短点对应鼠标键确认",style);y+=48;
            for(int i=0;i<choices.Length;i++)
            {
                style.normal.textColor=choices[i].CanWork(context.Player)?i==selected?Color.yellow:Color.white:Color.gray;
                GUI.Label(new Rect(x,y+i*28,340,28),(i==selected?"> ":"   ")+choices[i].MenuLabel,style);
            }
        }

    }
}
