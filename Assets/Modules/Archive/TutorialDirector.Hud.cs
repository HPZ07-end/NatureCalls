using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Tasks;
using NatureCalls.UI;
using UnityEngine.InputSystem;
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Archive
{
    internal sealed partial class TutorialDirector
    {

        ModelPreviewRenderer photo;
        GUIStyle font;
        static void Panel(Rect r,Color c)=>GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,0);
        void Label(Rect r,string s,Color c,int size=20,bool center=false)
        {
            font??=new GUIStyle(GUI.skin.label){font=HandwritingFont.Shared};
            font.fontSize=size;font.normal.textColor=c;font.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            GUI.Label(r,s,font);
        }
        void Stroke(Vector2 a,Vector2 b,float portion,Color c)
        {
            var m=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
            Panel(new Rect(a.x,a.y,(a-b).magnitude*Mathf.Clamp01(portion),2.5f),c);GUI.matrix=m;
        }
        void OnGUI()
        {
            if(!initialized || !actor || TutorialJourney.Busy || input.Rescue!=null)return;
            float scale=Screen.height/900f,w=Screen.width/scale;
            var m=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            var ink=Chapter switch{1=>new Color32(56,32,53,245),2=>new Color32(32,44,46,245),3=>new Color32(23,47,59,245),_=>new Color32(28,58,54,245)};
            Color gold=ArchiveController.Accent(Chapter),paper=new Color32(255,244,218,255);
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*4);
            bool narrow=Id=="court" && Step<3;
            float x=18,y=Chapter switch{2=>470,3=>28,_=>Id=="court"?535:86};
            float width=346,high=folded || narrow?46:52+lesson.labels.Length*32;
            if(Chapter==3)y=Mathf.Max(5,Mathf.Min(y,308*Mathf.Min(w/1920f,900f/1080f)-high-6));
            Panel(new Rect(x,y,width,high),ink);Panel(new Rect(x,y,4,high),gold);
            Label(new Rect(x+15,y+3,width-25,37),lesson.title+"   "+Step+"/"+lesson.labels.Length+"   H",gold,21);
            if(!folded && !narrow)
            for(int n=0;n<lesson.labels.Length;n++)
            {
                float top=y+44+n*32;
                var c=n==Step?paper:new Color(1,.96f,.84f,n<Step?.62f:.43f);
                Label(new Rect(x+48,top,280,30),lesson.labels[n],c,n==Step?22:19);
                if(n<Step)
                {
                    float t=n==lastDone?Time.unscaledTime-lastTick:1;
                    var a=new Vector2(x+16,top+15);var b=a+new Vector2(6,6);
                    Stroke(a,b,t/.08f,gold);Stroke(b,b+new Vector2(12,-15),(t-.08f)/.14f,gold);
                    Stroke(a+new Vector2(30,1),a+new Vector2(33+lesson.labels[n].Length*19,1),t/.38f,c);
                }
                else Label(new Rect(x+14,top,30,30),n==Step?"›":"·",gold,24);
            }
            if(photo!=null && Step==0 && !ending)
            {
                float k=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.4f,2.3f,since));
                if(k>0)
                {
                    var r=new Rect(Mathf.Lerp(24,w*.5f-168,k),Mathf.Lerp(110,238,k),336*k,282*k);
                    Panel(r,paper);GUI.DrawTexture(new Rect(r.x+65*k,r.y,206*k,206*k),photo.Image);
                    Label(new Rect(r.x,r.y+200*k,r.width,68*k),"终身监禁   /   "+ArchiveSaveService.Data.number,ink,(int)(23*k)+1,true);
                }
            }
            if(!ending)
            {
                bool gut=Id=="call" && Step==2;
                bool hands=Id=="call" && Step==1;
                bool air=Id=="orbit" && (Step==1 || Step==2);
                bool dial=Id=="court" && Step==3 && !spraying;
                if((gut||hands||air||dial) && since<6)
                {
                    // SpacePracticeHud fits a 1920 x 1080 canvas even in narrow Editor Game Views.
                    float stationScale=Mathf.Min(w/1920f,900f/1080f);
                    float handScale=HandBar.ScreenScale/scale;
                    var box=gut?new Rect(w-184,369,164,324):hands?new Rect(w/2-190*handScale,900-HandBar.Top*handScale,380*handScale,(HandBar.Top-3)*handScale):
                        air?new Rect(22*stationScale,308*stationScale,394*stationScale,332*stationScale):new Rect(w/2-90,4,180,147);
                    var edgeColor=new Color(gold.r,gold.g,gold.b,.32f+.46f*pulse);
                    Panel(new Rect(box.x,box.y,box.width,3),edgeColor);
                    Panel(new Rect(box.x,box.yMax,box.width,3),edgeColor);
                    Panel(new Rect(box.x,box.y,3,box.height),edgeColor);
                    Panel(new Rect(box.xMax,box.y,3,box.height+3),edgeColor);
                }
            }
            if(Goal.HasValue && world.Camera.Output)
            {
                Vector3 p=world.Camera.Output.WorldToScreenPoint(Goal.Value);
                Vector2 delta=new(p.x/scale-w/2,450-p.y/scale);
                if(p.z<0)delta=-delta;
                if(p.z<=0 && delta.sqrMagnitude<1)delta.x=1;
                float edge=Mathf.Max(Mathf.Abs(delta.x)/(w*.5f-85),Mathf.Abs(delta.y)/298);
                if(edge>1 || p.z<0)delta/=Mathf.Max(.001f,edge);
                bool precise=Id=="pipe";
                float u=w/2+delta.x,v=450+delta.y-(precise?0:38);
                if(!precise && v>553 && v<724 && Mathf.Abs(u-w/2)<316)v=542;
                if(edge>1 || p.z<0)
                {
                    var d=delta.normalized;
                    var tip=new Vector2(u,v)+d*26;
                    var wing=new Vector2(-d.y,d.x)*6;
                    Stroke(tip-d*9+wing,tip,1,gold);
                    Stroke(tip-d*9-wing,tip,1,gold);
                }
                float radius=10+3*pulse;
                for(int n=0;n<12;n++)
                {
                    var a=Mathf.PI*n/6;
                    Vector2 P(float b)=>new(u+Mathf.Cos(b)*radius,v+Mathf.Sin(b)*radius);
                    Stroke(P(a),P(a+Mathf.PI/6),1,gold);
                }
                if(precise || idle>3 || edge>1 || p.z<0)
                {
                    string markerText=precise ? Step==0 || Highlight==tool ? "扳手" : Highlight==valve ? "供水阀" : "接头"
                        : Vector3.Distance(At,Goal.Value).ToString("0.0")+" m";
                    var markerBox=new Rect(u-42,v-45,84,28);
                    Panel(markerBox,ink);
                    Label(markerBox,markerText,paper,17,true);
                }
            }
            float mid=w*.5f;
            string caption=ending?feedback:Hint;
            if(Id=="call" && Step>=4 && before>0)
            {
                double rival=before*.5;
                double own=ending?finalArea:before;
                string a=$"你     {own:F4} m²",b=$"示范     {rival:F4} m²";
                var sheet=new Rect(x,329,346,111);
                Panel(sheet,ink);
                Label(new Rect(x+20,333,310,44),"01     "+(own<=rival?a:b),gold,21);
                Label(new Rect(x+20,380,310,44),"02     "+(own<=rival?b:a),paper,21);
            }
            float half=Mathf.Clamp(mid-374,205,310);
            float hintY=Id=="pipe"?255:618;
            Panel(new Rect(mid-half,hintY,half*2,52),ink);
            Label(new Rect(mid-half+6,hintY+2,half*2-12,48),caption,gold,half<275?17:21,true);
            if(!ending)
            {
                Panel(new Rect(mid-half+10,hintY+47,Mathf.Max(6,(half*2-20)*input.CleaningProgress),3),gold);
                Panel(new Rect(18,753,346,37),ink);
                Label(new Rect(27,753,335,36),idle>9?"F2 重试    F3 跳过练习    Esc 回卷":"Esc 回卷    F2 重试    F4 回准备房",paper,17);
                if(Id=="call" && Step==0)
                {
                    var kb=Keyboard.current;
                    int n=0;
                    foreach(char key in "WASD")
                    {
                        var hot=kb!=null && (key=='W'?kb.wKey:key=='S'?kb.sKey:key=='A'?kb.aKey:kb.dKey).isPressed;
                        var box=new Rect(mid-87+n*44,568+(hot?5:0),40,37);
                        Panel(box,hot?gold:paper);Label(box,key.ToString(),ink,20,true);n++;
                    }
                }
                else if(idle>4)
                {
                    string key=caption.Split(' ')[0];
                    if(key.Length<=6 && key.Length>0 && key[0]<128){Panel(new Rect(mid-43,574+pulse*4,86,35),paper);Label(new Rect(mid-43,574+pulse*4,86,35),key,ink,19,true);}
                }
            }
            GUI.matrix=m;
        }
    }
}
