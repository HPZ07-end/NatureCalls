using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.Archive
{
    public sealed partial class ArchiveController
    {
        ModelPreviewRenderer vignette;
        int illustrating=-1;
        readonly int[] choice=new int[4];
        float returned=-10;
        void ReleasePrint(){vignette?.Dispose();vignette=null;illustrating=-1;}
        float Row(int i)=>First+(chapters[i]+1)*Pitch-scroll;
        Rect Frame(int i)=>new((Left+40+Offset.x)*Scale,(Top+Row(i)+25+Offset.y)*Scale,490*Scale,300*Scale);
        internal Vector3 RackPosition=>rack.transform.position;
        internal float LessonOffset(int i)=>Pitch-Row(i);
        internal Rect ResumeLesson(Lesson l,float offset=0)
        {
            int i=l.chapter;
            choice[i]=System.Array.IndexOf(Lesson.Book[i],l);
            Stop(Mathf.Clamp(First+chapters[i]*Pitch+offset,0,Max));
            progress=1;returned=Time.unscaledTime+.72f;
            return Frame(i);
        }
        internal void EnterLesson()
        {
            if(illustrating>=0 && vignette!=null)
                TutorialJourney.Enter(Lesson.Book[illustrating][choice[illustrating]],Frame(illustrating),vignette.Image,false);
        }
        void UpdatePrint()
        {
            int visible=-1;
            if(detail==null&&!jumping)
                for(int i=0;i<4;i++)if(Row(i)>-320 && Row(i)<Height-25){visible=i;break;}
            if(illustrating!=visible)
            {
                ReleasePrint();illustrating=visible;
                if(visible>=0)
                {
                    vignette=new ModelPreviewRenderer();
                    vignette.Stage(visible,reader.transform);
                }
            }
            if(visible<0)return;
            var l=Lesson.Book[visible][choice[visible]];
            vignette.Animate(visible,l.Progress.Finished);
            if(!closing && Row(visible)>-40 && Row(visible)<350 && Keyboard.current?.enterKey.wasPressedThisFrame==true)
                TutorialJourney.Enter(l,Frame(visible),vignette.Image,false);
        }
        void DrawLesson(int i,float y)
        {
            var list=Lesson.Book[i];var l=list[choice[i]];
            var p=l.Progress;var ink=Ink(i);
            Fill(new Rect(25,y+7,800,425),ivory);
            var picture=new Rect(40,y+25,490,300);
            Fill(picture,ink);
            bool online=!TutorialJourney.Offline;
            bool ready=illustrating==i && vignette!=null;
            bool hover=picture.Contains(Event.current.mousePosition);
            if(ready)
            {
                GUI.DrawTexture(picture,vignette.Image,ScaleMode.ScaleAndCrop,true,0,hover?Color.white:new Color(1,.95f,.84f),0,0);
                var tint=GUI.color;GUI.color=new Color(1,1,1,.08f);GUI.DrawTextureWithTexCoords(picture,grain,new Rect(0,0,2,1));GUI.color=tint;
            }
            else
            {
                var trim=Accent(i);
                Fill(new Rect(74,y+104,420,2),trim);
                Fill(new Rect(74,y+246,420,2),trim);
                Text(new Rect(74,y+117,420,56),"0"+i+"     /     实 景 画 卷",21,trim,Center);
                Text(new Rect(74,y+167,420,64),l.title,32,ivory,Center);
            }
            Text(new Rect(550,y+23,264,44),"实景画卷    /    "+(choice[i]+1)+" · "+list.Length,19,red);
            Text(new Rect(550,y+70,272,52),l.title,26,ink);
            Text(new Rect(550,y+121,270,42),$"亲历   {p.done.Count} / {l.labels.Length}     ·     {p.completions} 枚印章",18,ink);
            for(int k=0;k<l.labels.Length;k++)Fill(new Rect(550+k*48,y+173,40,4),p.done.Contains(l.keys[k])?red:Fade(ink,.2f));
            if(p.Finished)
            {
                float t=Mathf.Clamp01((Time.unscaledTime-returned)/.3f);
                var r=new Rect(54,y+35-(1-t)*16,124,46);
                Fill(r,Fade(red,t));Text(r,"已 亲 历",24,Fade(ivory,t),Center);
            }
            bool Action(Rect r,string label,bool dark=false)
            {
                Fill(r,dark?ink:Fade(ink,r.Contains(Event.current.mousePosition)?.18f:.08f));
                Text(r,label,20,dark?ivory:ink,Center);return Tap(r);
            }
            var go=Action(new Rect(550,y+199,252,55),online?"离开房间后体验":(p.checkpoint!=null && p.checkpoint!=""?"继续体验":p.Finished?"重新体验":"进入体验")+"  Enter",true);
            go|=Tap(picture);
            if(go&&ready&&!online)TutorialJourney.Enter(l,Frame(i),vignette.Image,false);
            if(Action(new Rect(550,y+267,118,48),"从头开始")&&ready&&!online)TutorialJourney.Enter(l,Frame(i),vignette.Image,true);
            if(Action(new Rect(680,y+267,122,48),"查阅本章"))SelectPage(i,0);
            if(list.Length>1)
            {
                float w=768f/list.Length;
                for(int k=0;k<list.Length;k++)
                    if(Action(new Rect(40+k*w,y+348,w-6,58),k==0?"主线":list[k].title,choice[i]==k))choice[i]=k;
            }
            else Text(new Rect(45,y+339,760,76),"头一回玩？点上面的画，先试试怎么上厕所。",22,ink,Center);
        }
    }
}
