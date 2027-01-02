using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.Archive
{
    public sealed partial class ArchiveController
    {
        const float Width=850,Height=684,Left=375,Top=128,Pitch=112,First=684;
        readonly List<ArchiveEntry> rows=new();
        readonly int[] chapters=new int[5];
        readonly int[] page=new int[5];
        readonly int[] mode=new int[5];
        readonly Dictionary<string,Texture> pictures=new();
        ArchiveEntry detail;
        ModelPreviewRenderer preview;
        Texture2D grain,shade,tabPaper;
        Vector2 mouse,last;
        float scroll,goal,speed,jumpTime,jumpFrom,jumpTo,back,openedAt,dragDistance;
        bool jumping,drag,rotate,blocked;
        int section=>detail?.chapter ?? ChapterAt(scroll+30);
        float Max=>detail!=null?detailHeight:Mathf.Max(First,First+rows.Count*Pitch-Height);
        float detailHeight;
        internal float Position => scroll;
        internal int Section => section;
        internal ModelPreviewRenderer Preview => preview;
        internal static float Fit(float width,float height)=>Mathf.Min(width/1600f,height/900f);
        float Scale=>Fit(Screen.width,Screen.height);
        Vector2 Offset=>new((Screen.width/Scale-1600)*.5f,(Screen.height/Scale-900)*.5f);
        static readonly string[] captions={"先练如厕，再学清理","钟响前，赶紧把差事办完","放茅了，快去抢个坑位","用尿液制氧，和队友活到最后","查看历局排名和纪念印章"};
        static readonly string[] goals={
            "先找个空马桶，坐稳了再拉。\n记得擦屁股，别忘了冲水。",
            "你是王室侍从。钟响前，记得把差事办完。\n要是误了点，遭殃的可就是宫里的地毯了。",
            "你是犯人。先弄清楚自己判了什么刑。\n放茅的时候抓紧去，别憋到熄灯。",
            "你是船员。和队友一起保住这口气。\n就算在太空，自己的屎也得自己收拾。",
            "看看上回排了第几，翻翻拿过的印章。\n练习进度留在画卷里，跟这里分开记。"
        };
        static readonly string[] openings={
            "人有三急。不巧，你和朋友们急到一块儿去了。\n厕所就那么几个，肚子可不会等人。最后，谁留在外面的屎最少，谁就赢。",
            "欢迎来到白金汉宫。从今天起，你就是王室侍从了。\n陛下给你安排了五件差事。不巧的是，你今天吃坏了肚子。\n千万别让陛下知道，地毯上那一摊是谁留下的。",
            "你入狱了。这里几点起床、几点干活，连几点上厕所都有人管。\n可惜你的肚子没收到这张作息表。\n先看看自己判了什么刑。同样是上厕所，有人能随时去，有人得排队。",
            "新来的船员，交班前有两件事得跟你说。\n第一，站里的空气不够用。尿得攒着，咱们指着它制氧呢。\n第二，屎也会飘。点本章画卷，能练主线、舱壁泄漏和 AED 救援。"
        };
        int StartRow(int i)=>chapters[i]+(i<4?6:1);
        string CurrentPage(int i)=>ArchiveCatalog.Sections[i][page[i]];
        internal void SelectPage(int i,int next)
        {
            page[i]=next;
            mode[i]=0;
            Index();
            Seek(First+StartRow(i)*Pitch);
        }
        static readonly string[] glyphs={"hand","bell","lock","rays","stamp"};
        static readonly string[] filters={"全部","未记录","已记录","未读"};
        static readonly Color red=new Color32(151,57,41,255);
        static Color Ink(int i)=>i switch{1=>new Color32(56,32,53,255),2=>new Color32(32,44,46,255),3=>new Color32(23,47,59,255),_=>new Color32(38,65,63,255)};
        static Color Fade(Color c,float a)=>new(c.r,c.g,c.b,c.a*a);
        int ChapterAt(float y)
        {
            for(int i=4;i>=0;i--) if(y>=First+chapters[i]*Pitch)return i;
            return -1;
        }
        void Prepare()
        {
            detail=null;preview=null;historyIndex=0;
            drag=rotate=blocked=jumping=false;
            Array.Clear(page,0,5);Array.Clear(mode,0,5);
            var saved=ArchiveCatalog.Find(Data.anchor);
            if(saved!=null)page[saved.chapter]=Array.IndexOf(ArchiveCatalog.Sections[saved.chapter],saved.Section);
            Index();
            int n=saved==null?-1:rows.IndexOf(saved);
            scroll=goal=Mathf.Clamp(n>=0?First+n*Pitch+Data.position:Data.position,0,Max);speed=0;
            grain=ToiletRollInteraction.CreateTissue();
            tabPaper=MakeTab();
            shade=new Texture2D(1,128,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<128;i++)
            {
                float v=.62f+.38f*Mathf.Sin(Mathf.PI*(i+.5f)/128);
                shade.SetPixel(0,i,new Color(.19f,.15f,.12f,1-v));
            }
            shade.Apply();
        }
        void Index()
        {
            rows.Clear();
            for(int i=0;i<5;i++)
            {
                chapters[i]=rows.Count;
                rows.Add(null);
                while(rows.Count<StartRow(i))rows.Add(empty[i]);
                rows.Add(empty[i]); // Section tabs
                foreach(var e in ArchiveCatalog.All.Where(e=>e.chapter==i && e.Section==CurrentPage(i)))
                {
                    var r=Data.Get(e.id);
                    if(mode[i] switch {1=>!e.collectible || r!=null,2=>r==null,3=>r==null || r.viewed,_=>false})continue;
                    rows.Add(e);
                }
                while(rows.Count<StartRow(i)+7)rows.Add(empty[i]);
            }
        }
        static readonly ArchiveEntry[] empty=Enumerable.Range(0,5).Select(i=>new ArchiveEntry{chapter=i,id=""}).ToArray();
        void ReleasePaper()
        {
            ReleasePrint();
            float at=detail!=null?back:scroll;
            int i=(int)Mathf.Floor((at-First)/Pitch);
            var anchor=i>=0 && i<rows.Count?rows[i]:null;
            if(i>=0 && i<rows.Count && string.IsNullOrEmpty(anchor?.id))
            {
                // Anchor section tabs to a real entry so reopening restores the selected page.
                int ch=ChapterAt(at);
                int first=StartRow(ch)+1;
                if(rows[first]!=empty[ch]){i=first;anchor=rows[first];}
            }
            Data.anchor=anchor?.id;
            Data.position=string.IsNullOrEmpty(Data.anchor)?at:at-First-i*Pitch;
            preview?.Dispose();preview=null;
            foreach (var pic in pictures.Values) if (pic is RenderTexture rt && rt) { rt.Release(); Destroy(rt); }
            pictures.Clear();Destroy(grain);Destroy(shade);Destroy(tabPaper);
        }
        void Stop(float at){jumping=false;speed=0;scroll=goal=at;}
        void Seek(float y)
        {
            if(detail!=null) Return();
            jumpFrom=scroll; jumpTo=Mathf.Clamp(y,0,Max); jumping=true;jumpTime=0;
            Audio.GameAudio.Play(Audio.Sound.Click);
        }
        public void Chapter(int i)=>Seek(i<0?0:First+chapters[i]*Pitch);
        public void Inspect(string id)
        {
            var e=ArchiveCatalog.Find(id);
            if(e==null)return;
            if(detail==null)back=scroll;
            if(!rows.Contains(e))
            {
                page[e.chapter]=Array.IndexOf(ArchiveCatalog.Sections[e.chapter],e.Section);
                mode[e.chapter]=0;
                Index();
                back=First+StartRow(e.chapter)*Pitch;
            }
            detail=e;
            var r=Data.Get(id);
            if(r!=null)r.viewed=true;
            Stop(0);detailHeight=0;historyIndex=0; openedAt=Time.unscaledTime;
            string model=id=="inmate" || e.group=="刑级"?"portrait":id;
            if(model=="portrait" || r!=null && HasMesh(id))
            {
                preview??=new ModelPreviewRenderer();
                preview.Show(model,reader.transform);
            }
            else{preview?.Dispose();preview=null;}
            Audio.GameAudio.Play(Audio.Sound.Click);
        }
        void Return()
        {
            preview?.Dispose();preview=null;
            detail=null;Index();Stop(Mathf.Min(back,Max));
        }
        void Next(int direction)
        {
            int i=rows.IndexOf(detail);
            for(i+=direction;i>=0 && i<rows.Count;i+=direction)
                if(rows[i]?.chapter==detail.chapter && rows[i].id!=""){Inspect(rows[i].id);break;}
        }
        void Navigate()
        {
            var k=Keyboard.current;
            if(k?.escapeKey.wasPressedThisFrame==true){if(detail!=null)Return();else Close();return;}
            if(k?.homeKey.wasPressedThisFrame==true)Chapter(-1);
            float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            var m=Mouse.current;
            float step=0;
            if(m!=null)
            {
                var pt=m.position.ReadValue();
                mouse=new Vector2(pt.x,Screen.height-pt.y)/Scale-Offset;
                bool model=preview!=null && new Rect(Left+50,Top+110-scroll,300,300).Contains(mouse);
                float wheel=m.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>5)wheel/=120;
                if(model)preview.Magnify(wheel);
                else step-=wheel*76;
                if(m.leftButton.wasPressedThisFrame)
                {
                    last=mouse;dragDistance=0;rotate=model;
                    blocked=detail!=null && (detail.id=="sim" || detail.id=="schedule");
                    drag=!rotate && !blocked && new Rect(Left,Top,Width,Height).Contains(mouse);
                    if(model && m.clickCount.ReadValue()>=2)preview.Reset();
                }
                if(m.leftButton.isPressed)
                {
                    var delta=mouse-last;last=mouse;dragDistance+=delta.magnitude;
                    if(rotate && preview!=null){preview.Turn(delta);}
                    if(drag && dragDistance>4){Stop(Mathf.Clamp(scroll-delta.y,0,Max));goal=Mathf.Clamp(scroll-delta.y*1.8f,0,Max);}
                }
                else drag=rotate=false;
            }
            if(preview!=null)
            {
                if(!rotate && preview.Id!="portrait")preview.Yaw+=dt*9;
                preview.Update();
            }
            if(k!=null)
            {
                if(!Audio.GameAudio.PanelOpen)
                {
                    if(k.upArrowKey.isPressed)step-=dt*425;
                    if(k.downArrowKey.isPressed)step+=dt*425;
                }
                if(k.pageUpKey.wasPressedThisFrame)step-=Pitch*5;
                if(k.pageDownKey.wasPressedThisFrame)step+=Pitch*5;
            }
            if(step!=0)
            {
                if(jumping)Stop(scroll);
                float wanted=goal+step;
                goal=Mathf.Clamp(wanted,0,Max);
                if(wanted<0 || wanted>Max)scroll=Mathf.Clamp(scroll+step*.08f,-12,Max+12);
            }
            if(jumping)
            {
                jumpTime+=dt/.66f;
                scroll=Mathf.SmoothStep(jumpFrom,jumpTo,jumpTime);
                if(jumpTime>=1)Stop(jumpTo);
            }
            else if(!drag)
            {
                float snap=First+Mathf.Round((goal-First)/Pitch)*Pitch;
                if(detail==null && goal>=First-10 && Mathf.Abs(goal-snap)<10)goal=Mathf.Min(Max,snap);
                scroll=Mathf.SmoothDamp(scroll,goal,ref speed,.122f,Mathf.Infinity,dt);
            }
        }

        GUIStyle lettering;
        void Text(Rect r,string text,float size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            lettering.fontSize=(int)size;lettering.alignment=align;lettering.normal.textColor=color;
            GUI.Label(r,text,lettering);
        }
        static void Fill(Rect r,Color color)=>GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,0);
        bool Tap(Rect r)
        {
            if(Event.current.type==EventType.Repaint && r.Contains(Event.current.mousePosition))Fill(r,Fade(red,.07f));
            return GUI.Button(r,GUIContent.none,GUIStyle.none) && dragDistance<6 && !closing && !TutorialJourney.Busy;
        }
        void Icon(Rect r,string id,Color c)
        {
            var sprite=ItemIcons.Glyph(id);
            if(sprite) GUI.DrawTexture(r,sprite.texture,ScaleMode.ScaleToFit,true,0,c,0,0);
        }
        bool HasMesh(string id)=>id is "SpaceVacuum" or "SpaceBrush" || ArchiveModels.Library && ArchiveModels.Library.parts.Exists(p=>p.id==id);
        Texture Picture(string id)
        {
            if(pictures.TryGetValue(id,out var tex))return tex;
            if(!HasMesh(id) || jumping || Event.current.type!=EventType.Repaint)return null;
            var model=ArchiveModels.Model(id,null);
            model.transform.position=Vector3.down*8100;
            SpaceCleaningModel art=id=="SpaceBrush" || id=="SpaceVacuum"?new SpaceCleaningModel(model.transform,id=="SpaceBrush"):null;
            tex=ItemIcons.Print(model.transform);
            art?.Release();model.SetActive(false);Destroy(model);
            return pictures[id]=tex;
        }
        void OnGUI()
        {
            if(Active!=this || progress<.27f || !grain)return;
            GUI.depth=-400;
            lettering??=new GUIStyle(GUIStyle.none){font=HandwritingFont.Shared,wordWrap=true,clipping=TextClipping.Clip};
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=Matrix4x4.TRS(new Vector3(Offset.x,Offset.y,0)*Scale,Quaternion.identity,Vector3.one*Scale);
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,1,progress));
            GUI.color=Fade(Color.white,Mathf.Min(1,t*3));
            Fill(new Rect(-Offset.x,-Offset.y,Screen.width/Scale,Screen.height/Scale),new Color(.045f,.064f,.069f,.82f));
            var h=Height*t;
            int ch=section;
            var ink=Ink(ch);
            Fill(new Rect(Left-5,Top+8,Width+12,h),new Color(0,0,0,.22f));
            GUI.BeginGroup(new Rect(Left,Top,Width,h));
            GUI.DrawTextureWithTexCoords(new Rect(0,0,Width,Height),grain,new Rect(0,-scroll/128,Width/128,Height/128));
            for(int i=0;i<2;i++)
            {
                float edge=i==0?14:Width-18;
                Fill(new Rect(edge,0,4,Height),Fade(Color.white,.72f));
                for(float y=-scroll%8;y<Height;y+=8)Fill(new Rect(edge,y,4,4),Fade(ink,.20f));
            }
            for(float y=(First-scroll)%Pitch;y<Height;y+=Pitch)
                for(float x=2;x<Width;x+=14)
                {
                    Fill(new Rect(x,y,9,2),Fade(ink,.24f));
                    Fill(new Rect(x,y+2,9,1),Color.white);
                }
            if(detail==null) Directory(); else Detail(detail);
            for(int i=0;i<16;i++) Fill(new Rect(0,i*2,Width,2),new Color(.18f,.12f,.04f,.21f*(16-i)/16));
            GUI.EndGroup();
            Fill(new Rect(Left-60,68,Width+120,22),new Color32(137,95,62,255));
            var drum=new Rect(Left-8,20,Width+16,116);
            GUI.DrawTextureWithTexCoords(drum,grain,new Rect(-8/128f,(h-scroll)/128,drum.width/128,1.25f));
            GUI.DrawTexture(drum,shade);
            for(int i=0;i<2;i++)
            {
                float x=i==0?drum.x:drum.xMax;
                // Paper layers surrounding the hollow kraft core.
                void Ring(float radius,Color c)
                {
                    float w=radius*.34f;
                    GUI.DrawTexture(new Rect(x-w,78-radius,w*2,radius*2),Texture2D.whiteTexture,
                        ScaleMode.StretchToFill,true,0,c,0,w);
                }
                for(int j=58;j>=28;j-=3)
                {
                    Ring(j,new Color32(201,192,171,255));
                    Ring(j-1,new Color32(246,241,227,255));
                }
                Ring(26,new Color32(173,130,84,255));
                Ring(20,new Color32(69,44,29,255));
            }
            if(progress>.86f)Tabs(ch);
            GUI.matrix=matrix;GUI.color=color;
        }
    }
}
